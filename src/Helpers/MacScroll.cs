namespace Loupedeck.DialcraftPlugin
{
    using System;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Scrolls with modifier keys held, for gestures that have no shortcut, such as rotating the canvas.
    /// Uses Apple's Quartz Event Services, because the Logi SDK has no scrolling. The app under the pointer gets it.
    /// </summary>
    internal static class MacScroll
    {
        private const String CoreGraphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
        private const String CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        private const UInt32 UnitLine = 1;
        private const UInt32 HidEventTap = 0;

        /// <summary>Scrolls by a number of wheel steps; positive is up.</summary>
        public static void Send(Int32 steps, ModifierKey modifiers)
        {
            if (!OperatingSystem.IsMacOS())
            {
                throw new PlatformNotSupportedException("Scroll dials work on macOS only.");
            }

            for (var i = 0; i < Math.Abs(steps); i++)
            {
                var scroll = CGEventCreateScrollWheelEvent2(IntPtr.Zero, UnitLine, 1, Math.Sign(steps), 0, 0);
                if (scroll == IntPtr.Zero)
                {
                    throw new InvalidOperationException("macOS could not create a scroll event.");
                }

                CGEventSetFlags(scroll, Flags(modifiers));
                CGEventPost(HidEventTap, scroll);
                CFRelease(scroll);
            }

            // Asked last: macOS drops the events without saying so.
            if (!CGPreflightPostEventAccess())
            {
                throw new UnauthorizedAccessException(
                    "macOS does not let Logi Plugin Service control other apps. Allow it in System Settings > Privacy & Security > Accessibility.");
            }
        }

        /// <summary>The CGEventFlags for the keys.</summary>
        internal static UInt64 Flags(ModifierKey modifiers) =>
            (modifiers.HasFlag(ModifierKey.Shift) ? 0x20000UL : 0) |
            (modifiers.HasFlag(ModifierKey.Control) ? 0x40000UL : 0) |
            (modifiers.HasFlag(ModifierKey.AltOrOption) ? 0x80000UL : 0) |
            (modifiers.HasFlag(ModifierKey.Command) || modifiers.HasFlag(ModifierKey.ControlOrCommand) ? 0x100000UL : 0);

        // Not the older CGEventCreateScrollWheelEvent: it takes a variable number of arguments, which .NET cannot pass on Apple silicon.
        [DllImport(CoreGraphics)]
        private static extern IntPtr CGEventCreateScrollWheelEvent2(IntPtr source, UInt32 units, UInt32 wheelCount, Int32 wheel1, Int32 wheel2, Int32 wheel3);

        [DllImport(CoreGraphics)]
        private static extern void CGEventSetFlags(IntPtr scroll, UInt64 flags);

        [DllImport(CoreGraphics)]
        private static extern void CGEventPost(UInt32 tap, IntPtr scroll);

        [DllImport(CoreGraphics)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern Boolean CGPreflightPostEventAccess();

        [DllImport(CoreFoundation)]
        private static extern void CFRelease(IntPtr reference);
    }
}
