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
}
