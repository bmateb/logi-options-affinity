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
            ((DialcraftPlugin)this.Plugin).RunCatalogCommand(actionParameter);

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            this.TryGetParameter(actionParameter, out var parameter)
                ? KeyImages.Draw((DialcraftPlugin)this.Plugin, this.GetType(), actionParameter, parameter.DisplayName, parameter.GroupName, imageSize)
                : null;
    }
}
