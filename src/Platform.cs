using System.Net.Sockets;
using System.Security;
using Microsoft.Win32;

namespace TermiusRpc;

/// <summary>Something the user has to fix before the app can see the Termius window.</summary>
sealed record Problem(string Text, string? Button = null, Action? Fix = null);

/// <summary>The few things that differ between operating systems.</summary>
static partial class Platform
{
    /// <summary>Title of the topmost Termius window, or null if there is none or it can't be read.</summary>
    public static string? TermiusTitle(out Problem? problem)
    {
        problem = null;
        if (OperatingSystem.IsWindows()) return Windows.TermiusTitle();
        if (OperatingSystem.IsMacOS()) return Mac.TermiusTitle(out problem);
        return Linux.TermiusTitle(out problem);
    }

    static bool IsTermiusTitle(string title) => title == "Termius" || title.StartsWith("Termius - ", StringComparison.Ordinal);

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "TermiusRPC";

    /// <summary>Read from the system every time, so the switch always shows what will really happen.</summary>
    public static bool StartsWithSystem
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(RunName) is string command && command.Contains(Environment.ProcessPath!, StringComparison.OrdinalIgnoreCase);
            }
            return File.Exists(StartFile) && File.ReadAllText(StartFile) == StartFileText(Environment.ProcessPath!);
        }
        set
        {
            if (OperatingSystem.IsWindows())
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKey);
                if (value) key.SetValue(RunName, $"\"{Environment.ProcessPath}\" --background");
                else key.DeleteValue(RunName, false);
                return;
            }
            if (!value) { File.Delete(StartFile); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(StartFile)!);
            File.WriteAllText(StartFile, StartFileText(Environment.ProcessPath!));
        }
    }

    static string StartFile => OperatingSystem.IsMacOS()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library/LaunchAgents/com.systemlukas.termiusrpc.plist")
        : Path.Combine(Settings.ConfigFolder, "autostart/termius-rpc.desktop");

    static string StartFileText(string program) => OperatingSystem.IsMacOS() ? LaunchAgent(program) : DesktopEntry(program);

    internal static string LaunchAgent(string program) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
            <key>Label</key><string>com.systemlukas.termiusrpc</string>
            <key>ProgramArguments</key><array><string>{SecurityElement.Escape(program)}</string><string>--background</string></array>
            <key>RunAtLoad</key><true/>
        </dict>
        </plist>

        """.ReplaceLineEndings("\n");

    internal static string DesktopEntry(string program)
    {
        // Two layers of quoting: one for the argument, one for the file. A percent sign is a placeholder there.
        var quoted = program.Replace("\\", @"\\\\").Replace("\"", @"\\""").Replace("`", @"\\`").Replace("$", @"\\$").Replace("%", "%%");
        return $"[Desktop Entry]\nType=Application\nName=Termius RPC\nExec=\"{quoted}\" --background\nIcon=termius-rpc\nTerminal=false\n";
    }

    static EventWaitHandle? _showEvent;
    static Socket? _showSocket;

    /// <summary>
    /// True for the first copy of the app. Any later one makes the first call <paramref name="show"/> and gets false.
    /// </summary>
    public static bool ClaimSingleInstance(Action show)
    {
        if (OperatingSystem.IsWindows())
        {
            _showEvent = new(false, EventResetMode.AutoReset, "TermiusRPC.Show", out var first);
            if (!first) { _showEvent.Set(); return false; }
            ThreadPool.RegisterWaitForSingleObject(_showEvent, (_, _) => show(), null, -1, false);
            return true;
        }
        return ClaimSocket(Path.Combine(Settings.Folder, "show.sock"), show);
    }

    internal static bool ClaimSocket(string path, Action show)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var address = new UnixDomainSocketEndPoint(path);
        using (var other = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
        {
            var connected = false;
            try
            {
                other.Connect(address);
                connected = true;
                // Hanging up before the first copy has answered can make it miss the call. It answers by closing.
                other.ReceiveTimeout = 2000;
                other.Receive(new byte[1]);
            }
            catch (SocketException) { }
            if (connected) return false;
        }
        File.Delete(path); // left over from a crash
        var socket = _showSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        // Some network drives can't hold sockets. Then a second copy just isn't noticed.
        try { socket.Bind(address); } catch (SocketException) { return true; }
        socket.Listen();
        _ = Task.Run(async () => { while (true) { (await socket.AcceptAsync()).Dispose(); show(); } });
        return true;
    }
}
