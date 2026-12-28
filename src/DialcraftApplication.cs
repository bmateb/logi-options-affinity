namespace Loupedeck.DialcraftPlugin
{
    using System;

    /// <summary>Links the plugin to the Affinity app, so its profile comes up when Affinity is in front.</summary>
    public class DialcraftApplication : ClientApplication
    {
        // Affinity 3 (Affinity by Canva). The older separate Photo, Designer and Publisher apps have no scripting.
        protected override String GetBundleName() => "com.canva.affinity";

        protected override String GetProcessName() => "Affinity";

        public override ClientApplicationStatus GetApplicationStatus() => ClientApplicationStatus.Unknown;
    }
}
