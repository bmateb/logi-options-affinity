namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// One MCP connection over the HTTP+SSE transport: requests are POSTed, replies arrive on a long-lived
    /// event stream. A closed session is never reused; open a new one.
    /// </summary>
    internal sealed class McpSession : IDisposable
    {
        private const String ProtocolVersion = "2024-11-05";

        private readonly HttpClient _http;
        private readonly CancellationTokenSource _closed = new();
        private readonly ConcurrentDictionary<Int64, TaskCompletionSource<JsonNode>> _pending = new();
        private readonly TaskCompletionSource<Uri> _postUri = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Int64 _lastId;

        private McpSession(HttpClient http) => this._http = http;

        public Boolean IsOpen => !this._closed.IsCancellationRequested;

        public static async Task<McpSession> OpenAsync(HttpClient http, Uri endpoint, TimeSpan timeout)
        {
            var session = new McpSession(http);
            try
            {
                _ = Task.Run(() => session.ReadEventsAsync(endpoint));
                await session._postUri.Task.WaitAsync(timeout).ConfigureAwait(false);

                await session.RequestAsync(
                    "initialize",
                    new JsonObject
                    {
                        ["protocolVersion"] = ProtocolVersion,
                        ["capabilities"] = new JsonObject(),
                        ["clientInfo"] = new JsonObject { ["name"] = "logi-options-affinity", ["version"] = "1.0" },
                    },
                    timeout).ConfigureAwait(false);
                await session.PostAsync(new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" }).ConfigureAwait(false);
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        public async Task<JsonNode> RequestAsync(String method, JsonObject parameters, TimeSpan timeout)
        {
            var id = Interlocked.Increment(ref this._lastId);
            var reply = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
            this._pending[id] = reply;

            // Close() may have drained the pending list just before this request was added.
            if (!this.IsOpen)
            {
                reply.TrySetException(ConnectionLost());
            }

            try
            {
                await this.PostAsync(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method, ["params"] = parameters }).ConfigureAwait(false);
                return await reply.Task.WaitAsync(timeout).ConfigureAwait(false);
            }
            catch (TimeoutException ex)
            {
                throw new AffinityException("Affinity did not answer in time. It may be busy or showing a dialog.", inner: ex);
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                this.Close();
                throw ConnectionLost(ex);
            }
            finally
            {
                this._pending.TryRemove(id, out _);
            }
        }

        public void Dispose() => this.Close();

        private static AffinityException ConnectionLost(Exception inner = null) => new("The connection to Affinity was lost.", isConnectionProblem: true, inner);

        private void Close()
        {
            this._closed.Cancel();
            this._postUri.TrySetException(ConnectionLost());
            foreach (var reply in this._pending.Values)
            {
                reply.TrySetException(ConnectionLost());
            }
        }

        private async Task PostAsync(JsonObject message)
        {
            var uri = await this._postUri.Task.ConfigureAwait(false);
            using var content = new StringContent(message.ToJsonString(), Encoding.UTF8, "application/json");
            using var response = await this._http.PostAsync(uri, content, this._closed.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
        }

        private async Task ReadEventsAsync(Uri endpoint)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                request.Headers.Accept.ParseAdd("text/event-stream");
                using var response = await this._http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, this._closed.Token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(this._closed.Token).ConfigureAwait(false), Encoding.UTF8);
                var eventName = "message";
                var data = new StringBuilder();

                while (await reader.ReadLineAsync(this._closed.Token).ConfigureAwait(false) is { } line)
                {
                    if (line.Length == 0)
                    {
                        if (data.Length > 0)
                        {
                            this.HandleEvent(endpoint, eventName, data.ToString());
                        }

                        eventName = "message";
                        data.Clear();
                    }
                    else if (line.StartsWith("event:", StringComparison.Ordinal))
                    {
                        eventName = line[6..].Trim();
                    }
                    else if (line.StartsWith("data:", StringComparison.Ordinal))
                    {
                        if (data.Length > 0)
                        {
                            data.Append('\n');
                        }

                        data.Append(line.AsSpan(line.StartsWith("data: ", StringComparison.Ordinal) ? 6 : 5));
                    }
                }
            }
            catch (Exception ex)
            {
                if (this.IsOpen)
                {
                    PluginLog.Verbose(ex, "Affinity event stream ended");
                }
            }
            finally
            {
                this.Close();
            }
        }

        private void HandleEvent(Uri endpoint, String eventName, String data)
        {
            if (eventName == "endpoint")
            {
                var postUri = new Uri(endpoint, data.Trim());
                if (Uri.Compare(postUri, endpoint, UriComponents.SchemeAndServer, UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) != 0)
                {
                    throw new InvalidDataException("The server asked for messages to be sent to a different address.");
                }

                this._postUri.TrySetResult(postUri);
                return;
            }

            if (eventName != "message")
            {
                return;
            }

            JsonNode message;
            try
            {
                message = JsonNode.Parse(data);
            }
            catch (JsonException ex)
            {
                PluginLog.Warning(ex, "Ignored a malformed message from Affinity");
                return;
            }

            if (message?["method"] is { } method)
            {
                if (message["id"] is { } requestId)
                {
                    _ = this.AnswerServerRequestAsync((String)method, requestId.DeepClone());
                }

                return;
            }

            if (message?["id"] is JsonValue idValue && idValue.TryGetValue<Int64>(out var id) && this._pending.TryRemove(id, out var reply))
            {
                if (message["error"] is { } error)
                {
                    reply.TrySetException(new AffinityException((String)error["message"] ?? "Affinity reported an error."));
                }
                else
                {
                    reply.TrySetResult(message["result"]);
                }
            }
        }

        private async Task AnswerServerRequestAsync(String method, JsonNode id)
        {
            var answer = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id };
            if (method == "ping")
            {
                answer["result"] = new JsonObject();
            }
            else
            {
                answer["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Method not found" };
            }

            try
            {
                await this.PostAsync(answer).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                PluginLog.Verbose(ex, "Could not answer a request from Affinity");
            }
        }
    }
}
