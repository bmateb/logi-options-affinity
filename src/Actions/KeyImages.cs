namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Xml;
    using System.Xml.Linq;

    /// <summary>
    /// Draws keys: the action's icon on the colour of its studio. The picture has no name in it, because Logi
    /// Plugin Service writes that on top. package/metadata/DefaultIconTemplate.ict makes the picture fill the key
    /// and places the name in the space left free here.
    /// Icons are the files Options+ shows in its action list (package/actionsymbols), named "class___id.svg".
    /// A file in the user's icons folder comes first.
    /// </summary>
    internal static class KeyImages
    {
        // In percent of the key.
        private const Int32 IconLeft = 26;
        private const Int32 IconTop = 9;
        private const Int32 IconSize = 48;

        // Files above this are ignored, so that a key's image stays below 150 KB as text.
        internal const Int32 MaxUserIconBytes = 100_000;

        /// <summary>Returns null if there is no icon, so that the key shows only the name.</summary>
        public static BitmapImage Draw(DialcraftPlugin plugin, Type action, String id, String group)
        {
            plugin.EnsureUserFiles();
            var colour = plugin.Colours.For(id, group);
            if (id != null && UserIconSvg(plugin.IconsDirectory, id, colour) is { } own && BitmapImage.TryCreateFromSvg(own, out var image))
            {
                return image;
            }

            return (IconSvg(action, id) ?? IconSvg(action, null)) is { } icon ? BitmapImage.FromSvg(KeySvg(icon, colour)) : null;
        }

        internal static String IconSvg(Type action, String id)
        {
            using var stream = action.Assembly.GetManifestResourceStream(id == null ? $"{action.FullName}.svg" : $"{action.FullName}___{id}.svg");
            if (stream == null)
            {
                return null;
            }

            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <summary>A vector image, so it is sharp at every size.</summary>
        internal static String KeySvg(String icon, String colour)
        {
            var shapes = icon[(icon.IndexOf('>', StringComparison.Ordinal) + 1)..icon.LastIndexOf("</svg>", StringComparison.Ordinal)]
                .Replace("#000", KeyColours.Ink, StringComparison.Ordinal);
            var scale = (IconSize / 24.0).ToString(CultureInfo.InvariantCulture);
            return Key(colour, $"<g transform=\"translate({IconLeft} {IconTop}) scale({scale})\" fill=\"none\" stroke=\"{KeyColours.Ink}\" " +
                $"stroke-width=\"1.75\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{shapes}</g>");
        }

        /// <summary>The key with the user's own icon, or null if there is none that can be used.</summary>
        internal static String UserIconSvg(String directory, String id, String colour)
        {
            foreach (var extension in new[] { ".svg", ".png" })
            {
                var file = new FileInfo(Path.Combine(directory, Path.GetFileName(id) + extension));
                if (!file.Exists || file.Length > MaxUserIconBytes)
                {
                    continue;
                }

                try
                {
                    return Key(colour, extension == ".svg" ? NestedSvg(file.FullName) : PngElement(File.ReadAllBytes(file.FullName)));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException)
                {
                    // Unreadable, or not an SVG. Use the plugin's icon.
                }
            }

            return null;
        }

        // The SDK paints an image white if its shapes have only one colour, and does not count pictures. The first
        // rectangle, hidden behind the background, is there to be a second colour.
        private static String Key(String colour, String icon) =>
            "<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"1024\" height=\"1024\" viewBox=\"0 0 100 100\">" +
            $"<rect x=\"40\" y=\"40\" width=\"20\" height=\"20\" fill=\"{KeyColours.Ink}\"/>" +
            $"<rect width=\"100\" height=\"100\" fill=\"{colour}\"/>{icon}</svg>";

        private static String PngElement(Byte[] png) =>
            $"<image x=\"{IconLeft}\" y=\"{IconTop}\" width=\"{IconSize}\" height=\"{IconSize}\" xlink:href=\"data:image/png;base64,{Convert.ToBase64String(png)}\"/>";

        private static String NestedSvg(String file)
        {
            using var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null });
            var svg = XDocument.Load(reader).Root;
            if (svg.Name.LocalName != "svg")
            {
                throw new XmlException("Not an SVG file.");
            }

            if (svg.Attribute("viewBox") == null)
            {
                svg.SetAttributeValue("viewBox", $"0 0 {Pixels(svg, "width")} {Pixels(svg, "height")}");
            }

            svg.SetAttributeValue("x", IconLeft);
            svg.SetAttributeValue("y", IconTop);
            svg.SetAttributeValue("width", IconSize);
            svg.SetAttributeValue("height", IconSize);
            return $"<g color=\"{KeyColours.Ink}\">{svg.ToString(SaveOptions.DisableFormatting)}</g>";
        }

        private static String Pixels(XElement svg, String attribute) =>
            svg.Attribute(attribute)?.Value.Replace("px", "", StringComparison.Ordinal) is { } value &&
            Double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pixels) && pixels > 0
                ? pixels.ToString(CultureInfo.InvariantCulture)
                : "24";
    }
}
