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
        public static BitmapImage Draw(DialcraftPlugin plugin, Type action, String id, String name, PluginImageSize size) =>
            (UserIcon(plugin, id) ?? OwnIcon(action, id) ?? OwnIcon(action, null)) is { } icon ? Draw(icon, name, size) : null;

        internal static BitmapImage OwnIcon(Type action, String id)
        {
            using var stream = action.Assembly.GetManifestResourceStream(id == null ? $"{action.FullName}.svg" : $"{action.FullName}___{id}.svg");
            if (stream == null)
            {
                return null;
            }

            using var reader = new StreamReader(stream);
            return BitmapImage.FromSvg(reader.ReadToEnd().Replace("#000", "#fff", StringComparison.Ordinal));
        }

        internal static BitmapImage Draw(BitmapImage icon, String name, PluginImageSize size)
        {
            using var builder = new BitmapBuilder(size);
            builder.Clear(BitmapColor.Black);
            Int32 Part(Double share) => (Int32)Math.Round(builder.Width * share);

            // The smallest keys have no room for a name.
            if (size == PluginImageSize.Width60)
            {
                builder.DrawImage(icon, Part(0.2), Part(0.2), Part(0.6), Part(0.6));
            }
            else
            {
                builder.DrawImage(icon, Part(0.29), Part(0.1), Part(0.42), Part(0.42));
                builder.DrawText(name, Part(0.03), Part(0.58), Part(0.94), Part(0.38));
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
