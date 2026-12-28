namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// A ready-made page of keys: one key opens it, and Logi Plugin Service adds the back key and further
    /// pages. It shows every button of the given groups, scripted ones first.
    /// </summary>
    public abstract class KeypadPage : PluginDynamicFolder
    {
        private readonly String[] _groups;
        private IReadOnlyDictionary<String, Key> _keys;

        protected KeypadPage(String name, params String[] groups)
        {
            this.DisplayName = name;
            this.GroupName = "Keypad Pages";
            this._groups = groups;
        }

        internal sealed record Key(String Id, String Name, String Group, Type Action, Action Run);

        internal IReadOnlyList<String> Groups => this._groups;

        private DialcraftPlugin Owner => (DialcraftPlugin)this.Plugin;

        public override PluginDynamicFolderNavigation GetNavigationArea(DeviceType _) => PluginDynamicFolderNavigation.ButtonArea;

        public override IEnumerable<String> GetButtonPressActionNames(DeviceType _) => this.Keys().Keys.Select(this.CreateCommandName);

        public override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) =>
            this.Keys().TryGetValue(actionParameter, out var key) ? key.Name : null;

        public override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            this.Keys().TryGetValue(actionParameter, out var key) ? KeyImages.Draw(this.Owner, key.Action, key.Id, key.Name, key.Group, imageSize) : null;

        public override BitmapImage GetButtonImage(PluginImageSize imageSize) =>
            KeyImages.Draw(this.Owner, this.GetType(), null, this.DisplayName, null, imageSize);

        public override void RunCommand(String actionParameter)
        {
            if (this.Keys().TryGetValue(actionParameter, out var key))
            {
                key.Run();
            }
        }

        internal virtual IEnumerable<Key> GetKeys(DialcraftPlugin plugin)
        {
            var scripted = Catalog.Commands
                .Where(action => this._groups.Contains(action.Group))
                .Select(action => new Key(action.Id, action.Name, action.Group, typeof(AffinityCommand), () => plugin.RunCatalogCommand(action.Id)));
            var shortcuts = plugin.Shortcuts.Buttons
                .Where(button => this._groups.Contains(button.Group))
                .Select(button => new Key(button.Id, button.Name, button.Group, typeof(ShortcutCommand), () => plugin.SendKeys(button.Keys)));

            return scripted.Concat(shortcuts).OrderBy(key => Array.IndexOf(this._groups, key.Group));
        }

        private IReadOnlyDictionary<String, Key> Keys()
        {
            if (this._keys == null)
            {
                this.Owner.EnsureUserFiles();
                this._keys = this.GetKeys(this.Owner).ToDictionary(key => $"{key.Action.Name}:{key.Id}");
            }

            return this._keys;
        }
    }

    public class ToolsPage() : KeypadPage("Tools", "Tools");

    public class PixelToolsPage() : KeypadPage("Pixel Tools", "Pixel Tools", "Painting");

    public class VectorToolsPage() : KeypadPage("Vector Tools", "Vector Tools");

    public class LayoutPage() : KeypadPage("Layout", "Layout Tools", "Pages");

    public class StudiosPage() : KeypadPage("Studios", "Studios", "Slice Tools");

    public class LiquifyPage() : KeypadPage("Liquify", "Liquify Tools");

    public class DevelopPage() : KeypadPage("Develop", "Develop Tools");

    public class PanoramaPage() : KeypadPage("Panorama", "Panorama Tools");

    public class FilePage() : KeypadPage("File", "File");

    public class EditPage() : KeypadPage("Edit", "Edit", "Clipboard", "Macros");

    public class ViewPage() : KeypadPage("View", "View");

    public class LayersPage() : KeypadPage("Layers", "Layer");

    public class ArrangePage() : KeypadPage("Arrange", "Align", "Transform");

    public class ShapesPage() : KeypadPage("Shapes and Curves", "Geometry", "Curves");

    public class AdjustmentsPage() : KeypadPage("Adjustments", "Add Adjustment");

    public class FiltersPage() : KeypadPage("Live Filters", "Add Live Filter");

    public class BlendModesPage() : KeypadPage("Blend Modes", "Blend Mode");

    public class PhotoPage() : KeypadPage("Photo", "Auto Corrections", "Photo Tools");

    public class SelectionPage() : KeypadPage("Selection", "Selection", "Pixel Selection");

    public class TextPage() : KeypadPage("Text", "Text");

    /// <summary>The user's own scripts and the shortcuts they added.</summary>
    public class MyButtonsPage() : KeypadPage("My Buttons")
    {
        internal override IEnumerable<Key> GetKeys(DialcraftPlugin plugin)
        {
            var scripts = UserScripts.List(plugin, dials: false)
                .Select(file => new Key(file, UserScripts.DisplayName(file), null, typeof(UserScriptCommand), () => _ = UserScripts.RunAsync(plugin, file, 0)));
            var shortcuts = plugin.Shortcuts.Buttons
                .Where(button => !Shortcuts.Defaults.Buttons.Any(d => d.Id == button.Id))
                .Select(button => new Key(button.Id, button.Name, button.Group, typeof(ShortcutCommand), () => plugin.SendKeys(button.Keys)));
            return scripts.Concat(shortcuts);
        }
    }
}
