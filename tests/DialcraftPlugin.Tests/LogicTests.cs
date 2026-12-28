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
        Assert.NotEmpty(Shortcuts.Defaults.Buttons);
        Assert.NotEmpty(Shortcuts.Defaults.Dials);
        Assert.Distinct(Shortcuts.Defaults.Buttons.Select(b => b.Id));
        Assert.Distinct(Shortcuts.Defaults.Dials.Select(d => d.Id));
    }

    [Fact]
    public void A_new_users_shortcuts_file_changes_nothing()
    {
        var shortcuts = Shortcuts.Defaults.With(Shortcuts.UserFileTemplate);
        Assert.Equal(Shortcuts.Defaults.Buttons, shortcuts.Buttons);
        Assert.Equal(Shortcuts.Defaults.Dials, shortcuts.Dials);
    }

    [Fact]
    public void The_users_shortcuts_change_and_add_to_the_defaults()
    {
        var shortcuts = Shortcuts.Defaults.With("""
            { "buttons": [ { "id": "penTool", "keys": "Shift+P" }, { "id": "mine", "name": "Mine", "keys": "Mod+Alt+9" } ],
              "dials": [ { "id": "zoom", "left": "Mod+[" } ] }
            """);

        Assert.Equal(new ShortcutButton("penTool", "Pen Tool", "Tools", "Shift+P"), shortcuts.Buttons.Single(b => b.Id == "penTool"));
        Assert.Equal(new ShortcutButton("mine", "Mine", "My Shortcuts", "Mod+Alt+9"), shortcuts.Buttons.Last());
        Assert.Equal(new ShortcutDial("zoom", "Zoom", "View", "Mod+[", "Menu:Mod++"), shortcuts.Dials.Single(d => d.Id == "zoom"));
        Assert.Equal(Shortcuts.Defaults.Buttons.Count + 1, shortcuts.Buttons.Count);
    }

    [Theory]
    [InlineData("""{ "buttons": [ { "id": "mine", "keys": "A" } ] }""")]
    [InlineData("""{ "buttons": [ { "id": "mine", "name": "Mine" } ] }""")]
    [InlineData("""{ "buttons": [ { "name": "Mine", "keys": "A" } ] }""")]
    public void Rejects_incomplete_shortcuts(string json) => Assert.Throws<FormatException>(() => Shortcuts.Defaults.With(json));

    [Fact]
    public void Action_ids_are_unique()
    {
        Assert.Distinct(Catalog.Dials.Select(a => a.Id));
        Assert.Distinct(Catalog.Commands.Select(a => a.Id));
    }

    [Theory]
    [InlineData("Shift+Cmd+ScrollUp", 1, 0x120000UL)]
    [InlineData("Ctrl+Alt+scrolldown", -1, 0xC0000UL)]
    [InlineData("Mod+ScrollUp", 1, 0x100000UL)]
    public void Reads_scrolling(string keys, int direction, ulong flags)
    {
        Assert.True(Shortcuts.TryParseScroll(keys, out var actual, out var modifiers));
        Assert.Equal(direction, actual);
        Assert.Equal(flags, MacInput.Keys(modifiers).Aggregate(0UL, (all, key) => all | key.Flag));
        Assert.False(Shortcuts.TryParseScroll("Mod+Add", out _, out _));
    }

    [Theory]
    [InlineData("Menu:Mod++", "+", 0)]
    [InlineData("Menu:Mod+-", "-", 0)]
    [InlineData("menu:Ctrl+Shift+Cmd+r", "R", 5)]
    [InlineData("Menu:Alt+x", "X", 10)]
    public void Reads_menu_items(string keys, string character, int mask)
    {
        Assert.True(Shortcuts.TryParseMenu(keys, out var actual, out var modifiers));
        Assert.Equal(character, actual);
        Assert.Equal(mask, MacMenu.Mask(modifiers));
        Assert.False(Shortcuts.TryParseMenu("Mod+M", out _, out _));
        Assert.Throws<FormatException>(() => Shortcuts.TryParseMenu("Menu:Mod+Zoom", out _, out _));
    }
}
