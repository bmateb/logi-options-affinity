namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Diagnostics;
    using System.IO;

    /// <summary>Opens the folder with shortcuts.json and the user's scripts.</summary>
    public class OpenFolderCommand : PluginDynamicCommand
    {
        public OpenFolderCommand()
            : base("Open My Files", "Opens the folder with your shortcuts and scripts", "Customise")
        {
        }

        protected override void RunCommand(String actionParameter)
        {
            var plugin = (DialcraftPlugin)this.Plugin;
            using var process = Process.Start(new ProcessStartInfo(Path.GetDirectoryName(plugin.ScriptsDirectory)) { UseShellExecute = true });
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), null, this.DisplayName, null, imageSize);
    }
}
