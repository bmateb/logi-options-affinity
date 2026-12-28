namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;

    /// <summary>One button for each "Name.js" in the user's scripts folder.</summary>
    public class UserScriptCommand : PluginDynamicCommand
    {
        protected override Boolean OnLoad()
        {
            foreach (var name in UserScripts.List((DialcraftPlugin)this.Plugin, dials: false))
            {
                this.AddParameter(name, UserScripts.DisplayName(name), "My Scripts");
            }

            return true;
        }

        protected override void RunCommand(String actionParameter) => _ = UserScripts.RunAsync((DialcraftPlugin)this.Plugin, actionParameter, 0);

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            this.TryGetParameter(actionParameter, out var parameter)
                ? KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), actionParameter, parameter.GroupName)
                : null;
    }

    /// <summary>One dial for each "Name.dial.js" in the user's scripts folder.</summary>
    public class UserScriptAdjustment : PluginDynamicAdjustment
    {
        private readonly TickAccumulator _ticks;

        public UserScriptAdjustment()
            : base(hasReset: false) =>
            this._ticks = new TickAccumulator((name, ticks) => UserScripts.RunAsync((DialcraftPlugin)this.Plugin, name, ticks));

        protected override Boolean OnLoad()
        {
            foreach (var name in UserScripts.List((DialcraftPlugin)this.Plugin, dials: true))
            {
                this.AddParameter(name, name[..^UserScripts.DialSuffix.Length], "My Script Dials");
            }

            return true;
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff) => _ = this._ticks.Add(actionParameter, diff);

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize) =>
            this.TryGetParameter(actionParameter, out var parameter)
                ? KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), actionParameter, parameter.GroupName)
                : null;
    }

    internal static class UserScripts
    {
        public const String DialSuffix = ".dial.js";

        public static String DisplayName(String file) => Path.GetFileNameWithoutExtension(file);

        public static String[] List(DialcraftPlugin plugin, Boolean dials)
        {
            plugin.EnsureUserFiles();
            return Directory.GetFiles(plugin.ScriptsDirectory, "*.js")
                .Select(Path.GetFileName)
                .Where(name => name.EndsWith(DialSuffix, StringComparison.OrdinalIgnoreCase) == dials)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        // The file is read on every run, so edits take effect without a restart.
        public static async Task RunAsync(DialcraftPlugin plugin, String name, Int32 ticks)
        {
            String code;
            try
            {
                code = await File.ReadAllTextAsync(Path.Combine(plugin.ScriptsDirectory, Path.GetFileName(name))).ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                PluginLog.Warning(ex, $"Could not read the script {name}");
                plugin.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, $"Could not read the script \"{name}\".");
                return;
            }

            await plugin.TryRunAsync(ScriptLibrary.UserScript(code, ticks)).ConfigureAwait(false);
        }
    }
}
