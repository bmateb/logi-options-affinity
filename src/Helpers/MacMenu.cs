namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Runtime.InteropServices;
    using System.Text;

    /// <summary>
    /// Chooses an item in Affinity's menus through Apple's Accessibility API. Items are found by the shortcut shown
    /// beside them, so it works in every language and, unlike pressing the keys, on every keyboard layout.
    /// </summary>
    internal static class MacMenu
    {
        public const String NotAllowed =
            "macOS does not let Logi Plugin Service control other apps. Allow it in System Settings > Privacy & Security > Accessibility.";

        private const String ApplicationServices = "/System/Library/Frameworks/ApplicationServices.framework/ApplicationServices";
        private const String CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private const Int32 Success = 0;
        private const Int32 CannotComplete = -25204;

        private static readonly Object Gate = new();
        private static Boolean isLogged;

        // Items found before, because searching all menus takes a while. They stop working when Affinity restarts.
        private static readonly Dictionary<(String Character, Int32 Modifiers), IntPtr> Found = [];

        /// <summary>Chooses the item with this shortcut. Returns false if Affinity has none.</summary>
        public static Boolean Choose(String character, ModifierKey modifiers)
        {
            if (!OperatingSystem.IsMacOS())
            {
                return false;
            }

            if (AXIsProcessTrusted() == 0)
            {
                throw new UnauthorizedAccessException(NotAllowed);
            }

            lock (Gate)
            {
                if (Found.Remove((character, Mask(modifiers)), out var known))
                {
                    var result = Press(known);
                    if (result == Success)
                    {
                        Found[(character, Mask(modifiers))] = known;
                        return true;
                    }

                    // Forgotten even if Affinity may just be busy, because a closed Affinity gives the same answer.
                    CFRelease(known);
                    if (result == CannotComplete)
                    {
                        return true;
                    }
                }

                foreach (var process in Process.GetProcessesByName("Affinity"))
                {
                    using (process)
                    {
                        var app = AXUIElementCreateApplication(process.Id);
                        try
                        {
                            _ = AXUIElementSetMessagingTimeout(app, 2);
                            var menuBar = Copy(app, "AXMenuBar");
                            if (menuBar == IntPtr.Zero)
                            {
                                continue;
                            }

                            try
                            {
                                if (ForEachChild(menuBar, item => ChooseIn(item, character, Mask(modifiers), 0)))
                                {
                                    return true;
                                }

                                // Items without a shortcut are left out: they can be names of documents.
                                Log(menuBar);
                            }
                            finally
                            {
                                CFRelease(menuBar);
                            }
                        }
                        finally
                        {
                            CFRelease(app);
                        }
                    }
                }
            }

            return false;
        }

        /// <summary>The value of AXMenuItemCmdModifiers: Command is implied, and 8 means "without Command".</summary>
        internal static Int32 Mask(ModifierKey modifiers) =>
            (modifiers.HasFlag(ModifierKey.Shift) ? 1 : 0) |
            (modifiers.HasFlag(ModifierKey.AltOrOption) ? 2 : 0) |
            (modifiers.HasFlag(ModifierKey.Control) ? 4 : 0) |
            (modifiers.HasFlag(ModifierKey.Command) || modifiers.HasFlag(ModifierKey.ControlOrCommand) ? 0 : 8);

        private static Boolean ChooseIn(IntPtr element, String character, Int32 modifiers, Int32 depth)
        {
            if (CopyString(element, "AXMenuItemCmdChar") == character && CopyNumber(element, "AXMenuItemCmdModifiers") == modifiers)
            {
                // "Cannot complete" also means that Affinity was busy with it for longer than the timeout.
                if (Press(element) is var result && result is not (Success or CannotComplete))
                {
                    throw new InvalidOperationException($"Affinity did not accept the menu item (error {result}).");
                }

                Found[(character, modifiers)] = CFRetain(element);
                return true;
            }

            return depth < 6 && ForEachChild(element, child => ChooseIn(child, character, modifiers, depth + 1));
        }

        private static Int32 Press(IntPtr item)
        {
            var action = CreateString("AXPress");
            var result = AXUIElementPerformAction(item, action);
            CFRelease(action);
            return result;
        }

        private static void Log(IntPtr menuBar)
        {
            if (!isLogged)
            {
                isLogged = true;
                var text = new StringBuilder();
                Describe(menuBar, text, 0);
                PluginLog.Info($"Menu shortcuts: {text}");
            }
        }

        private static void Describe(IntPtr element, StringBuilder text, Int32 depth)
        {
            if (CopyString(element, "AXMenuItemCmdChar") is { Length: > 0 } character)
            {
                text.Append($"{CopyString(element, "AXTitle")} [{character} {CopyNumber(element, "AXMenuItemCmdModifiers")}]; ");
            }

            if (depth < 7)
            {
                ForEachChild(element, child =>
                {
                    Describe(child, text, depth + 1);
                    return false;
                });
            }
        }

        /// <summary>Stops and returns true at the first child for which the function does.</summary>
        private static Boolean ForEachChild(IntPtr element, Func<IntPtr, Boolean> visit)
        {
            var children = Copy(element, "AXChildren");
            if (children == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                if (CFGetTypeID(children) != CFArrayGetTypeID())
                {
                    return false;
                }

                var count = CFArrayGetCount(children);
                for (nint i = 0; i < count; i++)
                {
                    if (visit(CFArrayGetValueAtIndex(children, i)))
                    {
                        return true;
                    }
                }

                return false;
            }
            finally
            {
                CFRelease(children);
            }
        }

        private static IntPtr Copy(IntPtr element, String attribute)
        {
            var name = CreateString(attribute);
            try
            {
                return AXUIElementCopyAttributeValue(element, name, out var value) == Success ? value : IntPtr.Zero;
            }
            finally
            {
                CFRelease(name);
            }
        }

        private static String CopyString(IntPtr element, String attribute)
        {
            var value = Copy(element, attribute);
            if (value == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                if (CFGetTypeID(value) != CFStringGetTypeID())
                {
                    return null;
                }

                var characters = new Char[CFStringGetLength(value)];
                CFStringGetCharacters(value, new Range { Length = characters.Length }, characters);
                return new String(characters);
            }
            finally
            {
                CFRelease(value);
            }
        }

        private static Int32? CopyNumber(IntPtr element, String attribute)
        {
            var value = Copy(element, attribute);
            if (value == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                const nint SInt32 = 3;
                return CFGetTypeID(value) == CFNumberGetTypeID() && CFNumberGetValue(value, SInt32, out var number) != 0 ? number : null;
            }
            finally
            {
                CFRelease(value);
            }
        }

        private static IntPtr CreateString(String text) => CFStringCreateWithCharacters(IntPtr.Zero, text.ToCharArray(), text.Length);

        [StructLayout(LayoutKind.Sequential)]
        private struct Range
        {
            public nint Location;
            public nint Length;
        }

        [DllImport(ApplicationServices)]
        private static extern Byte AXIsProcessTrusted();

        [DllImport(ApplicationServices)]
        private static extern IntPtr AXUIElementCreateApplication(Int32 processId);

        [DllImport(ApplicationServices)]
        private static extern Int32 AXUIElementSetMessagingTimeout(IntPtr element, Single seconds);

        [DllImport(ApplicationServices)]
        private static extern Int32 AXUIElementCopyAttributeValue(IntPtr element, IntPtr attribute, out IntPtr value);

        [DllImport(ApplicationServices)]
        private static extern Int32 AXUIElementPerformAction(IntPtr element, IntPtr action);

        [DllImport(CoreFoundation, CharSet = CharSet.Unicode)]
        private static extern IntPtr CFStringCreateWithCharacters(IntPtr allocator, Char[] characters, nint length);

        [DllImport(CoreFoundation)]
        private static extern nint CFStringGetLength(IntPtr text);

        [DllImport(CoreFoundation, CharSet = CharSet.Unicode)]
        private static extern void CFStringGetCharacters(IntPtr text, Range range, [Out] Char[] characters);

        [DllImport(CoreFoundation)]
        private static extern nuint CFGetTypeID(IntPtr reference);

        [DllImport(CoreFoundation)]
        private static extern nuint CFStringGetTypeID();

        [DllImport(CoreFoundation)]
        private static extern nuint CFArrayGetTypeID();

        [DllImport(CoreFoundation)]
        private static extern nuint CFNumberGetTypeID();

        [DllImport(CoreFoundation)]
        private static extern nint CFArrayGetCount(IntPtr array);

        [DllImport(CoreFoundation)]
        private static extern IntPtr CFArrayGetValueAtIndex(IntPtr array, nint index);

        [DllImport(CoreFoundation)]
        private static extern Byte CFNumberGetValue(IntPtr number, nint type, out Int32 value);

        [DllImport(CoreFoundation)]
        private static extern IntPtr CFRetain(IntPtr reference);

        [DllImport(CoreFoundation)]
        private static extern void CFRelease(IntPtr reference);
    }
}
