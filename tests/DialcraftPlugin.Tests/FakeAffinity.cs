namespace Loupedeck.DialcraftPlugin.Tests;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;

/// <summary>Speaks MCP over SSE the way Affinity does, including refusing tools until the preamble is read.</summary>
internal sealed class FakeAffinity : IDisposable
{
    private readonly HttpListener _listener = new();
    private StreamWriter? _stream;
    private bool _preambleRead;

    public FakeAffinity(int port = 0)
    {
        this.Port = port == 0 ? FreePort() : port;
        this._listener.Prefixes.Add($"http://localhost:{this.Port}/");
        this._listener.Start();
        _ = Task.Run(this.AcceptAsync);
    }

    public int Port { get; }

    public Uri Endpoint => new($"http://localhost:{this.Port}/sse");

    public string PostPath { get; set; } = "/messages?sessionId=1";

    /// <summary>Like Affinity, refuses clients that ask for any other version.</summary>
    public string ProtocolVersion { get; set; } = "2025-11-25";

    public string? EndpointEvent { get; set; } = "endpoint";

    public int PreambleFailures { get; set; }

    public ConcurrentQueue<string> Scripts { get; } = new();

    public int Connections { get; private set; }

    /// <summary>Turns a script into its output. Throw to report a tool error; return null to drop the connection.</summary>
    public Func<string, string?> OnScript { get; set; } = _ => "";

    public void Dispose() => this._listener.Close();

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private async Task AcceptAsync()
    {
        while (this._listener.IsListening)
        {
            var context = await this._listener.GetContextAsync();
            if (context.Request.HttpMethod == "GET")
            {
                this.Connections++;
                this._preambleRead = false;
                context.Response.ContentType = "text/event-stream";
                context.Response.SendChunked = true;
                this._stream = new StreamWriter(context.Response.OutputStream, new UTF8Encoding(false)) { NewLine = "\r\n", AutoFlush = true };
                await this.SendAsync(this.EndpointEvent, this.PostPath);
                continue;
            }

            var message = JsonNode.Parse(await new StreamReader(context.Request.InputStream).ReadToEndAsync())!;
            context.Response.StatusCode = 202;
            context.Response.Close();
            if (message["id"] is null)
            {
                continue;
            }

            if ((string)message["method"]! == "initialize" && (string?)message["params"]!["protocolVersion"] != this.ProtocolVersion)
            {
                var error = new JsonObject
                {
                    ["code"] = -32602,
                    ["message"] = "Unsupported protocol version",
                    ["data"] = new JsonObject { ["supported"] = new JsonArray(this.ProtocolVersion) },
                };
                await this.SendAsync("message", new JsonObject { ["jsonrpc"] = "2.0", ["id"] = message["id"]!.DeepClone(), ["error"] = error }.ToJsonString());
                continue;
            }

            var result = this.Answer((string)message["method"]!, message["params"]!);
            if (result is null)
            {
                this._stream!.BaseStream.Close();
                continue;
            }

            await this.SendAsync("message", new JsonObject { ["jsonrpc"] = "2.0", ["id"] = message["id"]!.DeepClone(), ["result"] = result }.ToJsonString());
        }
    }

    private JsonNode? Answer(string method, JsonNode parameters)
    {
        if (method != "tools/call")
        {
            return new JsonObject();
        }

        if ((string)parameters["name"]! == "read_sdk_documentation_topic")
        {
            if (this.PreambleFailures-- > 0)
            {
                return Text("File not found", isError: true);
            }

            this._preambleRead = (string)parameters["arguments"]!["filename"]! == "preamble";
            return Text("preamble");
        }

        if (!this._preambleRead)
        {
            return Text("Read the preamble first.", isError: true);
        }

        var script = (string)parameters["arguments"]!["script"]!;
        this.Scripts.Enqueue(script);
        try
        {
            return this.OnScript(script) is { } output ? Text(output) : null;
        }
        catch (Exception ex)
        {
            return Text(ex.Message, isError: true);
        }
    }

    private static JsonObject Text(string text, bool isError = false) =>
        new() { ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }), ["isError"] = isError };

    private async Task SendAsync(string? name, string data)
    {
        if (name != null)
        {
            await this._stream!.WriteLineAsync($"event: {name}");
        }

        await this._stream!.WriteLineAsync($"data: {data}");
        await this._stream.WriteLineAsync();
    }
}
