namespace Loupedeck.DialcraftPlugin.Tests;

using Xunit;

public class KeypadTests
{
    private static readonly (Type Action, string Id, string Name, string Group)[] Buttons =
    [
        .. Catalog.Commands.Select(a => (typeof(AffinityCommand), a.Id, a.Name, a.Group)),
        .. Shortcuts.Defaults.Buttons.Select(b => (typeof(ShortcutCommand), b.Id, b.Name, b.Group)),
    ];

    private static readonly Type[] Pages = [.. typeof(KeypadPage).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(KeypadPage)))];

    [Fact]
    public void Every_action_has_an_icon()
    {
        var actions = Buttons.Select(b => (b.Action, b.Id))
            .Concat(Catalog.Dials.Select(d => (typeof(AffinityDial), d.Id)))
            .Concat(Shortcuts.Defaults.Dials.Select(d => (typeof(ShortcutAdjustment), d.Id)))
            .Concat(Pages.Append(typeof(OpenFolderCommand)).Append(typeof(UserScriptCommand)).Select(t => (t, (string)null!)));
        Assert.Empty(actions.Where(a => KeyImages.OwnIcon(a.Item1, a.Item2) == null));
    }

    [Theory]
    [InlineData(PluginImageSize.Width116, 116)]
    [InlineData(PluginImageSize.Width90, 80)]
    [InlineData(PluginImageSize.Width60, 50)]
    public void Keys_are_drawn_at_the_size_of_the_device(PluginImageSize size, int width)
    {
        using var key = KeyImages.Draw(KeyImages.OwnIcon(typeof(AffinityCommand), "undo"), "Undo", size);
        Assert.Equal((width, width), (key.Width, key.Height));
    }

    [Fact]
    public void Every_button_is_on_exactly_one_page()
    {
        var groups = Pages.Select(t => (KeypadPage)Activator.CreateInstance(t)!).SelectMany(p => p.Groups).ToArray();
        Assert.Distinct(groups);
        Assert.Equal(Buttons.Select(b => b.Group).Distinct().Order(), groups.Order());
    }
}
