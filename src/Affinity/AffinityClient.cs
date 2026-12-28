namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Runs JavaScript inside Affinity through its local MCP server. Connects on first use, reconnects
    /// after Affinity restarts, and runs one script at a time so edits land in the order they were made.
    /// </summary>
    public sealed class AffinityClient : IDisposable
    {
        public static readonly Uri DefaultEndpoint = new("http://localhost:6767/sse");

        // Slow filters (denoise on a large photo) take tens of seconds.
        private static readonly TimeSpan ScriptTimeout = TimeSpan.FromMinutes(2);
        private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

        private readonly Uri _endpoint;
        private readonly HttpClient _http;
        private readonly SemaphoreSlim _gate = new(1, 1);
        private McpSession _session;

        public AffinityClient(Uri endpoint = null)
        {
            this._endpoint = endpoint ?? DefaultEndpoint;
            if (!this._endpoint.IsLoopback)
            {
                throw new ArgumentException("Affinity's MCP server is only ever contacted on this computer.", nameof(endpoint));
            }

            this._http = new HttpClient(new SocketsHttpHandler { UseProxy = false, AllowAutoRedirect = false, ConnectCallback = ConnectAsync })
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
        }

        /// <summary>Runs a script and returns everything it logged.</summary>
        public async Task<String> ExecuteAsync(String script)
        {
            await this._gate.WaitAsync().ConfigureAwait(false);
            try
            {
                var session = await this.GetSessionAsync().ConfigureAwait(false);

                // Never retried: if the connection drops mid-script, the edit may already have happened.
                return await CallToolAsync(session, "execute_script", new JsonObject { ["script"] = script }, ScriptTimeout).ConfigureAwait(false);
            }
            finally
            {
                this._gate.Release();
            }
        }

        public void Dispose()
        {
            this._session?.Dispose();
            this._http.Dispose();
        }

        private async Task<McpSession> GetSessionAsync()
        {
            if (this._session?.IsOpen == true)
            {
                return this._session;
            }

            this._session?.Dispose();
            this._session = null;

            McpSession session = null;
            try
            {
                session = await McpSession.OpenAsync(this._http, this._endpoint, ConnectTimeout).ConfigureAwait(false);

                // Affinity refuses every other tool until the preamble has been read.
                try
                {
                    await ReadPreambleAsync(session).ConfigureAwait(false);
                }
                catch (AffinityException ex) when (!ex.IsConnectionProblem)
                {
                    // Affinity sometimes reports "File not found" the first time.
                    PluginLog.Verbose(ex, "Reading the preamble again");
                    await ReadPreambleAsync(session).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                session?.Dispose();
                PluginLog.Error(ex, "Could not connect to Affinity");
                throw new AffinityException(Explain(ex), isConnectionProblem: true, ex);
            }

            return this._session = session;
        }

        private static Task<String> ReadPreambleAsync(McpSession session) =>
            CallToolAsync(session, "read_sdk_documentation_topic", new JsonObject { ["filename"] = "preamble" }, ConnectTimeout);

        // Affinity listens on ::1, and another app may have the same port on 127.0.0.1, so ::1 comes first.
        private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellation)
        {
            foreach (var address in new[] { IPAddress.IPv6Loopback, IPAddress.Loopback })
            {
                var isLast = address.Equals(IPAddress.Loopback);
                Socket socket = null;
                try
                {
                    socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                    await socket.ConnectAsync(new IPEndPoint(address, context.DnsEndPoint.Port), cancellation).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (Exception ex)
                {
                    socket?.Dispose();
                    if (isLast || ex is not SocketException)
                    {
                        throw;
                    }
                }
            }

            throw new InvalidOperationException();
        }

        /// <summary>Tells "nothing is listening" from "Affinity answered, but something went wrong".</summary>
        private static String Explain(Exception ex)
        {
            for (var inner = ex; inner != null; inner = inner.InnerException)
            {
                if (inner is SocketException)
                {
                    return "Can't reach Affinity. Open Affinity, turn on Settings > Model Context Protocol > Enable Affinity MCP, then restart Affinity.";
                }
            }

            return $"Affinity is running but refused the connection. Restart Affinity and try again. ({ex.GetBaseException().Message})";
        }

        private static async Task<String> CallToolAsync(McpSession session, String tool, JsonObject arguments, TimeSpan timeout)
        {
            var result = await session.RequestAsync("tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments }, timeout).ConfigureAwait(false);

            var text = String.Join('\n', (result?["content"] as JsonArray ?? [])
                .Where(c => (String)c?["type"] == "text")
                .Select(c => (String)c["text"]));

            return (Boolean?)result?["isError"] == true ? throw new AffinityException(text) : text;
        }
    }
}
