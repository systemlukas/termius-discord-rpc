using System.Net.Sockets;
using System.Xml.Linq;

namespace TermiusRpc;

public class PlatformTests
{
    [Fact]
    public void LaunchAgentIsValidWithOddPaths()
    {
        const string path = "/Applications/R&D <Tools>/TermiusRPC";
        var array = XDocument.Parse(Platform.LaunchAgent(path)).Descendants("array").Single();
        Assert.Equal([path, "--background"], array.Elements("string").Select(e => e.Value));
    }

    [Theory]
    [InlineData("/opt/termius-rpc/TermiusRPC", "Exec=\"/opt/termius-rpc/TermiusRPC\" --background")]
    [InlineData("/home/me/my apps/100%/$x", @"Exec=""/home/me/my apps/100%%/\\$x"" --background")]
    public void DesktopEntryQuotesThePath(string path, string line) => Assert.Contains(line, Platform.DesktopEntry(path).Split('\n'));

    [Fact]
    public async Task SecondStartWakesTheFirst()
    {
        var path = Path.Combine(Path.GetTempPath(), $"rpc{Random.Shared.Next()}", "show.sock");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, ""); // left over from a crash
        var shown = new TaskCompletionSource();
        Assert.True(Platform.ClaimSocket(path, () => shown.TrySetResult()));
        Assert.False(Platform.ClaimSocket(path, () => { }));
        await shown.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task FindsDiscordThroughItsSocket()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Discord uses a pipe on Windows");
        var folder = Directory.CreateTempSubdirectory("rpc").FullName;
        Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", folder);
        using var server = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        server.Bind(new UnixDomainSocketEndPoint(Path.Combine(folder, "discord-ipc-1")));
        server.Listen();
        await using var client = new DiscordClient("123");
        client.Start();
        using var discord = await server.AcceptAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        var buffer = new byte[256];
        var read = await discord.ReceiveAsync(buffer, TestContext.Current.CancellationToken);
        Assert.Contains("\"client_id\":\"123\"", System.Text.Encoding.UTF8.GetString(buffer, 8, read - 8));
    }
}
