namespace Loupedeck.DialcraftPlugin.Tests;

using Xunit;

public class LogicTests
{
    [Fact]
    public async Task Fast_turns_are_merged_and_none_are_lost()
    {
        var release = new TaskCompletionSource();
        var applied = new List<int>();
        var ticks = new TickAccumulator(async (_, sum) =>
        {
            applied.Add(sum);
            await release.Task;
        });

        var caughtUp = ticks.Add("opacity", 1);
        while (applied.Count == 0)
        {
            await Task.Delay(1);
        }

        for (var i = 0; i < 5; i++)
        {
            await ticks.Add("opacity", 2);
        }

        release.SetResult();
        await caughtUp;
        Assert.Equal([1, 10], applied);

        await ticks.Add("opacity", -3);
        Assert.Equal([1, 10, -3], applied);
    }

    [Fact]
    public void Answers_are_read_from_the_marked_line()
    {
        Assert.Equal("50%", ScriptLibrary.ReadAnswer("noise\n@@logi@@{\"value\":\"50%\"}\n"));
        Assert.Null(ScriptLibrary.ReadAnswer("@@logi@@{\"value\":null}"));
        Assert.Equal("Select a layer first.", Assert.Throws<AffinityException>(() => ScriptLibrary.ReadAnswer("@@logi@@{\"error\":\"Select a layer first.\"}")).Message);
        Assert.Equal("Boom", Assert.Throws<AffinityException>(() => ScriptLibrary.ReadAnswer("Boom")).Message);
    }

    [Theory]
    [InlineData("V", VirtualKeyCode.KeyV, ModifierKey.None)]
    [InlineData("[", VirtualKeyCode.Oem4, ModifierKey.None)]
    [InlineData("Mod+Shift+I", VirtualKeyCode.KeyI, ModifierKey.ControlOrCommand | ModifierKey.Shift)]
    [InlineData("Mod+-", VirtualKeyCode.Minus, ModifierKey.ControlOrCommand)]
    [InlineData("Mod++", VirtualKeyCode.Add, ModifierKey.ControlOrCommand)]
    [InlineData("alt + 5", VirtualKeyCode.Key5, ModifierKey.AltOrOption)]
    [InlineData("F5", VirtualKeyCode.F5, ModifierKey.None)]
    public void Reads_keys(string keys, VirtualKeyCode key, ModifierKey modifiers) => Assert.Equal((key, modifiers), Shortcuts.ParseKeys(keys));

    [Theory]
    [InlineData("")]
    [InlineData("Hyper+A")]
    [InlineData("Shift+Nope")]
    [InlineData("Mod+65")]
    public void Rejects_unknown_keys(string keys) => Assert.Throws<FormatException>(() => Shortcuts.ParseKeys(keys));

    [Fact]
    public void Default_shortcuts_are_valid()
    {
        var shortcuts = Shortcuts.Parse(Shortcuts.DefaultJson());
        Assert.NotEmpty(shortcuts.Buttons);
        Assert.NotEmpty(shortcuts.Dials);
    }

    [Fact]
    public void Action_ids_are_unique()
    {
        Assert.Distinct(Catalog.Dials.Select(a => a.Id));
        Assert.Distinct(Catalog.Commands.Select(a => a.Id));
    }
}
