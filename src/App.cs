using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace TermiusRpc;

static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            try { Directory.CreateDirectory(Settings.Folder); File.AppendAllText(Path.Combine(Settings.Folder, "error.log"), $"{DateTime.Now:u} {e.ExceptionObject}\n"); } catch (IOException) { }
        };
        // For bug reports: what the app sees right now.
        if (args is ["--check"])
        {
            var title = Platform.TermiusTitle(out var problem);
            Console.WriteLine(title is null ? problem?.Text ?? "No Termius window found" : $"Window title: {title}");
            return title is null ? 1 : 0;
        }
        // A second start only brings up the window of the first one.
        if (App.SnapshotPath(args) is null && !Platform.ClaimSingleInstance(() => Dispatcher.UIThread.Post(() => (Application.Current as App)?.OpenWindow()))) return 0;
        var app = AppBuilder.Configure<App>().UsePlatformDetect();
        // The picture is also made on build machines without a graphics card.
        if (App.SnapshotPath(args) is not null) app = app.With(new AvaloniaNativePlatformOptions { RenderingMode = [AvaloniaNativeRenderingMode.Software] });
        return app
            .With(new MacOSPlatformOptions { ShowInDock = false, DisableDefaultApplicationMenuItems = true })
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }
}

/// <summary>Everything the window and the tray menu show.</summary>
sealed class Model(Settings settings, DiscordClient discord)
{
    public Settings Settings => settings;
    public DiscordClient Discord => discord;
    public Tab? Tab { get; set; }
    public Presence? Presence { get; set; }
    public Problem? Problem { get; set; }
    public Action Quit { get; set; } = () => { };
    public Action Changed { get; set; } = () => { };
}

sealed class App : Application
{
    const string ClientId = "1417890882702540911";

    Model _model = null!;
    Tracker _tracker = null!;
    MainWindow? _window;
    TrayIcon? _tray;
    NativeMenuItem? _status;

    public static string? SnapshotPath(string[] args) => args is ["--snapshot", var path] ? path : null;

    public override void Initialize()
    {
        Name = "Termius RPC";
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new FluentTheme { Palettes = { [ThemeVariant.Dark] = new ColorPaletteResources { Accent = Avalonia.Media.Color.Parse("#5865F2") } } });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
        var args = desktop.Args ?? [];
        if (SnapshotPath(args) is { } path) { Snapshot(path, desktop); return; }

        var settings = Settings.Load(Path.Combine(Settings.Folder, "settings.json"));
        var discord = new DiscordClient(ClientId);
        _model = new(settings, discord);
        _tracker = new(settings);
        _tracker.ServerAdded += () => { settings.Save(); _window?.ShowServers(); };
        _model.Changed = () => { settings.Save(); Update(); };
        discord.StatusChanged += () => Dispatcher.UIThread.Post(Refresh);

        CreateTray(desktop);
        discord.Start();
        Update();
        DispatcherTimer.Run(() => { Update(); return true; }, TimeSpan.FromSeconds(2));
        // Opening the app again on a Mac.
        if (OperatingSystem.IsMacOS() && this.TryGetFeature<IActivatableLifetime>() is { } mac)
            mac.Activated += (_, e) => { if (e.Kind == ActivationKind.Reopen) OpenWindow(); };
        if (!args.Contains("--background")) OpenWindow();
        base.OnFrameworkInitializationCompleted();
    }

    void Update()
    {
        _model.Tab = Tab.FromTitle(Platform.TermiusTitle(out var problem));
        _model.Problem = problem;
        _model.Presence = _tracker.Update(_model.Tab, DateTimeOffset.UtcNow);
        _model.Discord.Show(_model.Presence);
        Refresh();
    }

    void Refresh()
    {
        var text = MainWindow.Describe(_model);
        if (_status!.Header != text) { _status.Header = text; _tray!.ToolTipText = "Termius RPC\n" + text; }
        _window?.Refresh();
    }

    void CreateTray(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _status = new NativeMenuItem("Starting…") { IsEnabled = false };
        var open = new NativeMenuItem("Open"); open.Click += (_, _) => OpenWindow();
        var quit = new NativeMenuItem("Quit");
        _model.Quit = async () => { _tray!.IsVisible = false; await _model.Discord.DisposeAsync(); Exit(desktop); };
        quit.Click += (_, _) => _model.Quit();
        _tray = new TrayIcon { Icon = Icon(), ToolTipText = "Termius RPC", Menu = new NativeMenu { Items = { _status, new NativeMenuItemSeparator(), open, quit } } };
        _tray.Clicked += (_, _) => OpenWindow();
        TrayIcon.SetIcons(this, [_tray]);
    }

    static void Exit(IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.Shutdown();
        // On a Mac, the app may otherwise only stop at the next click or key press.
        if (OperatingSystem.IsMacOS()) Environment.Exit(0);
    }

    public void OpenWindow()
    {
        if (_model is null) return; // still starting
        if (_window is null)
        {
            _window = new MainWindow(_model) { Icon = Icon() };
            _window.Closed += (_, _) => _window = null;
            _window.Show();
        }
        _window.WindowState = WindowState.Normal;
        _window.Activate();
    }

    public static Stream IconFile() => typeof(App).Assembly.GetManifestResourceStream("icon.png")!;
    static WindowIcon Icon() { using var s = IconFile(); return new(s); }

    /// <summary>Renders the window with sample data to a picture, for the README and for checking the look.</summary>
    static void Snapshot(string path, IClassicDesktopStyleApplicationLifetime desktop)
    {
        var settings = new Settings { Servers = { ["10.0.0.5"] = new() { Nickname = "Homelab" }, ["Client X"] = new() { Hidden = true }, ["Mailserver"] = new(), ["db.example.com"] = new() } };
        var model = new Model(settings, new DiscordClient(ClientId) { Connected = true }) { Tab = Tab.FromTitle("Termius - 10.0.0.5") };
        model.Presence = new Tracker(settings).Update(model.Tab, DateTimeOffset.UtcNow.AddMinutes(-12).AddSeconds(-34));
        var window = new MainWindow(model);
        // Out of sight, except on a Mac, where the window would get no size there.
        if (!OperatingSystem.IsMacOS()) { window.Position = new(-5000, 0); window.WindowStartupLocation = WindowStartupLocation.Manual; window.ShowActivated = window.ShowInTaskbar = false; }
        window.Show();
        DispatcherTimer.RunOnce(() =>
        {
            try
            {
                var size = window.ClientSize;
                using var picture = new RenderTargetBitmap(new PixelSize((int)(size.Width * 2), (int)(size.Height * 2)), new Vector(192, 192));
                picture.Render(window);
                using (var file = File.Create(path)) picture.Save(file, new PngBitmapEncoderOptions());
            }
            catch (Exception e) { Console.Error.WriteLine(e); Environment.Exit(1); }
            Exit(desktop);
        }, TimeSpan.FromSeconds(1));
    }
}
