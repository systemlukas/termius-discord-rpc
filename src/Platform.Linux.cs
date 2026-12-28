using System.Runtime.InteropServices;
using System.Text;

namespace TermiusRpc;

static partial class Platform
{
    /// <summary>Uses X11. On Wayland, Termius runs through XWayland, where this works too.</summary>
    static class Linux
    {
        const string X11 = "libX11.so.6";
        [DllImport(X11)] static extern nint XOpenDisplay(string? name);
        [DllImport(X11)] static extern nint XDefaultRootWindow(nint display);
        [DllImport(X11)] static extern nint XInternAtom(nint display, string name, bool onlyIfExists);
        [DllImport(X11)] static extern int XFree(nint data);
        [DllImport(X11)] static extern int XQueryTree(nint display, nint window, out nint root, out nint parent, out nint children, out uint count);
        [DllImport(X11)] static extern int XGetWindowProperty(nint display, nint window, nint property, nint offset, nint length, bool delete, nint type,
            out nint actualType, out int format, out nint count, out nint left, out nint data);

        const nint WmName = 39, WmClass = 67;
        static readonly Problem NativeWayland = new("Termius is running, but its window title can't be read on Wayland. Start Termius with the option --ozone-platform=x11.");
        static nint _display, _root, _stacking, _name;

        public static string? TermiusTitle(out Problem? problem)
        {
            problem = null;
            if (_display == 0)
            {
                _display = XOpenDisplay(null);
                if (_display == 0) return null;
                _root = XDefaultRootWindow(_display);
                _stacking = XInternAtom(_display, "_NET_CLIENT_LIST_STACKING", false);
                _name = XInternAtom(_display, "_NET_WM_NAME", false);
            }
            var windows = Windows(_root, _stacking);
            if (windows.Length == 0) windows = Children(_root, 3); // some window managers keep no list
            // The list goes from the bottom to the top.
            for (var i = windows.Length - 1; i >= 0; i--)
            {
                if (Text(windows[i], WmClass)?.Contains("termius", StringComparison.OrdinalIgnoreCase) != true) continue;
                if ((Text(windows[i], _name) ?? Text(windows[i], WmName)) is { } title && IsTermiusTitle(title)) return title;
            }
            if (Environment.GetEnvironmentVariable("WAYLAND_DISPLAY") is { Length: > 0 } && IsTermiusRunning()) problem = NativeWayland;
            return null;
        }

        static nint[] Windows(nint window, nint property)
        {
            if (XGetWindowProperty(_display, window, property, 0, 4096, false, 0, out _, out var format, out var count, out _, out var data) != 0 || data == 0) return [];
            var result = new nint[format == 32 ? count : 0];
            Marshal.Copy(data, result, 0, result.Length);
            XFree(data);
            return result;
        }

        static nint[] Children(nint window, int depth)
        {
            if (depth == 0 || XQueryTree(_display, window, out _, out _, out var data, out var count) == 0 || data == 0) return [];
            var direct = new nint[count];
            Marshal.Copy(data, direct, 0, direct.Length);
            XFree(data);
            return [.. direct.SelectMany(w => (nint[])[w, .. Children(w, depth - 1)])];
        }

        static string? Text(nint window, nint property)
        {
            if (XGetWindowProperty(_display, window, property, 0, 1024, false, 0, out _, out var format, out var count, out _, out var data) != 0 || data == 0) return null;
            var bytes = new byte[format == 8 ? count : 0];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            XFree(data);
            return bytes.Length == 0 ? null : Encoding.UTF8.GetString(bytes);
        }

        static bool IsTermiusRunning() => Directory.EnumerateDirectories("/proc").Any(folder =>
        {
            if (!char.IsAsciiDigit(Path.GetFileName(folder)[0])) return false;
            try { return File.ReadAllText(folder + "/comm").Trim() is "termius" or "termius-app" or "Termius"; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        });
    }
}
