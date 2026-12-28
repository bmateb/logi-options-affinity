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
    public void Keys_are_drawn_in_the_right_size_and_colours(PluginImageSize size, int width)
    {
        using var key = KeyImages.Draw(KeyImages.OwnIcon(typeof(AffinityCommand), "undo"), "Undo", ("#363636", "#02d1e8", "#ffffff"), size);
        Assert.Equal((width, width), (key.Width, key.Height));

        using var pixels = SkiaSharp.SKBitmap.Decode(key.ToArray());
        Assert.Equal(SkiaSharp.SKColor.Parse("#363636"), pixels.GetPixel(1, 1));
        Assert.Contains(SkiaSharp.SKColor.Parse("#02d1e8"), pixels.Pixels);
    }

    [Fact]
    public void Every_button_is_on_exactly_one_page()
    {
        var groups = Pages.Select(t => (KeypadPage)Activator.CreateInstance(t)!).SelectMany(p => p.Groups).ToArray();
        Assert.Distinct(groups);
        Assert.Equal(Buttons.Select(b => b.Group).Distinct().Order(), groups.Order());
    }

    [Fact]
    public void Keys_use_the_colours_of_their_studio()
    {
        var colours = KeyColours.Parse("""{ "background": "#101010", "pixel": "#abcdef" }""");
        Assert.Equal(("#101010", "#abcdef", "#f0f0f0"), colours.For("brushTool", "Pixel Tools"));
        Assert.Equal(("#101010", "#f0f0f0", "#f0f0f0"), colours.For("moveTool", "Tools"));
        Assert.Equal("#abcdef", colours.For("pixelStudio", "Studios").Background);
    }

    [Fact]
    public void A_new_users_colours_file_changes_nothing() => Assert.Equal(new KeyColours(), KeyColours.Parse(KeyColours.UserFileTemplate));

    [Theory]
    [InlineData("""{ "background": "grey" }""")]
    [InlineData("""{ "background": null }""")]
    public void Rejects_unknown_colours(string json) => Assert.Throws<FormatException>(() => KeyColours.Parse(json));
}
