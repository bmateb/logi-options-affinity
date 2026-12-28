namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;

    /// <summary>
    /// Draws keypad keys: an icon with its name below. Icons are the same files Options+ shows in its action
    /// list (package/actionsymbols), named "class___id.svg". A file in the user's icons folder comes first.
    /// </summary>
    internal static class KeyImages
    {
        /// <summary>Returns null if there is no icon, so that Logi Plugin Service writes the name on the key instead.</summary>
        public static BitmapImage Draw(DialcraftPlugin plugin, Type action, String id, String name, String group, PluginImageSize size)
        {
            plugin.EnsureUserFiles();
            var colours = plugin.Colours.For(id ?? action.Name, group);
            var icon = UserIcon(plugin, id) ?? OwnIcon(action, id) ?? OwnIcon(action, null);
            return icon == null ? null : Draw(icon, name, colours, size);
        }

        internal static BitmapImage OwnIcon(Type action, String id)
        {
            using var stream = action.Assembly.GetManifestResourceStream(id == null ? $"{action.FullName}.svg" : $"{action.FullName}___{id}.svg");
            if (stream == null)
            {
                return null;
            }

            using var reader = new StreamReader(stream);
            return BitmapImage.FromSvg(reader.ReadToEnd());
        }

        internal static BitmapImage Draw(BitmapImage icon, String name, (String Background, String Icon, String Text) colours, PluginImageSize size)
        {
            using var builder = new BitmapBuilder(size);
            builder.Clear(KeyColours.ToBitmapColour(colours.Background));
            Int32 Part(Double share) => (Int32)Math.Round(builder.Width * share);

            // The smallest keys have no room for a name.
            var hasName = size != PluginImageSize.Width60;
            var width = Part(hasName ? 0.42 : 0.6);

            // Drawn directly, a single-colour SVG would always come out white.
            var image = icon.IsVectorImage ? icon.VectorToBitmap(width, width, KeyColours.ToBitmapColour(colours.Icon)) : icon;
            if (!hasName)
            {
                builder.DrawImage(image, Part(0.2), Part(0.2), width, width);
            }
            else
            {
                builder.DrawImage(image, Part(0.29), Part(0.1), width, width);
                builder.DrawText(name, Part(0.03), Part(0.58), Part(0.94), Part(0.38), KeyColours.ToBitmapColour(colours.Text));
            }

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
