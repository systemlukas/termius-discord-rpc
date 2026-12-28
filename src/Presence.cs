namespace TermiusRpc;

/// <summary>What Discord shows below "Termius".</summary>
sealed record Presence(string Details, string? State = null, DateTimeOffset? Since = null, bool Terminal = false);

/// <summary>Turns the active tab into a presence and keeps one timer per tab, so switching back and forth doesn't reset it.</summary>
sealed class Tracker(Settings settings)
{
    readonly Dictionary<Tab, DateTimeOffset> _since = [];

    /// <summary>Raised when a server is seen for the first time.</summary>
    public event Action? ServerAdded;

    public Presence? Update(Tab? tab, DateTimeOffset now)
    {
        if (tab is null) { _since.Clear(); return null; }
        if (tab.Kind == TabKind.Server && settings.Servers.TryAdd(tab.Name, new())) ServerAdded?.Invoke();
        if (tab.Kind == TabKind.Page || (tab.Kind == TabKind.Sftp && !settings.ShowSftp))
            return settings.ShowWhenIdle ? new(tab.Kind == TabKind.Page ? PageText(tab.Name) : "Idle") : null;

        if (!_since.TryGetValue(tab, out var since)) _since[tab] = since = now;
        return tab.Kind switch
        {
            TabKind.Sftp => new("Transferring files", "SFTP", since),
            TabKind.LocalTerminal => new("Local terminal", null, since, true),
            TabKind.Workspace => new("Working in a workspace", "Several terminals", since, true),
            _ => new(Cut($"Connected to {settings.DisplayName(tab.Name) ?? "a server"}"), "SSH session", since, true),
        };
    }

    static string PageText(string page) => page switch
    {
        "Keychain" => "Managing keys",
        "Port Forwarding" => "Setting up port forwarding",
        "Snippets" => "Browsing snippets",
        "Known Hosts" => "Checking known hosts",
        "Logs" => "Reading logs",
        _ => "Browsing hosts",
    };

    /// <summary>Discord rejects texts over 128 characters.</summary>
    static string Cut(string text) => text.Length <= 128 ? text : text[..127] + "…";
}
