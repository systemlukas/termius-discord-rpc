using System.Buffers.Binary;
using System.IO.Pipes;
using System.Text;
using System.Text.Json.Nodes;

namespace TermiusRpc;

/// <summary>Runs the client against a stand-in for Discord on a private pipe.</summary>
public class DiscordClientTests
{
    readonly string _name = $"rpc{Random.Shared.NextInt64():x}";
    static CancellationToken Limit => new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;

    DiscordClient Client() => new("42", async stop =>
    {
        var pipe = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.Asynchronous);
        try { await pipe.ConnectAsync(200, stop); return pipe; } catch (TimeoutException) { pipe.Dispose(); return null; }
    }, TimeSpan.FromMilliseconds(50));

    async Task<NamedPipeServerStream> AcceptAsync()
    {
        var server = new NamedPipeServerStream(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        await server.WaitForConnectionAsync(Limit);
        var (op, hello) = await ReadAsync(server);
        Assert.Equal(0, op);
        Assert.Equal("42", (string?)hello["client_id"]);
        await WriteAsync(server, 1, """{"cmd":"DISPATCH","evt":"READY"}""");
        return server;
    }

    static async Task<(int, JsonNode)> ReadAsync(Stream s)
    {
        var head = new byte[8]; await s.ReadExactlyAsync(head, Limit);
        var body = new byte[BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4))]; await s.ReadExactlyAsync(body, Limit);
        return (BinaryPrimitives.ReadInt32LittleEndian(head), JsonNode.Parse(body)!);
    }

    static async Task WriteAsync(Stream s, int op, string json)
    {
        var body = Encoding.UTF8.GetBytes(json); var frame = new byte[8 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, op); BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), body.Length); body.CopyTo(frame, 8);
        await s.WriteAsync(frame, Limit);
    }

    static async Task<string?> DetailsAsync(Stream s) => (string?)(await ReadAsync(s)).Item2["args"]!["activity"]?["details"];

    [Fact]
    public async Task Sends_changes_and_clears()
    {
        await using var client = Client(); client.Start();
        await using var discord = await AcceptAsync();
        client.Show(new("One")); Assert.Equal("One", await DetailsAsync(discord));
        client.Show(new("Two")); Assert.Equal("Two", await DetailsAsync(discord));
        client.Show(null); Assert.Null(await DetailsAsync(discord));
    }

    [Fact]
    public async Task Shows_it_even_if_Discord_starts_later()
    {
        await using var client = Client(); client.Start();
        client.Show(new("Early"));
        await Task.Delay(400, TestContext.Current.CancellationToken);
        await using var discord = await AcceptAsync();
        Assert.Equal("Early", await DetailsAsync(discord));
    }

    [Fact]
    public async Task Shows_it_again_after_Discord_restarts()
    {
        await using var client = Client(); client.Start();
        client.Show(new("Still here"));
        await using (var discord = await AcceptAsync()) Assert.Equal("Still here", await DetailsAsync(discord));
        await using var restarted = await AcceptAsync();
        Assert.Equal("Still here", await DetailsAsync(restarted));
    }

    [Fact]
    public async Task Answers_pings_and_reports_errors()
    {
        await using var client = Client(); client.Start();
        await using var discord = await AcceptAsync();
        await WriteAsync(discord, 3, """{"n":7}""");
        var (op, body) = await ReadAsync(discord);
        Assert.Equal(4, op); Assert.Equal(7, (int)body["n"]!);
        await WriteAsync(discord, 1, """{"evt":"ERROR","data":{"message":"nope"}}""");
        for (var i = 0; i < 50 && client.Error is null; i++) await Task.Delay(20, TestContext.Current.CancellationToken);
        Assert.Equal("nope", client.Error);
    }

    [Fact]
    public async Task Quick_changes_stay_within_Discords_limit()
    {
        await using var client = Client(); client.Start();
        await using var discord = await AcceptAsync();
        for (var i = 0; i < 5; i++) { client.Show(new("#" + i)); Assert.Equal("#" + i, await DetailsAsync(discord)); }
        client.Show(new("#5")); client.Show(new("#6"));
        var next = ReadAsync(discord);
        Assert.NotSame(next, await Task.WhenAny(next, Task.Delay(1500, TestContext.Current.CancellationToken)));
    }
}
