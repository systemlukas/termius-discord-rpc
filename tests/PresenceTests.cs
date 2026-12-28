namespace TermiusRpc;

public class PresenceTests
{
    static readonly DateTimeOffset Noon = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    static Presence? Show(string? title, Settings? s = null) => new Tracker(s ?? new()).Update(Tab.FromTitle(title), Noon);

    [Theory]
    [InlineData("Termius", "Browsing hosts")]
    [InlineData("Termius - Hosts", "Browsing hosts")]
    [InlineData("Termius - Keychain", "Managing keys")]
    [InlineData("Termius - Port Forwarding", "Setting up port forwarding")]
    [InlineData("Termius - Snippets", "Browsing snippets")]
    [InlineData("Termius - Known Hosts", "Checking known hosts")]
    [InlineData("Termius - Logs", "Reading logs")]
    [InlineData("Termius - SFTP", "Transferring files")]
    [InlineData("Termius - Local Terminal", "Local terminal")]
    [InlineData("Termius - Local Terminal (1)", "Local terminal")]
    [InlineData("Termius - Workspace", "Working in a workspace")]
    [InlineData("Termius - Homelab", "Connected to Homelab")]
    [InlineData("Termius - Homelab (2)", "Connected to Homelab")]
    [InlineData("Termius - root@homelab", "Connected to homelab")]
    [InlineData("Termius - Web - Production", "Connected to Web - Production")]
    public void Describes_the_tab(string title, string details) => Assert.Equal(details, Show(title)!.Details);

    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("root@10.0.0.5")]
    [InlineData("root@10.0.0.5:22")]
    [InlineData("web 10.0.0.5")]
    [InlineData("web (10.0.0.5)")]
    [InlineData("ip-10-0-0-5")]
    [InlineData("::1")]
    [InlineData("root@fe80::1%eth0")]
    [InlineData("[2001:db8::1]:22")]
    [InlineData("db.example.com")]
    [InlineData("root@example.com:2222")]
    public void Never_shows_addresses(string name) => Assert.Equal("Connected to a server", Show("Termius - " + name)!.Details);

    [Theory]
    [InlineData("Proxmox Host")]
    [InlineData("web-01")]
    [InlineData("Backup 2026-03-31")]
    [InlineData("v1.2.3")]
    [InlineData("a:b")]
    public void Keeps_ordinary_names(string name) => Assert.Equal("Connected to " + name, Show("Termius - " + name)!.Details);

    [Fact]
    public void Nothing_without_a_window() => Assert.Null(Show(null));

    [Fact]
    public void Nicknames_and_hiding()
    {
        var s = new Settings { Servers = { ["10.0.0.5"] = new() { Nickname = "Homelab" }, ["Client X"] = new() { Hidden = true, Nickname = "Oops" } } };
        Assert.Equal("Connected to Homelab", Show("Termius - 10.0.0.5", s)!.Details);
        Assert.Equal("Connected to a server", Show("Termius - Client X", s)!.Details);
        s.ShowServerNames = false;
        Assert.Equal("Connected to a server", Show("Termius - 10.0.0.5", s)!.Details);
    }

    [Fact]
    public void Switches_for_sftp_and_idle()
    {
        var s = new Settings { ShowSftp = false };
        Assert.Equal(new Presence("Idle"), Show("Termius - SFTP", s));
        s.ShowWhenIdle = false;
        Assert.Null(Show("Termius - SFTP", s));
        Assert.Null(Show("Termius - Hosts", s));
        Assert.NotNull(Show("Termius - Homelab", s));
    }

    [Fact]
    public void Timer_survives_switching_tabs_but_not_closing()
    {
        var t = new Tracker(new());
        Tab a = Tab.FromTitle("Termius - A")!, b = Tab.FromTitle("Termius - B")!;
        t.Update(a, Noon);
        Assert.Equal(Noon.AddMinutes(1), t.Update(b, Noon.AddMinutes(1))!.Since);
        Assert.Equal(Noon, t.Update(a, Noon.AddMinutes(2))!.Since);
        t.Update(null, Noon.AddMinutes(3));
        Assert.Equal(Noon.AddMinutes(4), t.Update(a, Noon.AddMinutes(4))!.Since);
    }

    [Fact]
    public void Remembers_servers_once_and_only_servers()
    {
        var s = new Settings(); var t = new Tracker(s); var added = 0; t.ServerAdded += () => added++;
        foreach (var x in new[] { "Homelab", "Homelab (1)", "SFTP", "Hosts" }) t.Update(Tab.FromTitle("Termius - " + x), Noon);
        Assert.Equal(["Homelab"], s.Servers.Keys);
        Assert.Equal(1, added);
    }

    [Fact]
    public void Long_names_fit_Discords_limit() => Assert.Equal(128, Show("Termius - " + new string('x', 300))!.Details.Length);

    [Fact]
    public void Settings_survive_saving_and_broken_files()
    {
        var path = Path.Combine(Directory.CreateTempSubdirectory().FullName, "sub", "settings.json");
        var s = Settings.Load(path);
        s.ShowSftp = false; s.Servers["A"] = new() { Nickname = "B" }; s.Save();
        var again = Settings.Load(path);
        Assert.False(again.ShowSftp);
        Assert.Equal("B", again.Servers["A"].Nickname);
        File.WriteAllText(path, "{ nope");
        Assert.True(Settings.Load(path).ShowSftp);
        Assert.Equal("{ nope", File.ReadAllText(path + ".broken"));
    }
}
