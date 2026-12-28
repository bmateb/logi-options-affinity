namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.IO;
    using System.Security.Cryptography;
    using System.Threading.Tasks;

    public class DialcraftPlugin : Plugin
    {
        // The shortcuts.json that version 0.2.0 wrote. It holds only old defaults, so it is safe to replace.
        private const String UneditedOldShortcuts = "2f42d5813dbccba80b3d5b2ae519bcad0c8b9e4f101d1c24eef8d071d7328d7d";

        private AffinityClient _client;

        public DialcraftPlugin() => PluginLog.Init(this.Log);

        // Tools, brush size and zoom are sent as keyboard shortcuts.
        public override Boolean UsesApplicationApiOnly => false;

        public override Boolean HasNoApplication => false;

        /// <summary>The user's shortcuts. Set before any action loads.</summary>
        public Shortcuts Shortcuts { get; private set; }

        /// <summary>The colours of the keys.</summary>
        public KeyColours Colours { get; private set; } = new();

        /// <summary>Folder with the user's own scripts.</summary>
        public String ScriptsDirectory { get; private set; }

        /// <summary>Folder with the user's own icons: "id.svg" or "id.png".</summary>
        public String IconsDirectory { get; private set; }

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
            this.IconsDirectory = Path.Combine(folder, "icons");
            Directory.CreateDirectory(this.ScriptsDirectory);
            Directory.CreateDirectory(this.IconsDirectory);

            var file = Path.Combine(folder, "shortcuts.json");
            try
            {
                if (!File.Exists(file) || Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))) == UneditedOldShortcuts)
                {
                    File.WriteAllText(file, Shortcuts.UserFileTemplate);
                }

                this.Shortcuts = Shortcuts.Defaults.With(File.ReadAllText(file));
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Could not read {file}");
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, $"Using the default shortcuts. There is a mistake in {file}: {ex.Message}");
                this.Shortcuts = Shortcuts.Defaults;
            }

            var coloursFile = Path.Combine(folder, "colours.json");
            try
            {
                if (!File.Exists(coloursFile))
                {
                    File.WriteAllText(coloursFile, KeyColours.UserFileTemplate);
                }

                this.Colours = KeyColours.Parse(File.ReadAllText(coloursFile));
            }
            catch (Exception ex)
            {
                PluginLog.Error(ex, $"Could not read {coloursFile}");
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, $"Using the default colours. There is a mistake in {coloursFile}: {ex.Message}");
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

        internal void RunCatalogCommand(String id) => _ = this.TryRunAsync(ScriptLibrary.Command(id), output => ScriptLibrary.ReadAnswer(output));

        /// <summary>Does what an entry of shortcuts.json says: presses keys or scrolls.</summary>
        internal void Press(String keys)
        {
            if (Shortcuts.IsKeys(keys))
            {
                this.SendKeys(keys);
            }
            else
            {
                _ = Task.Run(() => this.Gesture(keys, 1));
            }
        }

        /// <summary>Scrolls. Takes a moment, so do not call it on the plugin's own thread.</summary>
        internal void Gesture(String keys, Int32 times)
        {
            try
            {
                if (Shortcuts.IsKeys(keys))
                {
                    for (var i = 0; i < times; i++)
                    {
                        this.SendKeys(keys);
                    }
                }
                else if (Shortcuts.TryParseScroll(keys, out var step))
                {
                    MacInput.Scroll(step, times);
                }

                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Normal, null);
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "Action failed");
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, ex.Message);
            }
        }

        internal void SendKeys(String keys)
        {
            var (key, modifiers) = Shortcuts.ParseKeys(keys);
            var moved = Shortcuts.CharacterOf(keys) is { } character
                ? KeyLayout.Find(character, modifiers.HasFlag(ModifierKey.Shift), MacInput.TypedBy)
                : null;
            if (moved == null)
            {
                this.ClientApplication.SendKeyboardShortcut(key, modifiers);
                return;
            }

            PluginLog.Info($"Keyboard layout: \"{keys}\" uses key {moved.Code}{(moved.Text == null ? "" : $" with text \"{moved.Text}\"")}");
            _ = Task.Run(() =>
            {
                try
                {
                    MacInput.Press(moved, modifiers);
                }
                catch (Exception ex)
                {
                    PluginLog.Warning(ex, "Action failed");
                    this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, ex.Message);
                }
            });
        }
    }
}
