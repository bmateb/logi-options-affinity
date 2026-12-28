namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading.Tasks;

    /// <summary>Dials that act inside Affinity through scripting. Pressing one resets its value.</summary>
    public class AffinityDial : PluginDynamicAdjustment
    {
        // Last value Affinity reported per dial. It can be out of date after the user selects another layer.
        private readonly ConcurrentDictionary<String, String> _values = new();
        private readonly TickAccumulator _ticks;

        public AffinityDial()
            : base(hasReset: true)
        {
            this._ticks = new TickAccumulator((dial, ticks) =>
            {
                PluginLog.Info($"Dial {dial} turned by {ticks}");
                return this.RunAsync(dial, ScriptLibrary.Turn(dial, ticks));
            });
            foreach (var action in Catalog.Dials)
            {
                this.AddParameter(action.Id, action.Name, action.Group);
            }
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff) => _ = this._ticks.Add(actionParameter, diff);

        protected override void RunCommand(String actionParameter)
        {
            if (!Catalog.DialsWithoutReset.Contains(actionParameter))
            {
                _ = this.RunAsync(actionParameter, ScriptLibrary.Reset(actionParameter));
            }
        }

        protected override String GetAdjustmentValue(String actionParameter) =>
            actionParameter != null && this._values.TryGetValue(actionParameter, out var value) ? value : null;

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize) =>
            this.TryGetParameter(actionParameter, out var parameter)
                ? KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), actionParameter, parameter.GroupName)
                : null;

        private Task RunAsync(String dial, String script) =>
            ((DialcraftPlugin)this.Plugin).TryRunAsync(script, output =>
            {
                var answer = ScriptLibrary.ReadAnswer(output);
                PluginLog.Info($"Dial {dial} is now {answer ?? "changed"}");
                if (answer is { } value)
                {
                    this._values[dial] = value;
                    this.AdjustmentValueChanged(dial);
                }
            });
    }
}
