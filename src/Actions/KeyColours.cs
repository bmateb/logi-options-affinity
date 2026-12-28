namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The colours of the keys, as "#rrggbb". The defaults are measured from screenshots of Affinity's dark
    /// interface: its grey, its light icons, and the colours of the Vector, Pixel and Layout studio tabs.
    /// </summary>
    public sealed partial record KeyColours
    {
        /// <summary>What a new user's colours.json says.</summary>
        public const String UserFileTemplate = """
            {
              // The colours of the keys. Remove the // in front of a line to change that colour.
              // "background": "#363636",
              // "foreground": "#f0f0f0",
              // "vector": "#02d1e8",
              // "pixel": "#e77ef5",
              // "layout": "#fd8a78"
            }
            """;

        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        // Which studio's colour the icons of a group have. Groups that belong to every studio are not listed.
        private static readonly Dictionary<String, String> Studios = new()
        {
            ["Vector Tools"] = "vector",
            ["Geometry"] = "vector",
            ["Curves"] = "vector",
            ["Pixel Tools"] = "pixel",
            ["Painting"] = "pixel",
            ["Pixel Selection"] = "pixel",
            ["Photo Tools"] = "pixel",
            ["Auto Corrections"] = "pixel",
            ["Add Adjustment"] = "pixel",
            ["Add Live Filter"] = "pixel",
            ["Layout Tools"] = "layout",
            ["Pages"] = "layout",
            ["Text"] = "layout",
        };

        // Keys that look like Affinity's selected studio tab: dark on the studio's colour.
        private static readonly Dictionary<String, String> Tabs = new()
        {
            ["vectorStudio"] = "vector",
            [nameof(VectorToolsPage)] = "vector",
            ["pixelStudio"] = "pixel",
            [nameof(PixelToolsPage)] = "pixel",
            ["layoutStudio"] = "layout",
            [nameof(LayoutPage)] = "layout",
        };

        public String Background { get; init; } = "#363636";

        public String Foreground { get; init; } = "#f0f0f0";

        public String Vector { get; init; } = "#02d1e8";

        public String Pixel { get; init; } = "#e77ef5";

        public String Layout { get; init; } = "#fd8a78";

        public static KeyColours Parse(String json)
        {
            var colours = JsonSerializer.Deserialize<KeyColours>(json, Options) ?? new KeyColours();
            foreach (var colour in new[] { colours.Background, colours.Foreground, colours.Vector, colours.Pixel, colours.Layout })
            {
                if (colour == null || !HexColour().IsMatch(colour))
                {
                    throw new FormatException($"\"{colour}\" is not a colour. Write it like \"#363636\".");
                }
            }

            return colours;
        }

        /// <param name="key">The id of the button, or the class name of a page.</param>
        /// <param name="group">The group of the button, if it has one.</param>
        public (String Background, String Icon, String Text) For(String key, String group)
        {
            if (key != null && Tabs.TryGetValue(key, out var tab))
            {
                return (this.Studio(tab), "#1a1a1a", "#1a1a1a");
            }

            var icon = group != null && Studios.TryGetValue(group, out var studio) ? this.Studio(studio) : this.Foreground;
            return (this.Background, icon, this.Foreground);
        }

        internal static BitmapColor ToBitmapColour(String hex) => new(
            Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16));

        private String Studio(String name) => name switch
        {
            "vector" => this.Vector,
            "pixel" => this.Pixel,
            _ => this.Layout,
        };

        [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
        private static partial Regex HexColour();
    }
}
