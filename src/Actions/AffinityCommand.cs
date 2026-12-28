namespace Loupedeck.DialcraftPlugin
{
    using System;

    /// <summary>Buttons that act inside Affinity through scripting.</summary>
    public class AffinityCommand : PluginDynamicCommand
    {
        public AffinityCommand()
        {
            foreach (var action in Catalog.Commands)
            {
                this.AddParameter(action.Id, action.Name, action.Group);
            }
        }

        protected override void RunCommand(String actionParameter) =>
            _ = ((DialcraftPlugin)this.Plugin).TryRunAsync(ScriptLibrary.Command(actionParameter), output => ScriptLibrary.ReadAnswer(output));
    }
}
