using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace TermiusRpc;

static partial class Platform
{
    static class Mac
    {
        const string Graphics = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics", Foundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
        const uint Utf8 = 0x08000100;
        [DllImport(Graphics)] static extern nint CGWindowListCopyWindowInfo(uint option, uint relativeTo);
        [DllImport(Graphics)] static extern byte CGPreflightScreenCaptureAccess();
        [DllImport(Graphics)] static extern byte CGRequestScreenCaptureAccess();
        [DllImport(Foundation)] static extern void CFRelease(nint value);
        [DllImport(Foundation)] static extern nint CFArrayGetCount(nint array);
        [DllImport(Foundation)] static extern nint CFArrayGetValueAtIndex(nint array, nint index);
        [DllImport(Foundation)] static extern nint CFDictionaryGetValue(nint dictionary, nint key);
        [DllImport(Foundation)] static extern nint CFStringCreateWithCString(nint allocator, [MarshalAs(UnmanagedType.LPUTF8Str)] string text, uint encoding);
        [DllImport(Foundation)] static extern byte CFStringGetCString(nint text, byte[] buffer, nint size, uint encoding);
        [DllImport(Foundation)] static extern byte CFNumberGetValue(nint number, nint type, out int value);
        [DllImport(Foundation)] static extern byte CFBooleanGetValue(nint value);

        static readonly nint Owner = Key("kCGWindowOwnerName"), Pid = Key("kCGWindowOwnerPID"), Layer = Key("kCGWindowLayer"), Name = Key("kCGWindowName"), OnScreen = Key("kCGWindowIsOnscreen");
        static nint Key(string text) => CFStringCreateWithCString(0, text, Utf8);

        // macOS keeps window titles behind this permission. The app never takes a picture of the screen.
        static readonly Problem NotAllowed = new(
            "macOS only shows window titles to apps with the Screen Recording permission. Allow TermiusRPC there, then quit and reopen it. No picture of your screen is ever taken.",
            "Open System Settings",
            () =>
            {
                CGRequestScreenCaptureAccess(); // puts the app on the list
                Process.Start("open", "x-apple.systempreferences:com.apple.preference.security?Privacy_ScreenCapture");
            });

        public static string? TermiusTitle(out Problem? problem)
        {
            problem = null;
            // All windows, front to back, including minimized ones and other desktops.
            var windows = CGWindowListCopyWindowInfo(0, 0);
            if (windows == 0) return null;
            try
            {
                string? hidden = null;
                var open = false;
                for (nint i = 0, count = CFArrayGetCount(windows); i < count; i++)
                {
                    var window = CFArrayGetValueAtIndex(windows, i);
                    if (Number(window, Layer) != 0 || Number(window, Pid) == Environment.ProcessId) continue;
                    if (Text(window, Owner) is not { } owner || (owner != "Termius" && !owner.StartsWith("Termius ", StringComparison.Ordinal))) continue;
                    var visible = CFDictionaryGetValue(window, OnScreen) is not 0 and var flag && CFBooleanGetValue(flag) != 0;
                    open |= visible;
                    if (Text(window, Name) is not { } title || !IsTermiusTitle(title)) continue;
                    if (visible) return title;
                    hidden ??= title;
                }
                if (hidden is null && open && CGPreflightScreenCaptureAccess() == 0) problem = NotAllowed;
                return hidden;
            }
            finally { CFRelease(windows); }
        }

        static int Number(nint window, nint key) => CFDictionaryGetValue(window, key) is not 0 and var number && CFNumberGetValue(number, 3 /* 32 bit */, out var value) != 0 ? value : -1;

        static string? Text(nint window, nint key)
        {
            var text = CFDictionaryGetValue(window, key);
            var buffer = new byte[2048];
            return text != 0 && CFStringGetCString(text, buffer, buffer.Length, Utf8) != 0 ? Encoding.UTF8.GetString(buffer, 0, Array.IndexOf(buffer, (byte)0)) : null;
        }
    }
}
