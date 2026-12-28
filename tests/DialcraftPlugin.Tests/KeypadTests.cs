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
        Assert.Empty(actions.Where(a => KeyImages.IconSvg(a.Item1, a.Item2) == null));
    }

    [Theory]
    [InlineData(116)]
    [InlineData(1024)]
    public void Keys_are_one_colour_with_a_dark_icon_at_any_size(int size)
    {
        var svg = KeyImages.KeySvg(KeyImages.IconSvg(typeof(AffinityCommand), "undo"), "#02d1e8");
        using var pixels = Render(BitmapImage.FromSvg(svg), size);
        Assert.Contains(SkiaSharp.SKColor.Parse(KeyColours.Ink), pixels.Pixels);

        // The edges, and the space where the name goes.
        var background = SkiaSharp.SKColor.Parse("#02d1e8");
        for (var x = 1; x < size - 1; x++)
        {
            Assert.All(new[] { 1, size * 60 / 100, size * 80 / 100, size - 2 }, y => Assert.Equal(background, pixels.GetPixel(x, y)));
        }
    }

    [Fact]
    public void Key_images_stay_below_150_KB()
    {
        Assert.All(Buttons, b => Assert.InRange(KeyImages.KeySvg(KeyImages.IconSvg(b.Action, b.Id), "#02d1e8").Length, 1, 10_000));
    }

    [Theory]
    [InlineData("svg", "<svg xmlns='http://www.w3.org/2000/svg' width='10' height='10'><rect width='10' height='10' fill='#ff0000'/></svg>")]
    [InlineData("svg", "<?xml version='1.0'?><!DOCTYPE svg><svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><rect width='10' height='10' fill='#ff0000'/></svg>")]
    [InlineData("svg", "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><path style='fill:red' d='M0 0h10v10h-10z'/></svg>")]
    [InlineData("png", null)]
    public void A_users_own_icon_is_drawn_in_its_colours(string extension, string? svg)
    {
        using var folder = new TemporaryFolder();
        using var red = new SkiaSharp.SKBitmap(20, 20);
        red.Erase(SkiaSharp.SKColors.Red);
        using var png = SkiaSharp.SKImage.FromBitmap(red).Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(folder.Path, "mine." + extension), svg == null ? png.ToArray() : System.Text.Encoding.UTF8.GetBytes(svg));

        using var pixels = Render(BitmapImage.FromSvg(KeyImages.UserIconSvg(folder.Path, "mine", "#02d1e8")), 200);
        Assert.Equal(SkiaSharp.SKColors.Red, pixels.GetPixel(100, 66));
        Assert.Equal(SkiaSharp.SKColor.Parse("#02d1e8"), pixels.GetPixel(20, 66));
        Assert.Equal(SkiaSharp.SKColor.Parse("#02d1e8"), pixels.GetPixel(100, 160));
    }

    [Fact]
    public void Broken_and_oversized_icons_are_ignored()
    {
        using var folder = new TemporaryFolder();
        File.WriteAllText(Path.Combine(folder.Path, "broken.svg"), "<svg");
        File.WriteAllBytes(Path.Combine(folder.Path, "big.png"), new byte[KeyImages.MaxUserIconBytes + 1]);
        Assert.Null(KeyImages.UserIconSvg(folder.Path, "broken", "#02d1e8"));
        Assert.Null(KeyImages.UserIconSvg(folder.Path, "big", "#02d1e8"));
        Assert.Null(KeyImages.UserIconSvg(folder.Path, "missing", "#02d1e8"));
    }

    [Fact]
    public void Names_and_icons_contrast_with_every_background()
    {
        var colours = new KeyColours();
        Assert.All(new[] { colours.General, colours.Vector, colours.Pixel, colours.Layout }, c => Assert.True(Contrast(c, KeyColours.Ink) >= 4.5, c));
    }

    [Fact]
    public void The_icon_template_uses_the_same_ink()
    {
        var folder = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(folder, "src", "package")))
        {
            folder = Path.GetDirectoryName(folder)!;
        }

        var template = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "src/package/metadata/DefaultIconTemplate.ict")))!;
        Assert.Equal(KeyColours.Ink, "#" + ((uint)template["items"]![1]!["textColor"]! & 0xFFFFFF).ToString("x6"));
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
        var colours = KeyColours.Parse("""{ "general": "#101010", "pixel": "#abcdef" }""");
        Assert.Equal("#abcdef", colours.For("brushTool", "Pixel Tools"));
        Assert.Equal("#101010", colours.For("moveTool", "Tools"));
        Assert.Equal("#abcdef", colours.For("pixelStudio", "Studios"));
        Assert.Equal("#101010", colours.For(null, null));
    }

    [Fact]
    public void A_new_users_colours_file_changes_nothing() => Assert.Equal(new KeyColours(), KeyColours.Parse(KeyColours.UserFileTemplate));

    [Theory]
    [InlineData("""{ "general": "grey" }""")]
    [InlineData("""{ "general": null }""")]
    public void Rejects_unknown_colours(string json) => Assert.Throws<FormatException>(() => KeyColours.Parse(json));

    private static SkiaSharp.SKBitmap Render(BitmapImage image, int size)
    {
        using var builder = new BitmapBuilder(size, size);
        builder.DrawImage(image, 0, 0, size, size);
        return SkiaSharp.SKBitmap.Decode(builder.ToImage().ToArray());
    }

    private static double Contrast(string a, string b)
    {
        static double Luminance(string hex)
        {
            double Part(int at) => Convert.ToInt32(hex[at..(at + 2)], 16) / 255.0 is var v && v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return (0.2126 * Part(1)) + (0.7152 * Part(3)) + (0.0722 * Part(5));
        }

        var (light, dark) = (Math.Max(Luminance(a), Luminance(b)), Math.Min(Luminance(a), Luminance(b)));
        return (light + 0.05) / (dark + 0.05);
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory().FullName;

        public void Dispose() => Directory.Delete(this.Path, recursive: true);
    }
}
