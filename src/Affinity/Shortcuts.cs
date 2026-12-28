namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;

    public sealed record ShortcutButton(String Id, String Name, String Group, String Keys);

    public sealed record ShortcutDial(String Id, String Name, String Group, String Left, String Right);

    /// <summary>
    /// Keyboard shortcuts for things scripts cannot reach: tools, brush size, zoom. The user can
    /// change them in a file, because Affinity's own shortcuts can be changed too.
    /// </summary>
    public sealed record Shortcuts(IReadOnlyList<ShortcutButton> Buttons, IReadOnlyList<ShortcutDial> Dials)
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        private static readonly Lazy<Shortcuts> LazyDefaults = new(() =>
        {
            using var stream = typeof(Shortcuts).Assembly.GetManifestResourceStream("shortcuts.json");
            using var reader = new StreamReader(stream);
            return new Shortcuts([], []).With(reader.ReadToEnd());
        });

        /// <summary>Affinity's own shortcuts on macOS, from Resources/shortcuts.json.</summary>
        public static Shortcuts Defaults => LazyDefaults.Value;

        /// <summary>What a new user's shortcuts.json says.</summary>
        public const String UserFileTemplate = """
            {
              // Affinity's default shortcuts are built in. List only your changes and additions here.
              // Same "id": changes that button. New "id": adds one. Mod is the Command key.
              // For example: { "id": "penTool", "keys": "Shift+P" }
              //          or: { "id": "myExport", "name": "My Export", "keys": "Mod+Alt+9" }
              "buttons": [
              ],
              // For example: { "id": "zoom", "left": "Mod+-", "right": "Mod+=" }
              // ScrollUp and ScrollDown scroll at the pointer, for example "Shift+Cmd+ScrollUp".
              "dials": [
              ]
            }
            """;

        /// <summary>Applies a JSON file on top of these shortcuts. An entry with a known id only changes what it mentions.</summary>
        public Shortcuts With(String json)
        {
            var changes = JsonSerializer.Deserialize<Shortcuts>(json, Options);

            var buttons = this.Buttons.ToList();
            foreach (var change in changes?.Buttons ?? [])
            {
                Merge(buttons, b => b.Id == change.Id, old => new ShortcutButton(
                    change.Id, change.Name ?? old?.Name, change.Group ?? old?.Group ?? "My Shortcuts", change.Keys ?? old?.Keys));
            }

            var dials = this.Dials.ToList();
            foreach (var change in changes?.Dials ?? [])
            {
                Merge(dials, d => d.Id == change.Id, old => new ShortcutDial(
                    change.Id, change.Name ?? old?.Name, change.Group ?? old?.Group ?? "My Shortcuts", change.Left ?? old?.Left, change.Right ?? old?.Right));
            }

            // Report a typo when the file is read, not when the key is pressed.
            buttons.ForEach(b => Check(b.Id, b.Name, b.Keys));
            dials.ForEach(d => Check(d.Id, d.Name, d.Left, d.Right));
            return new Shortcuts(buttons, dials);
        }

        /// <summary>Reads keys such as "V", "[" or "Mod+Shift+I". Mod is Command on macOS and Ctrl on Windows.</summary>
        public static (VirtualKeyCode Key, ModifierKey Modifiers) ParseKeys(String keys)
        {
            var (rest, modifiers) = SplitKeys(keys);
            var key = rest switch
            {
                ";" => VirtualKeyCode.Oem1,
                "'" => VirtualKeyCode.Oem7,
                "\\" => VirtualKeyCode.Oem5,
                "[" => VirtualKeyCode.Oem4,
                "]" => VirtualKeyCode.Oem6,
                "-" => VirtualKeyCode.Minus,
                "=" => VirtualKeyCode.Equals,
                "+" => VirtualKeyCode.Add,
                "," => VirtualKeyCode.Comma,
                "." => VirtualKeyCode.Period,
                "/" => VirtualKeyCode.Oem2,
                { Length: 1 } when Char.IsAsciiLetterOrDigit(rest[0]) => Enum.Parse<VirtualKeyCode>("Key" + Char.ToUpperInvariant(rest[0])),
                { Length: > 1 } when Char.IsAsciiLetter(rest[0]) && Enum.TryParse<VirtualKeyCode>(rest, ignoreCase: true, out var named) => named,
                _ => throw new FormatException($"\"{rest}\" in \"{keys}\" is not a key this plugin knows."),
            };
            return (key, modifiers);
        }

        /// <summary>Whether this is a key to press, not scrolling or a menu item.</summary>
        public static Boolean IsKeys(String keys) => !TryParseMenu(keys, out _, out _) && !TryParseScroll(keys, out _, out _);

        /// <summary>Reads "ScrollUp" and "ScrollDown", with modifiers. Direction is 1 for up and -1 for down.</summary>
        public static Boolean TryParseScroll(String keys, out Int32 direction, out ModifierKey modifiers)
        {
            (var rest, modifiers) = SplitKeys(keys);
            direction = rest.ToLowerInvariant() switch { "scrollup" => 1, "scrolldown" => -1, _ => 0 };
            return direction != 0;
        }

        /// <summary>Reads "Menu:Mod++": the item that shows this shortcut in Affinity's menus.</summary>
        public static Boolean TryParseMenu(String keys, out String character, out ModifierKey modifiers)
        {
            const String Prefix = "Menu:";
            var isMenu = keys?.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) == true;
            (character, modifiers) = isMenu ? SplitKeys(keys[Prefix.Length..]) : (null, ModifierKey.None);
            character = character?.ToUpperInvariant();
            return isMenu && (character.Length == 1 ? true : throw new FormatException($"\"{keys}\" needs one character after the modifiers."));
        }

        private static (String Key, ModifierKey Modifiers) SplitKeys(String keys)
        {
            var modifiers = ModifierKey.None;
            var rest = keys?.Trim() ?? "";

            // The key itself may be "+", so only split at a plus that has something after it.
            for (var plus = rest.IndexOf('+'); plus > 0 && plus < rest.Length - 1; plus = rest.IndexOf('+'))
            {
                modifiers |= rest[..plus].Trim().ToLowerInvariant() switch
                {
                    "mod" => ModifierKey.ControlOrCommand,
                    "ctrl" or "control" => ModifierKey.Control,
                    "cmd" or "command" => ModifierKey.Command,
                    "alt" or "option" => ModifierKey.AltOrOption,
                    "shift" => ModifierKey.Shift,
                    var other => throw new FormatException($"\"{other}\" in \"{keys}\" is not a modifier key."),
                };
                rest = rest[(plus + 1)..].Trim();
            }

            return (rest, modifiers);
        }

        private static void Merge<T>(List<T> items, Predicate<T> isSame, Func<T, T> merge)
        {
            var index = items.FindIndex(isSame);
            if (index < 0)
            {
                items.Add(merge(default));
            }
            else
            {
                items[index] = merge(items[index]);
            }
        }

        private static void Check(String id, String name, params String[] keys)
        {
            if (String.IsNullOrWhiteSpace(id) || String.IsNullOrWhiteSpace(name))
            {
                throw new FormatException("Every shortcut needs an \"id\" and a \"name\".");
            }

            foreach (var k in keys)
            {
                if (IsKeys(k))
                {
                    ParseKeys(k);
                }
            }
        }
    }
}
