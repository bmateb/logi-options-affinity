namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Threading;

    /// <summary>
    /// Scrolls with modifier keys held, for gestures that have no shortcut, such as rotating the canvas, and presses
    /// keys that are not where a US keyboard has them. Uses Apple's Quartz Event Services, because the Logi SDK has neither.
    /// </summary>
    internal static class MacInput
    {
        private const String CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        private const String CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private const UInt32 UnitLine = 1;
        private const UInt32 HidEventTap = 0;
        private static readonly Object Gate = new();

        /// <summary>Repeats a scroll step. Waits, so do not call it on the plugin's own thread.</summary>
        public static void Scroll(ScrollStep step, Int32 times) => Hold(step.Modifiers, held =>
        {
            for (var i = 0; i < times; i++)
            {
                Post(CGEventCreateScrollWheelEvent2(IntPtr.Zero, UnitLine, 1, step.Direction, 0, 0), held);
            }

            // Time for Affinity to handle the scrolling while the keys are down.
            Thread.Sleep(40);
        });

        /// <summary>Presses a key. Waits, so do not call it on the plugin's own thread.</summary>
        public static void Press(KeyPress key, ModifierKey modifiers) => Hold(modifiers, held =>
        {
            foreach (var isDown in new[] { true, false })
            {
                var input = CGEventCreateKeyboardEvent(IntPtr.Zero, key.Code, isDown);
                if (key.Text != null && input != IntPtr.Zero)
                {
                    CGEventKeyboardSetUnicodeString(input, (nuint)key.Text.Length, key.Text.ToCharArray());
                }

                Post(input, held);
                Thread.Sleep(5);
            }
        });

        /// <summary>The character that a key types without modifiers on the current keyboard, or null if unknown.</summary>
        public static String TypedBy(UInt16 keyCode)
        {
            var input = OperatingSystem.IsMacOS() ? CGEventCreateKeyboardEvent(IntPtr.Zero, keyCode, true) : IntPtr.Zero;
            if (input == IntPtr.Zero)
            {
                return null;
            }

            CGEventSetFlags(input, 0);
            var characters = new Char[4];
            CGEventKeyboardGetUnicodeString(input, (nuint)characters.Length, out var length, characters);
            CFRelease(input);
            return length == 0 ? null : new String(characters, 0, (Int32)length);
        }

        private static void Hold(ModifierKey modifiers, Action<UInt64> act)
        {
            if (!OperatingSystem.IsMacOS())
            {
                throw new PlatformNotSupportedException("This works on macOS only.");
            }

            // One at a time, so that the modifiers of one action do not change another.
            lock (Gate)
            {
                // Affinity ignores modifiers that are only noted on the scroll event, so the keys are really pressed.
                var held = 0UL;
                var pressed = new Stack<(UInt16 Code, UInt64 Flag)>();
                try
                {
                    foreach (var key in Keys(modifiers))
                    {
                        held |= key.Flag;
                        pressed.Push(key);
                        Post(CGEventCreateKeyboardEvent(IntPtr.Zero, key.Code, true), held);
                    }

                    if (pressed.Count > 0)
                    {
                        Thread.Sleep(10);
                    }

                    act(held);
                }
                finally
                {
                    while (pressed.TryPop(out var key))
                    {
                        held &= ~key.Flag;
                        Post(CGEventCreateKeyboardEvent(IntPtr.Zero, key.Code, false), held);
                    }
                }
            }

            // Asked last: macOS drops the events without saying so.
            if (!CGPreflightPostEventAccess())
            {
                throw new UnauthorizedAccessException(
                    "macOS does not let Logi Plugin Service control other apps. Allow it in System Settings > Privacy & Security > Accessibility.");
            }
        }

        /// <summary>The left-hand modifier keys: their key codes and CGEventFlags.</summary>
        internal static IEnumerable<(UInt16 Code, UInt64 Flag)> Keys(ModifierKey modifiers)
        {
            if (modifiers.HasFlag(ModifierKey.Control))
            {
                yield return (59, 0x40000);
            }

            if (modifiers.HasFlag(ModifierKey.AltOrOption))
            {
                yield return (58, 0x80000);
            }

            if (modifiers.HasFlag(ModifierKey.Shift))
            {
                yield return (56, 0x20000);
            }

            if (modifiers.HasFlag(ModifierKey.Command) || modifiers.HasFlag(ModifierKey.ControlOrCommand))
            {
                yield return (55, 0x100000);
            }
        }

        private static void Post(IntPtr input, UInt64 flags)
        {
            if (input == IntPtr.Zero)
            {
                throw new InvalidOperationException("macOS could not create an input event.");
            }

            CGEventSetFlags(input, flags);
            CGEventPost(HidEventTap, input);
            CFRelease(input);
        }

        // Not the older CGEventCreateScrollWheelEvent: it takes a variable number of arguments, which .NET cannot pass on Apple silicon.
        [DllImport(CoreGraphics)]
        private static extern IntPtr CGEventCreateScrollWheelEvent2(IntPtr source, UInt32 units, UInt32 wheelCount, Int32 wheel1, Int32 wheel2, Int32 wheel3);

        [DllImport(CoreGraphics)]
        private static extern IntPtr CGEventCreateKeyboardEvent(IntPtr source, UInt16 keyCode, [MarshalAs(UnmanagedType.I1)] Boolean isDown);

        [DllImport(CoreGraphics, CharSet = CharSet.Unicode)]
        private static extern void CGEventKeyboardGetUnicodeString(IntPtr input, nuint maxLength, out nuint length, [Out] Char[] characters);

        [DllImport(CoreGraphics, CharSet = CharSet.Unicode)]
        private static extern void CGEventKeyboardSetUnicodeString(IntPtr input, nuint length, Char[] characters);

        [DllImport(CoreGraphics)]
        private static extern void CGEventSetFlags(IntPtr input, UInt64 flags);

        [DllImport(CoreGraphics)]
        private static extern void CGEventPost(UInt32 tap, IntPtr input);

        [DllImport(CoreGraphics)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern Boolean CGPreflightPostEventAccess();

        [DllImport(CoreFoundation)]
        private static extern void CFRelease(IntPtr reference);
    }
}
