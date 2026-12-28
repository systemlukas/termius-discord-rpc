using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace TermiusRpc;

/// <summary>The few things that differ between operating systems.</summary>
static class Platform
{
    /// <summary>Title of the topmost Termius window, or null if there is none.</summary>
    public static string? TermiusTitle()
    {
        if (OperatingSystem.IsWindows()) return Windows.TermiusTitle();
        throw new PlatformNotSupportedException("Only Windows is supported so far.");
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "TermiusRPC";

    /// <summary>Read from the system every time, so the switch always shows what will really happen.</summary>
    public static bool StartsWithSystem
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunName) is string command && command.Contains(Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            if (!OperatingSystem.IsWindows()) return;
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\" --background");
            else key.DeleteValue(RunName, false);
        }
    }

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
                if (title != "Termius" && !title.StartsWith("Termius - ", StringComparison.Ordinal)) return true;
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
