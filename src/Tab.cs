using System.Net;
using System.Text.RegularExpressions;

namespace TermiusRpc;

enum TabKind { Page, Sftp, LocalTerminal, Workspace, Server }

/// <summary>The active Termius tab. <paramref name="Name"/> is what Termius calls it.</summary>
sealed record Tab(TabKind Kind, string Name)
{
    /// <summary>Termius titles its window "Termius - {tab}", or just "Termius". Null means there is no window.</summary>
    public static Tab? FromTitle(string? title)
    {
        if (title is null) return null;
        var name = title.Trim();
        if (name.StartsWith("Termius - ", StringComparison.OrdinalIgnoreCase)) name = name["Termius - ".Length..].Trim();
        // A second tab for the same server is called "Homelab (1)".
        name = Regex.Replace(name, @"\s+\(\d+\)$", "");
        return name switch
        {
            "" or "Termius" => new(TabKind.Page, "Hosts"),
            "Hosts" or "Keychain" or "Port Forwarding" or "Snippets" or "Known Hosts" or "Logs" => new(TabKind.Page, name),
            "SFTP" => new(TabKind.Sftp, name),
            "Local Terminal" => new(TabKind.LocalTerminal, name),
            "Workspace" => new(TabKind.Workspace, name),
            _ => new(TabKind.Server, name),
        };
    }
}

static partial class Address
{
    // Also matches the ip-10-0-0-5 style that cloud providers use.
    [GeneratedRegex(@"(?<!\d)\d{1,3}([.-]\d{1,3}){3}(?!\d)")] private static partial Regex V4();
    [GeneratedRegex(@"(?<![\w-])([a-z0-9]([a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,}(?![\w-])", RegexOptions.IgnoreCase)] private static partial Regex Domain();

    /// <summary>True if the text has an IP address or domain name anywhere in it.</summary>
    public static bool IsIn(string text) =>
        V4().IsMatch(text) || Domain().IsMatch(text) ||
        text.Split([' ', '[', ']', '(', ')', ',', '/', '@'], StringSplitOptions.RemoveEmptyEntries)
            .Any(part => part.Count(c => c == ':') >= 2 && IPAddress.TryParse(part, out _));
}
