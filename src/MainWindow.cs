using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace TermiusRpc;

/// <summary>Live preview, the switches, and how each server appears.</summary>
sealed class MainWindow : Window
{
    static readonly IBrush Back = Brush.Parse("#1B1C22"), Card = Brush.Parse("#26272F"), Dim = Brush.Parse("#A0A3B1"),
        Green = Brush.Parse("#3BA55D"), Amber = Brush.Parse("#E0A030");

    readonly Model _model;
    readonly TextBlock _details = new() { FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis }, _state = new() { FontSize = 14 }, _time = new() { FontSize = 14, Foreground = Green };
    readonly TextBlock _title = new() { FontWeight = FontWeight.SemiBold, FontSize = 15 }, _status = new() { Foreground = Dim, TextWrapping = TextWrapping.Wrap };
    readonly Border _dot = new() { Width = 9, Height = 9, CornerRadius = new(5), VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel _servers = new() { Spacing = 8 };
    readonly DispatcherTimer _clock;
    readonly TextBlock _problemText = new() { TextWrapping = TextWrapping.Wrap };
    readonly Button _problemButton = new();
    readonly Border _problem;

    public MainWindow(Model model)
    {
        _model = model;
        Title = "Termius RPC";
        Width = 460; Height = 700; MinWidth = 400; MinHeight = 420;
        Background = Back;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        using var file = App.IconFile();
        var icon = new Border { Width = 64, Height = 64, CornerRadius = new(14), ClipToBounds = true, Child = new Image { Source = new Bitmap(file) } };
        var lines = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { _title, _details, _state, _time } };
        var preview = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 14, Children = { icon, lines } };
        Grid.SetColumn(lines, 1);

        _problemButton.Click += (_, _) => _model.Problem?.Fix?.Invoke();
        _problem = Box(new StackPanel { Spacing = 10, Children = { _problemText, _problemButton } });
        _problem.BorderBrush = Amber; _problem.BorderThickness = new(1);

        Content = new ScrollViewer
        {
            Content = new StackPanel
            {
                Margin = new(20), Spacing = 10,
                Children =
                {
                    _problem,
                    Heading("On your Discord profile"),
                    Box(preview),
                    new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new(4, 0, 0, 6), Children = { _dot, _status } },
                    Heading("Settings"),
                    Box(new StackPanel
                    {
                        Spacing = 4,
                        Children =
                        {
                            Switch("Show server names", _model.Settings.ShowServerNames, v => { _model.Settings.ShowServerNames = v; ShowServers(); }),
                            Switch("Show file transfers (SFTP)", _model.Settings.ShowSftp, v => _model.Settings.ShowSftp = v),
                            Switch("Show when not connected", _model.Settings.ShowWhenIdle, v => _model.Settings.ShowWhenIdle = v),
                            Switch("Start with the computer", Platform.StartsWithSystem, v => Platform.StartsWithSystem = v),
                        },
                    }),
                    Heading("Servers"),
                    _servers,
                },
            },
        };

        // Not every Linux desktop has a tray to quit from.
        if (OperatingSystem.IsLinux())
        {
            var quit = new Button { Content = "Quit Termius RPC", Margin = new(0, 6, 0, 0) };
            quit.Click += (_, _) => _model.Quit();
            ((StackPanel)((ScrollViewer)Content).Content!).Children.Add(quit);
        }

        ShowServers();
        Refresh();
        _clock = new(TimeSpan.FromSeconds(1), DispatcherPriority.Background, (_, _) => Refresh());
        _clock.Start();
        Closed += (_, _) => _clock.Stop();
    }

    /// <summary>One line on what is going on, also used by the tray icon.</summary>
    public static string Describe(Model m) =>
        !m.Discord.Connected ? m.Discord.Error is { } error ? "Discord says: " + error : "Waiting for Discord to start"
        : m.Problem is not null ? "Can't read the Termius window"
        : m.Tab is null ? "Termius isn't open"
        : m.Presence is null ? "Not showing anything right now"
        : m.Discord.Error is { } refused ? "Discord says: " + refused
        : m.Presence.Details;

    public void Refresh()
    {
        var p = _model.Presence;
        _problem.IsVisible = _model.Problem is not null;
        _problemText.Text = _model.Problem?.Text;
        _problemButton.Content = _model.Problem?.Button;
        _problemButton.IsVisible = _model.Problem?.Button is not null;
        _title.Text = p is null ? "Nothing shown" : "Termius";
        Set(_details, p?.Details ?? (_model.Problem is not null ? "Can't read the Termius window" : _model.Tab is null ? "Termius isn't open" : null));
        Set(_state, p?.State);
        Set(_time, p?.Since is { } since ? (DateTimeOffset.UtcNow - since) is var t && t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t:mm\\:ss}" : $"{t:m\\:ss}" : null);
        _status.Text = _model.Discord.Connected && _model.Discord.Error is null ? "Connected to Discord" : Describe(_model);
        _dot.Background = _model.Discord.Connected && _model.Discord.Error is null ? Green : Amber;

        static void Set(TextBlock block, string? text) { block.Text = text; block.IsVisible = text is not null; }
    }

    public void ShowServers()
    {
        _servers.Children.Clear();
        if (_model.Settings.Servers.Count == 0)
            _servers.Children.Add(Box(new TextBlock { Text = "Servers appear here once you connect to them. You can then give each one a nickname or hide it.", Foreground = Dim, TextWrapping = TextWrapping.Wrap }));
        foreach (var (name, rule) in _model.Settings.Servers) _servers.Children.Add(ServerRow(name, rule));
    }

    Control ServerRow(string name, ServerRule rule)
    {
        var shown = new TextBlock { Foreground = Dim, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        var nickname = new TextBox { Text = rule.Nickname, PlaceholderText = "Nickname", MaxLength = 60, IsEnabled = !rule.Hidden, VerticalAlignment = VerticalAlignment.Center };
        var hide = new CheckBox { Content = "Hide", IsChecked = rule.Hidden, VerticalAlignment = VerticalAlignment.Center };
        void Explain() => shown.Text = $"Friends see: {_model.Settings.DisplayName(name) ?? "a server"}";
        Explain();
        // Saved when done typing, so friends never see half a name.
        void Commit()
        {
            var text = nickname.Text?.Trim() ?? "";
            if (rule.Nickname == text) return;
            rule.Nickname = text; Explain(); _model.Changed();
        }
        nickname.LostFocus += (_, _) => Commit();
        nickname.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Commit(); };
        Closing += (_, _) => Commit();
        hide.IsCheckedChanged += (_, _) => { rule.Hidden = hide.IsChecked == true; nickname.IsEnabled = !rule.Hidden; Explain(); _model.Changed(); };

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis }, shown } };
        var row = new Grid { ColumnDefinitions = new("*,130,Auto"), ColumnSpacing = 12, Children = { text, nickname, hide } };
        Grid.SetColumn(nickname, 1); Grid.SetColumn(hide, 2);
        return Box(row);
    }

    Control Switch(string text, bool on, Action<bool> set)
    {
        var toggle = new ToggleSwitch { IsChecked = on, OnContent = null, OffContent = null, MinWidth = 0 };
        toggle.IsCheckedChanged += (_, _) => { set(toggle.IsChecked == true); _model.Changed(); };
        var row = new Grid { ColumnDefinitions = new("*,Auto"), Children = { new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center }, toggle } };
        Avalonia.Automation.AutomationProperties.SetName(toggle, text);
        Grid.SetColumn(toggle, 1);
        return row;
    }

    static TextBlock Heading(string text) => new() { Text = text, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = Dim, Margin = new(4, 4, 0, 0) };
    static Border Box(Control child) => new() { Background = Card, CornerRadius = new(12), Padding = new(16, 12), Child = child };
}
