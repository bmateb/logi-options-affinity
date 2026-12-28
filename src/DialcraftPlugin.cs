namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;
    using System.Threading.Tasks;

    public class DialcraftPlugin : Plugin
    {
        private AffinityClient _client;

        public DialcraftPlugin() => PluginLog.Init(this.Log);

        // Tools, brush size and zoom are sent as keyboard shortcuts.
        public override Boolean UsesApplicationApiOnly => false;

        public override Boolean HasNoApplication => false;

        /// <summary>The user's shortcuts. Set before any action loads.</summary>
        public Shortcuts Shortcuts { get; private set; }

        /// <summary>Folder with the user's own scripts.</summary>
        public String ScriptsDirectory { get; private set; }

        public override void Load()
        {
            this._client = new AffinityClient();
            this.EnsureUserFiles();
        }

        public override void Unload() => this._client?.Dispose();

        /// <summary>Reads the user's files. Safe to call more than once: actions may load before the plugin does.</summary>
        internal void EnsureUserFiles()
        {
            if (this.Shortcuts != null)
            {
                return;
            }

            var folder = this.GetPluginDataDirectory();
            this.ScriptsDirectory = Path.Combine(folder, "scripts");
            Directory.CreateDirectory(this.ScriptsDirectory);

            var file = Path.Combine(folder, "shortcuts.json");
            if (!File.Exists(file))
            {
                File.WriteAllText(file, Shortcuts.DefaultJson());
            }

            try
            {
                this.Shortcuts = Shortcuts.Parse(File.ReadAllText(file));
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Could not read {file}");
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, $"Using the default shortcuts. There is a mistake in {file}: {ex.Message}");
                this.Shortcuts = Shortcuts.Parse(Shortcuts.DefaultJson());
            }

            PluginLog.Info($"User files are in {folder}");
        }

        /// <summary>Runs a script and reports problems to the user. Returns false if it failed.</summary>
        internal async Task<Boolean> TryRunAsync(String script, Action<String> onOutput = null)
        {
            try
            {
                var output = await this._client.ExecuteAsync(script).ConfigureAwait(false);
                onOutput?.Invoke(output);
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Normal, null);
                return true;
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "Action failed");
                var isConnectionProblem = ex is AffinityException { IsConnectionProblem: true };
                this.OnPluginStatusChanged(isConnectionProblem ? Loupedeck.PluginStatus.Error : Loupedeck.PluginStatus.Warning, ex.Message);
                return false;
            }
        }

        internal void SendKeys(String keys)
        {
            var (key, modifiers) = Shortcuts.ParseKeys(keys);
            this.ClientApplication.SendKeyboardShortcut(key, modifiers);
        }
    }
}
