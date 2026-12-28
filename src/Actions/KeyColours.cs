namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Text.RegularExpressions;

    /// <summary>
    /// The background colours of the keys, as "#rrggbb". Vector, Pixel and Layout are the colours of those studios'
    /// tabs in Affinity, measured from screenshots. General is Affinity's brand green.
    /// </summary>
    public sealed partial record KeyColours
    {
        /// <summary>The colour of icons and names. The name's is set in package/metadata/DefaultIconTemplate.ict.</summary>
        public const String Ink = "#242424";

        /// <summary>What a new user's colours.json says.</summary>
        public const String UserFileTemplate = """
            {
              // The background colours of the keys. Remove the // in front of a line to change that colour.
              // Icons and names are dark grey, so choose light colours.
              // "general": "#a7f175",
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

        // Groups that belong to one studio. The others have the general colour.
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
            ["Adjustment Dials"] = "pixel",
            ["Live Filter Dials"] = "pixel",
            ["Painting Dials"] = "pixel",
            ["Liquify Tools"] = "pixel",
            ["Develop Tools"] = "pixel",
            ["Panorama Tools"] = "pixel",
            ["Layout Tools"] = "layout",
            ["Pages"] = "layout",
            ["Text"] = "layout",
            ["Text Dials"] = "layout",
            ["Curves Dials"] = "vector",
        };

        public String General { get; init; } = "#a7f175";

        public String Vector { get; init; } = "#02d1e8";

        public String Pixel { get; init; } = "#e77ef5";

        public String Layout { get; init; } = "#fd8a78";

        public static KeyColours Parse(String json)
        {
            var colours = JsonSerializer.Deserialize<KeyColours>(json, Options) ?? new KeyColours();
            foreach (var colour in new[] { colours.General, colours.Vector, colours.Pixel, colours.Layout })
            {
                if (colour == null || !HexColour().IsMatch(colour))
                {
                    throw new FormatException($"\"{colour}\" is not a colour. Write it like \"#a7f175\".");
                }
            }

            return colours;
        }

        /// <summary>The background of a button, from its id and group. Either may be null.</summary>
        public String For(String id, String group) => id switch
        {
            // The keys that switch studio have the colour of the studio they open.
            "vectorStudio" => this.Vector,
            "pixelStudio" or "developStudio" or "panoramaStudio" => this.Pixel,
            "layoutStudio" => this.Layout,
            _ => (group == null ? null : Studios.GetValueOrDefault(group)) switch
            {
                "vector" => this.Vector,
                "pixel" => this.Pixel,
                "layout" => this.Layout,
                _ => this.General,
            },
        };

        internal static BitmapColor ToBitmapColour(String hex) => new(
            Convert.ToInt32(hex[1..3], 16), Convert.ToInt32(hex[3..5], 16), Convert.ToInt32(hex[5..7], 16));

        [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
        private static partial Regex HexColour();
    }
}
