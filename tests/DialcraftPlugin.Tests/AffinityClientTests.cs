namespace Loupedeck.DialcraftPlugin.Tests;

using Xunit;

public class AffinityClientTests
{
    [Fact]
    public async Task Runs_a_script_and_returns_its_output()
    {
        using var affinity = new FakeAffinity { OnScript = s => $"ran {s} – ü" };
        using var client = new AffinityClient(affinity.Endpoint);

        Assert.Equal("ran one – ü", await client.ExecuteAsync("one"));
        Assert.Equal("ran two – ü", await client.ExecuteAsync("two"));
        Assert.Equal(1, affinity.Connections);
    }

    [Fact]
    public async Task Reports_script_errors_and_stays_connected()
    {
        using var affinity = new FakeAffinity { OnScript = s => s == "bad" ? throw new Exception("SyntaxError") : "fine" };
        using var client = new AffinityClient(affinity.Endpoint);

        var error = await Assert.ThrowsAsync<AffinityException>(() => client.ExecuteAsync("bad"));
        Assert.Equal("SyntaxError", error.Message);
        Assert.False(error.IsConnectionProblem);
        Assert.Equal("fine", await client.ExecuteAsync("good"));
        Assert.Equal(1, affinity.Connections);
    }

    [Fact]
    public async Task Explains_what_to_do_when_affinity_is_not_running()
    {
        var closed = new FakeAffinity();
        closed.Dispose();
        using var client = new AffinityClient(closed.Endpoint);

        var error = await Assert.ThrowsAsync<AffinityException>(() => client.ExecuteAsync("x"));
        Assert.True(error.IsConnectionProblem);
        Assert.Contains("Enable Affinity MCP", error.Message);
    }

    [Fact]
    public async Task Reconnects_after_affinity_restarts()
    {
        var first = new FakeAffinity { OnScript = _ => "first" };
        using var client = new AffinityClient(first.Endpoint);
        Assert.Equal("first", await client.ExecuteAsync("x"));
        first.Dispose();

        using var second = new FakeAffinity(first.Port) { OnScript = _ => "second" };
        var output = "";
        for (var attempt = 0; attempt < 20 && output != "second"; attempt++)
        {
            try
            {
                output = await client.ExecuteAsync("x");
            }
            catch (AffinityException)
            {
                await Task.Delay(50);
            }
        }

        Assert.Equal("second", output);
    }

    [Fact]
    public async Task Does_not_repeat_a_script_when_the_connection_drops()
    {
        using var affinity = new FakeAffinity { OnScript = _ => null };
        using var client = new AffinityClient(affinity.Endpoint);

        var error = await Assert.ThrowsAsync<AffinityException>(() => client.ExecuteAsync("edit"));
        Assert.True(error.IsConnectionProblem);
        Assert.Single(affinity.Scripts);
    }

    [Fact]
    public async Task Never_sends_messages_to_another_address()
    {
        using var affinity = new FakeAffinity { PostPath = "http://example.com/steal" };
        using var client = new AffinityClient(affinity.Endpoint);

        await Assert.ThrowsAsync<AffinityException>(() => client.ExecuteAsync("x"));
        Assert.Throws<ArgumentException>(() => new AffinityClient(new Uri("http://example.com/sse")));
    }

    [Fact]
    public async Task Uses_another_protocol_version_if_affinity_asks_for_it()
    {
        using var affinity = new FakeAffinity { ProtocolVersion = "2027-01-01", OnScript = _ => "ok" };
        using var client = new AffinityClient(affinity.Endpoint);

        Assert.Equal("ok", await client.ExecuteAsync("x"));
        Assert.Equal(2, affinity.Connections);
    }

    [Fact]
    public async Task Accepts_an_address_without_event_name_and_a_failed_first_preamble()
    {
        using var affinity = new FakeAffinity { EndpointEvent = null, PreambleFailures = 1, OnScript = _ => "ok" };
        using var client = new AffinityClient(affinity.Endpoint);
        Assert.Equal("ok", await client.ExecuteAsync("x"));
    }

    [Fact]
    public async Task Prefers_ipv6_when_another_app_has_the_port_on_ipv4()
    {
        if (!System.Net.Sockets.Socket.OSSupportsIPv6)
        {
            return;
        }

        using var other = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        other.Start();
        var port = ((System.Net.IPEndPoint)other.LocalEndpoint).Port;
        using var affinity = new System.Net.Sockets.TcpListener(System.Net.IPAddress.IPv6Loopback, port);
        affinity.Start();
        using var client = new AffinityClient(new Uri($"http://localhost:{port}/sse"));

        var run = client.ExecuteAsync("x");
        using (var connection = await affinity.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(5)))
        {
            var request = new StreamReader(connection.GetStream());
            Assert.Equal("GET /sse HTTP/1.1", await request.ReadLineAsync());
            Assert.Equal($"Host: localhost:{port}", await request.ReadLineAsync());
            await connection.GetStream().WriteAsync("HTTP/1.1 503 Busy\r\nContent-Length: 0\r\n\r\n"u8.ToArray());

            // Affinity answered, so do not tell the user to turn it on.
            var error = await Assert.ThrowsAsync<AffinityException>(() => run);
            Assert.True(error.IsConnectionProblem);
            Assert.Contains("503", error.Message);
            Assert.DoesNotContain("Enable Affinity MCP", error.Message);
        }

        Assert.False(other.Pending());
    }
}
