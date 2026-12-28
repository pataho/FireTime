using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using FireTime.Core;
using FireTime.Protocol;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed class MainWindow : Window
{
    private readonly DemoSession session = new();
    private readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly List<ScoreboardWindow> displays = [];
    private Palette palette = new(false);
    private ScrollViewer body = new();
    private string page = "Přehled";
    private bool light, debug, compact;
    private int replayStep;
    private bool replayActive;
    private long preparationStarted;
    private TextBlock? phaseLabel, preparationLabel, leftNumber, rightNumber, leftSource, rightSource, leftTitle, rightTitle;
    private Border? leftCard, rightCard;

    public MainWindow()
    {
        Title = "FireTime — LV 4.70";
        Width = 1280; Height = 820; MinWidth = 720; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ticker.Tick += (_, _) => Tick();
        session.Changed += Refresh;
        SizeChanged += (_, _) =>
        {
            bool next = Bounds.Width < 1040;
            if (next != compact) { compact = next; BuildShell(); }
        };
        Closed += (_, _) =>
        {
            ticker.Stop();
            session.Changed -= Refresh;
            foreach (var display in displays.ToArray()) display.Close();
        };
        BuildShell();
        ticker.Start();
    }

    private void BuildShell()
    {
        Background = palette.Background;
        var root = new Grid();
        if (compact)
            root.RowDefinitions = new RowDefinitions("Auto,*");
        else
            root.ColumnDefinitions = new ColumnDefinitions("224,*");
        var navigation = Stack(16);
        navigation.Children.Add(Text("FireTime", palette.Text, 27, true));
        navigation.Children.Add(Text("LV 4.70  ·  0.1 alpha", palette.Muted, 12));
        Panel items = compact ? Wrap() : Stack(6);
        foreach (string name in new[] { "Přehled", "Výsledky", "Displeje", "Nastavení", "Diagnostika" })
        {
            if (name == "Diagnostika" && !debug) continue;
            var button = Button(name, () => { page = name; BuildShell(); }, page == name);
            if (compact) AddWrapped((WrapPanel)items, button);
            else { button.HorizontalAlignment = HorizontalAlignment.Stretch; items.Children.Add(button); }
        }
        navigation.Children.Add(items);
        var nav = new Border { Background = palette.Surface, Padding = new Thickness(18), Child = navigation };
        root.Children.Add(nav);
        body = new ScrollViewer { HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        if (compact) Grid.SetRow(body, 1); else Grid.SetColumn(body, 1);
        root.Children.Add(body);
        Content = root;
        Refresh();
    }

    private void Refresh()
    {
        var stack = Stack(18);
        stack.Margin = new Thickness(compact ? 20 : 32);
        var header = Stack(5);
        header.Children.Add(Text(page, palette.Text, 30, true));
        header.Children.Add(Text("SIMULACE  •  Bez připojené časomíry  •  Neoficiální výsledky", palette.Warning, 13, true));
        stack.Children.Add(header);
        switch (page)
        {
            case "Výsledky": Results(stack); break;
            case "Displeje": Displays(stack); break;
            case "Nastavení": Settings(stack); break;
            case "Diagnostika": Diagnostics(stack); break;
            default: Dashboard(stack); break;
        }
        double offset = body.Offset.Y;
        body.Content = stack;
        body.Offset = new Vector(0, offset);
    }

    private void Dashboard(StackPanel stack)
    {
        var state = Stack(5);
        phaseLabel = Text("", palette.Accent, 24, true);
        state.Children.Add(phaseLabel);
        preparationLabel = Text("", palette.Warning, 32, true);
        state.Children.Add(preparationLabel);
        state.Children.Add(Text($"Pokus {session.AttemptNumber}  ·  {Mode(session.Configuration?.Mode)}  ·  Příprava {Preparation(session.Configuration)}", palette.Muted));
        stack.Children.Add(Card(palette, state));
        var pair = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var left = TimeCard("LEVÝ PROUD", out leftNumber, out leftSource, out leftTitle);
        leftCard = left;
        left.Margin = new Thickness(0, 0, 7, 0);
        var right = TimeCard("PRAVÝ PROUD", out rightNumber, out rightSource, out rightTitle);
        rightCard = right;
        right.Margin = new Thickness(7, 0, 0, 0);
        Grid.SetColumn(right, 1);
        pair.Children.Add(left); pair.Children.Add(right);
        stack.Children.Add(pair);

        var actions = Stack(10);
        actions.Children.Add(Text("Ukázkový pokus", palette.Text, 19, true));
        actions.Children.Add(Text("Příprava se odpočítává; simulovaný start přijde již po 5 s. Časy terčů se přehrají v reálném čase.", palette.Muted));
        var buttons = Wrap();
        var play = Button("Spustit simulaci", StartDemo, true);
        play.IsEnabled = !replayActive;
        AddWrapped(buttons, play);
        AddWrapped(buttons, Button("Reset simulace", ResetDemo));
        actions.Children.Add(buttons);
        stack.Children.Add(Card(palette, actions));

        var targets = Stack(10);
        targets.Children.Add(Text("Stav terčů", palette.Text, 19, true));
        bool? l = session.Targets?.L1Error, r = session.Targets?.P1Error;
        targets.Children.Add(Text($"L1 — {Target(l)}", l == true ? palette.Error : l == false ? palette.Good : palette.Muted, 16, true));
        targets.Children.Add(Text($"P1 — {Target(r)}", r == true ? palette.Error : r == false ? palette.Good : palette.Muted, 16, true));
        var tests = Wrap();
        AddWrapped(tests, Button("Ukázat chybu terčů", () => session.Apply([0xD3])));
        AddWrapped(tests, Button("Obnovit stav terčů", () => session.Apply([0xD0])));
        targets.Children.Add(tests);
        stack.Children.Add(Card(palette, targets));
        RefreshTiming(session.GetTimingSnapshot());
    }

    private Border TimeCard(string title, out TextBlock number, out TextBlock source, out TextBlock heading)
    {
        var content = Stack(10);
        heading = Text(title, palette.Muted, 13, true);
        content.Children.Add(heading);
        number = Text("—", palette.Text, 64, true);
        number.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        var view = new Viewbox { Stretch = Avalonia.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Child = number, MaxHeight = 92 };
        content.Children.Add(view);
        source = Text("sekundy", palette.Muted);
        content.Children.Add(source);
        return Card(palette, content, 18);
    }

    private void RefreshTiming(TimingSnapshot timing)
    {
        if (page != "Přehled" || phaseLabel is null || preparationLabel is null) return;
        phaseLabel.Text = LivePhase(session.Phase, timing);
        phaseLabel.Foreground = timing.StartHighlight ? palette.Warning
            : session.Phase == AttemptPhase.Complete ? palette.Good : palette.Accent;
        preparationLabel.IsVisible = session.Phase == AttemptPhase.Preparation;
        preparationLabel.Text = timing.PreparationRemainingSeconds is int seconds
            ? Countdown(seconds) : "Čas přípravy neznámý";
        UpdateTime(leftCard, leftTitle, leftNumber, leftSource, session.LeftMilliseconds, timing, session.IsResultSide(AttackSide.Left));
        UpdateTime(rightCard, rightTitle, rightNumber, rightSource, session.RightMilliseconds, timing, session.IsResultSide(AttackSide.Right));
    }

    private void UpdateTime(Border? card, TextBlock? heading, TextBlock? number, TextBlock? source,
        int? captured, TimingSnapshot timing, bool isResult)
    {
        if (card is null || heading is null || number is null || source is null) return;
        card.Background = isResult ? palette.ResultBackground : palette.Surface;
        card.BorderBrush = isResult ? palette.ResultBorder : palette.Border;
        heading.Foreground = isResult ? palette.ResultText : palette.Muted;
        number.Text = DisplayTime(captured, timing);
        number.Foreground = isResult ? palette.ResultText : captured.HasValue ? palette.Good
            : timing.ElapsedMilliseconds.HasValue ? palette.Accent : palette.Text;
        source.Foreground = isResult ? palette.ResultText : palette.Muted;
        source.Text = isResult ? "Výsledný čas" : TimeSource(captured, timing);
    }

    private void Tick()
    {
        if (replayActive) AdvanceDemo();
        var timing = session.GetTimingSnapshot();
        RefreshTiming(timing);
        foreach (var display in displays) display.RefreshTiming(timing);
    }

    private void StartDemo()
    {
        if (replayActive) return;
        ResetDemo();
        replayStep = 0;
        replayActive = true;
        preparationStarted = Stopwatch.GetTimestamp();
        session.Apply([0x55]);
    }

    private void AdvanceDemo()
    {
        if (replayStep == 0 && Stopwatch.GetElapsedTime(preparationStarted) >= TimeSpan.FromSeconds(5))
        {
            replayStep = 1;
            session.Apply([0xAB]);
        }

        int? elapsed = session.GetTimingSnapshot().ElapsedMilliseconds;
        if (replayStep == 1 && elapsed >= 6808)
        {
            replayStep = 2;
            session.Apply([0xBA, 0x01, 0x00, 0x68, 0x08]);
        }
        if (replayStep == 2 && elapsed >= 12814)
        {
            replayActive = false;
            session.Apply([0xBA, 0x02, 0x01, 0x28, 0x14]);
        }
    }

    private void ResetDemo()
    {
        replayActive = false;
        session.Apply([0xAA]);
    }

    private void Results(StackPanel stack)
    {
        stack.Children.Add(Text("Historie simulovaných pokusů v této relaci. Po zavření aplikace se neukládá.", palette.Muted));
        if (session.History.Count == 0)
            stack.Children.Add(Card(palette, Text("Zatím žádný dokončený pokus.", palette.Muted, 16)));
        foreach (var attempt in session.History.Reverse())
        {
            var row = Stack(6);
            row.Children.Add(Text($"Pokus {attempt.Number}  ·  {attempt.FinishedAt:HH:mm:ss}", palette.Text, 17, true));
            row.Children.Add(Text($"LP  {Time(attempt.LeftMilliseconds)} s     PP  {Time(attempt.RightMilliseconds)} s", palette.Text, 20, true));
            row.Children.Add(Text($"Výsledný čas: {Time(attempt.ResultMilliseconds)} s", palette.Good, 18, true));
            stack.Children.Add(Card(palette, row));
        }
    }

    private void Displays(StackPanel stack)
    {
        stack.Children.Add(Text("Otevři samostatné okno, přesuň jej na požadovaný monitor a přepni na celou obrazovku (F11).", palette.Muted));
        var options = Stack(10);
        options.Children.Add(Text("Nový virtuální displej", palette.Text, 19, true));
        var buttons = Wrap();
        AddWrapped(buttons, Button("Oba proudy", () => OpenDisplay(DisplayKind.Both), true));
        AddWrapped(buttons, Button("Levý proud", () => OpenDisplay(DisplayKind.Left)));
        AddWrapped(buttons, Button("Pravý proud", () => OpenDisplay(DisplayKind.Right)));
        options.Children.Add(buttons);
        stack.Children.Add(Card(palette, options));
        foreach (var display in displays.ToArray())
        {
            var open = Wrap();
            AddWrapped(open, Text(display.Title ?? "Displej", palette.Text, 16, true));
            AddWrapped(open, Button("Zobrazit", () => display.Activate()));
            AddWrapped(open, Button("Zavřít", () => display.Close()));
            stack.Children.Add(Card(palette, open));
        }
    }

    private void OpenDisplay(DisplayKind kind)
    {
        var display = new ScoreboardWindow(session, kind);
        displays.Add(display);
        display.Closed += (_, _) => { displays.Remove(display); if (page == "Displeje") Refresh(); };
        display.Show();
        Refresh();
    }

    private void Settings(StackPanel stack)
    {
        var device = Stack(12);
        device.Children.Add(Text("Časomíra LV 4.70", palette.Text, 19, true));
        device.Children.Add(Text("Pouze čtení – hodnoty ze simulované konfigurace.", palette.Muted));
        device.Children.Add(Text($"Čas přípravy: {Preparation(session.Configuration)}", palette.Text));
        device.Children.Add(Text($"Dráhy: {Mode(session.Configuration?.Mode)}", palette.Text));
        device.Children.Add(Text($"Spínací terče: {YesNo(session.SwitchingTargets)}", palette.Text));
        device.Children.Add(Text($"Čas na terči: {YesNo(session.TargetTime)}", palette.Text));
        stack.Children.Add(Card(palette, device));

        var appearance = Stack(12);
        appearance.Children.Add(Text("Aplikace", palette.Text, 19, true));
        appearance.Children.Add(Button(light ? "Přepnout na tmavý režim" : "Přepnout na světlý režim", () =>
        {
            light = !light;
            palette = new Palette(light);
            if (Application.Current is { } app)
                app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
            BuildShell();
        }));
        appearance.Children.Add(Button(debug ? "Vypnout diagnostiku" : "Zapnout diagnostiku", () =>
        {
            debug = !debug;
            BuildShell();
        }));
        stack.Children.Add(Card(palette, appearance));
    }

    private void Diagnostics(StackPanel stack)
    {
        stack.Children.Add(Text("Technický protokol přijatých simulačních zpráv (nejvýše 500). Žádný sériový port není otevřen.", palette.Muted));
        foreach (var entry in session.Events.Reverse())
        {
            var row = Stack(3);
            row.Children.Add(Text($"{entry.Timestamp:HH:mm:ss.fff}   {entry.Description}", palette.Text, 14, true));
            row.Children.Add(Text(entry.Hex, palette.Accent, 13));
            stack.Children.Add(Card(palette, row, 12));
        }
    }
}
