namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Linq;

    /// <summary>Buttons from the user's shortcuts.json.</summary>
    public class ShortcutCommand : PluginDynamicCommand
    {
        protected override Boolean OnLoad()
        {
            var plugin = (DialcraftPlugin)this.Plugin;
            plugin.EnsureUserFiles();
            foreach (var button in plugin.Shortcuts.Buttons)
            {
                this.AddParameter(button.Id, button.Name, button.Group);
            }

            return true;
        }

        protected override void RunCommand(String actionParameter)
        {
            var plugin = (DialcraftPlugin)this.Plugin;
            if (plugin.Shortcuts.Buttons.FirstOrDefault(b => b.Id == actionParameter) is { } button)
            {
                plugin.SendKeys(button.Keys);
            }
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            this.TryGetParameter(actionParameter, out var parameter)
                ? KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), actionParameter, parameter.GroupName)
                : null;
    }

    /// <summary>Dials from the user's shortcuts.json: one key press per tick.</summary>
    public class ShortcutAdjustment : PluginDynamicAdjustment
    {
        public ShortcutAdjustment()
            : base(hasReset: false)
        {
        }

        protected override Boolean OnLoad()
        {
            var plugin = (DialcraftPlugin)this.Plugin;
            plugin.EnsureUserFiles();
            foreach (var dial in plugin.Shortcuts.Dials)
            {
                this.AddParameter(dial.Id, dial.Name, dial.Group + " Dials");
            }

            return true;
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff)
        {
            var plugin = (DialcraftPlugin)this.Plugin;
            if (plugin.Shortcuts.Dials.FirstOrDefault(d => d.Id == actionParameter) is { } dial)
            {
                PluginLog.Info($"Dial {dial.Id} turned by {diff}");
                for (var i = 0; i < Math.Abs(diff); i++)
                {
                    plugin.SendKeys(diff < 0 ? dial.Left : dial.Right);
                }
            }
        }

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize) =>
            this.TryGetParameter(actionParameter, out var parameter)
                ? KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), actionParameter, parameter.GroupName)
                : null;
    }
}
