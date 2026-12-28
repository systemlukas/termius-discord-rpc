using System.Buffers.Binary;
using System.IO.Pipes;
using System.Net.Sockets;
using System.Text.Json.Nodes;

namespace TermiusRpc;

/// <summary>
/// Keeps Discord showing the wanted presence. It reconnects by itself and sends the presence again after
/// every reconnect. Discord clears the presence when the connection closes.
/// </summary>
sealed class DiscordClient : IAsyncDisposable
{
    const int Handshake = 0, Frame = 1, Close = 2, Ping = 3, Pong = 4;

    readonly string _clientId;
    readonly Func<CancellationToken, Task<Stream?>> _open;
    readonly TimeSpan _retry;
    readonly CancellationTokenSource _stop = new();
    readonly SemaphoreSlim _writing = new(1);
    readonly Queue<DateTime> _sends = [];
    readonly Lock _lock = new();
    TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Presence? _wanted;
    Task? _loop;

    public bool Connected { get; internal set; }
    /// <summary>The last error Discord answered with, if any.</summary>
    public string? Error { get; private set; }
    public event Action? StatusChanged;

    public DiscordClient(string clientId, Func<CancellationToken, Task<Stream?>>? open = null, TimeSpan? retry = null)
    {
        _clientId = clientId;
        _open = open ?? OpenAsync;
        _retry = retry ?? TimeSpan.FromSeconds(5);
    }

    public void Start() => _loop ??= Task.Run(RunAsync);

    public void Show(Presence? presence)
    {
        lock (_lock)
        {
            if (_wanted == presence) return;
            _wanted = presence;
            _changed.TrySetResult();
        }
    }

    async Task RunAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                await using var stream = await _open(_stop.Token);
                if (stream is not null) await SessionAsync(stream, _stop.Token);
            }
            catch (Exception e) when (e is IOException or SocketException or ObjectDisposedException or OperationCanceledException or System.Text.Json.JsonException) { }
            SetConnected(false);
            try { await Task.Delay(_retry, _stop.Token); } catch (OperationCanceledException) { }
        }
    }

    async Task SessionAsync(Stream stream, CancellationToken stop)
    {
        using var ended = CancellationTokenSource.CreateLinkedTokenSource(stop);
        try
        {
            await WriteAsync(stream, Handshake, new JsonObject { ["v"] = 1, ["client_id"] = _clientId }, ended.Token);
            using (var patience = CancellationTokenSource.CreateLinkedTokenSource(ended.Token))
            {
                patience.CancelAfter(TimeSpan.FromSeconds(10));
                var (op, hello) = await ReadAsync(stream, patience.Token);
                if (op != Frame) { Error = (string?)hello?["message"]; return; }
            }
            Error = null;
            SetConnected(true);

            var reading = ReadLoopAsync(stream, ended.Token);
            Presence? shown = null;
            while (true)
            {
                Task changed; Presence? wanted;
                lock (_lock)
                {
                    if (_changed.Task.IsCompleted) _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    changed = _changed.Task;
                    wanted = _wanted;
                }
                if (wanted == shown)
                {
                    if (await Task.WhenAny(reading, changed) == reading) { await reading; return; }
                    continue;
                }
                // Discord allows five updates in 20 seconds. Whatever is wanted after the wait is what gets sent.
                if (_sends.Count == 5 && _sends.Peek().AddSeconds(20) - DateTime.UtcNow is { Ticks: > 0 } wait)
                {
                    if (await Task.WhenAny(reading, Task.Delay(wait, ended.Token)) == reading) { await reading; return; }
                    lock (_lock) wanted = _wanted;
                }
                await WriteAsync(stream, Frame, Command(wanted), ended.Token);
                if (_sends.Count == 5) _sends.Dequeue();
                _sends.Enqueue(DateTime.UtcNow);
                shown = wanted;
            }
        }
        finally { ended.Cancel(); }
    }

    async Task ReadLoopAsync(Stream stream, CancellationToken stop)
    {
        while (true)
        {
            var (op, data) = await ReadAsync(stream, stop);
            if (op == Close) return;
            if (op == Ping) await WriteAsync(stream, Pong, data ?? new JsonObject(), stop);
            if (op != Frame) continue;
            var error = (string?)data?["evt"] == "ERROR" ? (string?)data?["data"]?["message"] : null;
            if (error != Error) { Error = error; StatusChanged?.Invoke(); }
        }
    }

    internal static JsonObject Command(Presence? p)
    {
        var args = new JsonObject { ["pid"] = Environment.ProcessId };
        if (p is not null)
        {
            var assets = new JsonObject { ["large_image"] = "termius", ["large_text"] = "Termius" };
            if (p.Terminal) { assets["small_image"] = "ssh_icon"; assets["small_text"] = "Terminal"; }
            var activity = new JsonObject { ["details"] = p.Details, ["assets"] = assets };
            if (p.State is not null) activity["state"] = p.State;
            if (p.Since is { } since) activity["timestamps"] = new JsonObject { ["start"] = since.ToUnixTimeSeconds() };
            args["activity"] = activity;
        }
        return new JsonObject { ["cmd"] = "SET_ACTIVITY", ["args"] = args, ["nonce"] = Guid.NewGuid().ToString() };
    }

    async Task WriteAsync(Stream stream, int op, JsonNode data, CancellationToken stop)
    {
        var body = System.Text.Encoding.UTF8.GetBytes(data.ToJsonString());
        var frame = new byte[8 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, op);
        BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(4), body.Length);
        body.CopyTo(frame, 8);
        await _writing.WaitAsync(stop);
        try { await stream.WriteAsync(frame, stop); await stream.FlushAsync(stop); }
        finally { _writing.Release(); }
    }

    static async Task<(int Op, JsonNode? Data)> ReadAsync(Stream stream, CancellationToken stop)
    {
        var head = new byte[8];
        await stream.ReadExactlyAsync(head, stop);
        var length = BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(4));
        if (length is < 0 or > 1 << 20) throw new IOException("Unexpected answer from Discord");
        var body = new byte[length];
        await stream.ReadExactlyAsync(body, stop);
        return (BinaryPrimitives.ReadInt32LittleEndian(head), length == 0 ? null : JsonNode.Parse(body));
    }

    static async Task<Stream?> OpenAsync(CancellationToken stop)
    {
        for (var i = 0; i < 10; i++)
        {
            if (OperatingSystem.IsWindows())
            {
                var pipe = new NamedPipeClientStream(".", $"discord-ipc-{i}", PipeDirection.InOut, PipeOptions.Asynchronous);
                try { await pipe.ConnectAsync(50, stop); return pipe; }
                catch (Exception e) when (e is TimeoutException or IOException or UnauthorizedAccessException) { pipe.Dispose(); }
                catch { pipe.Dispose(); throw; }
                continue;
            }
            var folder = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Environment.GetEnvironmentVariable("TMPDIR") ?? "/tmp";
            foreach (var sub in new[] { "", "app/com.discordapp.Discord", "snap.discord", ".flatpak/dev.vencord.Vesktop/xdg-run" })
            {
                var path = Path.Combine(folder, sub, $"discord-ipc-{i}");
                if (!File.Exists(path)) continue;
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try { await socket.ConnectAsync(new UnixDomainSocketEndPoint(path), stop); return new NetworkStream(socket, true); }
                catch (SocketException) { socket.Dispose(); }
            }
        }
        return null;
    }

    void SetConnected(bool value)
    {
        if (Connected == value) return;
        Connected = value;
        StatusChanged?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        if (_loop is not null) await _loop;
    }
}
