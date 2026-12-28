namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Linq;
    using System.Threading.Tasks;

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
                plugin.Press(button.Keys);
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
        // Scrolling and menus take a moment, so turns that arrive meanwhile are merged.
        private readonly TickAccumulator _ticks;

        public ShortcutAdjustment()
            : base(hasReset: false) =>
            this._ticks = new TickAccumulator((id, ticks) =>
            {
                var plugin = (DialcraftPlugin)this.Plugin;
                var dial = plugin.Shortcuts.Dials.First(d => d.Id == id);
                plugin.Gesture(ticks < 0 ? dial.Left : dial.Right, Math.Abs(ticks));
                return Task.CompletedTask;
            });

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
                if (!Shortcuts.IsKeys(dial.Left) || !Shortcuts.IsKeys(dial.Right))
                {
                    _ = this._ticks.Add(actionParameter, diff);
                    return;
                }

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
