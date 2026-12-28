namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;

    /// <summary>A key to press: its macOS key code and, if the keyboard has no key for the character, the text to send with it.</summary>
    public sealed record KeyPress(UInt16 Code, String Text);

    /// <summary>Finds the key for a character. The Logi SDK knows only where it is on a US keyboard.</summary>
    public static class KeyLayout
    {
        private const String Plain = "`1234567890-=[]\\;',./";
        private const String Shifted = "~!@#$%^&*()_+{}|:\"<>?";
        private const UInt16 LastCharacterKey = 50;

        // Where characters are on a US keyboard: kVK_ANSI_* in Apple's Events.h.
        private static readonly Dictionary<Char, UInt16> UsKeys = new()
        {
            ['a'] = 0, ['s'] = 1, ['d'] = 2, ['f'] = 3, ['h'] = 4, ['g'] = 5, ['z'] = 6, ['x'] = 7, ['c'] = 8, ['v'] = 9,
            ['b'] = 11, ['q'] = 12, ['w'] = 13, ['e'] = 14, ['r'] = 15, ['y'] = 16, ['t'] = 17, ['1'] = 18, ['2'] = 19,
            ['3'] = 20, ['4'] = 21, ['6'] = 22, ['5'] = 23, ['='] = 24, ['9'] = 25, ['7'] = 26, ['-'] = 27, ['8'] = 28,
            ['0'] = 29, [']'] = 30, ['o'] = 31, ['u'] = 32, ['['] = 33, ['i'] = 34, ['p'] = 35, ['l'] = 37, ['j'] = 38,
            ['\''] = 39, ['k'] = 40, [';'] = 41, ['\\'] = 42, [','] = 43, ['/'] = 44, ['n'] = 45, ['m'] = 46, ['.'] = 47, ['`'] = 50,
        };

        /// <summary>
        /// Returns null if the key is where a US keyboard has it, or if that is unknown: then the SDK can press it.
        /// The function gives the character that a key types without modifiers on the current keyboard.
        /// </summary>
        public static KeyPress Find(Char character, Boolean isShift, Func<UInt16, String> typedBy)
        {
            character = Char.ToLowerInvariant(character);
            if (!UsKeys.TryGetValue(character, out var usKey))
            {
                return null;
            }

            var wanted = character.ToString();
            var onUsKey = typedBy(usKey);
            if (String.IsNullOrEmpty(onUsKey) || onUsKey == wanted)
            {
                return null;
            }

            for (UInt16 code = 0; code <= LastCharacterKey; code++)
            {
                if (typedBy(code) == wanted)
                {
                    return new KeyPress(code, null);
                }
            }

            // Such as "[", which needs Option on many keyboards. Holding Option would make it a different shortcut,
            // so send what a US keyboard sends.
            var index = Plain.IndexOf(character);
            var text = !isShift ? character : index < 0 ? Char.ToUpperInvariant(character) : Shifted[index];
            return new KeyPress(usKey, text.ToString());
        }
    }
}
