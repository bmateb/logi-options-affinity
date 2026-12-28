namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;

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
        private const Int32 IconTop = 14;
        private const Int32 IconSize = 48;

        // For the user's own icons, which may be pixels. Small enough to stay well below 150 KB.
        private const Int32 UserIconKeySize = 400;

        /// <summary>Returns null if there is no icon, so that the key shows only the name.</summary>
        public static BitmapImage Draw(DialcraftPlugin plugin, Type action, String id, String group)
        {
            plugin.EnsureUserFiles();
            var colour = plugin.Colours.For(id, group);
            if (UserIcon(plugin, id) is { } own)
            {
                return DrawUserIcon(own, colour);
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
            var scale = (IconSize / 24.0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            return "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"1024\" height=\"1024\" viewBox=\"0 0 100 100\">" +
                $"<rect width=\"100\" height=\"100\" fill=\"{colour}\"/>" +
                $"<g transform=\"translate({IconLeft} {IconTop}) scale({scale})\" fill=\"none\" stroke=\"{KeyColours.Ink}\" " +
                $"stroke-width=\"1.75\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{shapes}</g></svg>";
        }

        internal static BitmapImage DrawUserIcon(BitmapImage icon, String colour)
        {
            using var builder = new BitmapBuilder(UserIconKeySize, UserIconKeySize);
            builder.Clear(KeyColours.ToBitmapColour(colour));
            const Int32 Size = UserIconKeySize * IconSize / 100;

            // Drawn directly, a single-colour SVG would always come out white.
            var image = icon.IsVectorImage ? icon.VectorToBitmap(Size, Size, KeyColours.ToBitmapColour(KeyColours.Ink)) : icon;
            builder.DrawImage(image, UserIconKeySize * IconLeft / 100, UserIconKeySize * IconTop / 100, Size, Size);
            return builder.ToImage();
        }

        private static BitmapImage UserIcon(DialcraftPlugin plugin, String id)
        {
            foreach (var extension in id == null ? [] : new[] { ".svg", ".png" })
            {
                var file = Path.Combine(plugin.IconsDirectory, Path.GetFileName(id) + extension);
                if (File.Exists(file) && BitmapImage.TryCreateFromFile(file, out var icon))
                {
                    return icon;
                }
            }

            return null;
        }
    }
}
