using System.Runtime.InteropServices;
using System.Text;

namespace TermiusRpc;

static partial class Platform
{
    static class Windows
    {
        delegate bool EnumProc(nint window, nint param);
        [DllImport("user32")] static extern bool EnumWindows(EnumProc callback, nint param);
        [DllImport("user32")] static extern bool IsWindowVisible(nint window);
        [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(nint window, StringBuilder text, int max);
        [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint window, out uint process);
        [DllImport("kernel32")] static extern nint OpenProcess(uint access, bool inherit, uint process);
        [DllImport("kernel32")] static extern bool CloseHandle(nint handle);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder path, ref int size);

        public static string? TermiusTitle()
        {
            string? found = null;
            var text = new StringBuilder(512);
            // Goes from the topmost window down, so the first match is the one in use.
            EnumWindows((window, _) =>
            {
                if (!IsWindowVisible(window) || GetWindowText(window, text, text.Capacity) == 0) return true;
                var title = text.ToString();
                if (!IsTermiusTitle(title)) return true;
                // A browser tab about Termius has a similar title.
                if (!IsTermius(window)) return true;
                found = title;
                return false;
            }, 0);
            return found;
        }

        static bool IsTermius(nint window)
        {
            GetWindowThreadProcessId(window, out var id);
            var process = OpenProcess(0x1000 /* query limited information */, false, id);
            if (process == 0) return false;
            var path = new StringBuilder(1024);
            var size = path.Capacity;
            var ok = QueryFullProcessImageName(process, 0, path, ref size);
            CloseHandle(process);
            return ok && Path.GetFileName(path.ToString()).Equals("Termius.exe", StringComparison.OrdinalIgnoreCase);
        }
    }
}
