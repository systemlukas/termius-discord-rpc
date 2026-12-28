using System.Text.Json;

namespace TermiusRpc;

/// <summary>How one server appears on Discord.</summary>
sealed class ServerRule
{
    public string Nickname { get; set; } = "";
    public bool Hidden { get; set; }
}

sealed class Settings
{
    public bool ShowServerNames { get; set; } = true;
    public bool ShowSftp { get; set; } = true;
    public bool ShowWhenIdle { get; set; } = true;
    public SortedDictionary<string, ServerRule> Servers { get; set; } = [];

    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    string? _path;

    public static string Folder => Path.Combine(ConfigFolder, "TermiusRPC");
    /// <summary>.NET returns an empty path if the folder doesn't exist yet, as for a new Linux user, unless told to create it.</summary>
    public static string ConfigFolder => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create);

    public static Settings Load(string path)
    {
        Settings? s = null;
        try { s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path)); }
        catch (JsonException) { File.Copy(path, path + ".broken", true); } // keep it, so nicknames can be rescued
        catch (IOException) { }
        s ??= new();
        s.Servers ??= [];
        s._path = path;
        return s;
    }

    public void Save()
    {
        if (_path is null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path + ".tmp", JsonSerializer.Serialize(this, Json));
        File.Move(_path + ".tmp", _path, true);
    }

    /// <summary>The name friends see for a server, or null if it has to stay private.</summary>
    public string? DisplayName(string server)
    {
        var rule = Servers.GetValueOrDefault(server);
        if (!ShowServerNames || rule is { Hidden: true }) return null;
        if (rule?.Nickname.Trim() is { Length: > 0 } nickname) return nickname;
        if (Address.IsIn(server)) return null;
        return server[(server.LastIndexOf('@') + 1)..].Trim() is { Length: > 0 } name ? name : null;
    }
}
