namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text.Json;

    public sealed record ShortcutButton(String Id, String Name, String Group, String Keys);

    public sealed record ShortcutDial(String Id, String Name, String Group, String Left, String Right);

    /// <summary>
    /// Keyboard shortcuts for things scripts cannot reach: tools, brush size, zoom. They live in a file the
    /// user can edit, because Affinity's own shortcuts can be changed.
    /// </summary>
    public sealed record Shortcuts(IReadOnlyList<ShortcutButton> Buttons, IReadOnlyList<ShortcutDial> Dials)
    {
        private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        public static Shortcuts Parse(String json)
        {
            var parsed = JsonSerializer.Deserialize<Shortcuts>(json, Options);
            var result = new Shortcuts(parsed?.Buttons ?? [], parsed?.Dials ?? []);

            // Report a typo when the file is read, not when the key is pressed.
            foreach (var button in result.Buttons)
            {
                Check(button.Id, button.Name, button.Keys);
            }

            foreach (var dial in result.Dials)
            {
                Check(dial.Id, dial.Name, dial.Left, dial.Right);
            }

            return result;
        }

        public static String DefaultJson()
        {
            using var stream = typeof(Shortcuts).Assembly.GetManifestResourceStream("shortcuts.json");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        /// <summary>Reads keys such as "V", "[" or "Mod+Shift+I". Mod is Command on macOS and Ctrl on Windows.</summary>
        public static (VirtualKeyCode Key, ModifierKey Modifiers) ParseKeys(String keys)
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

            var key = rest switch
            {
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

        private static void Check(String id, String name, params String[] keys)
        {
            if (String.IsNullOrWhiteSpace(id) || String.IsNullOrWhiteSpace(name))
            {
                throw new FormatException("Every shortcut needs an \"id\" and a \"name\".");
            }

            foreach (var k in keys)
            {
                ParseKeys(k);
            }
        }
    }
}
