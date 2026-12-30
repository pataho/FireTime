// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using FireTime.Core;
using FireTime.Devices;
using FireTime.Protocol;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed partial class MainWindow : Window
{
    private readonly TimingSession liveSession;
    private readonly DemoSession demoSession = new();
    private TimingSession session;
    private readonly AppPreferenceStore preferenceStore = new();
    private AppPreferences preferences;
    private string? preferenceError;
    private readonly WindowPlacementTracker mainPlacement;
    private string[] ports = [];
    private string? selectedPort, portListError;
    private bool listingPorts, stopping, closing;
    private CancellationTokenSource? listenerCancellation;
    private Task? listenerTask;
    private int listenerGeneration;
    private bool ListenerActive => listenerTask is { IsCompleted: false } || stopping;
    private readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly List<ScoreboardWindow> displays = [];
    private Palette palette = new(false);
    private ScrollViewer body = new();
    private string page = "Přehled";
    private bool light, debug, compact;
    private PixelRect? displayMonitorBounds;
    private DisplayKind editedDisplayKind = DisplayKind.Both;
    private TextBlock? phaseLabel, preparationLabel, leftNumber, rightNumber, leftSource, rightSource, leftTitle, rightTitle;
    private TextBlock? lastReceivedLabel, copyRefreshNotice, headerStatus, stateSummaryLabel;
    private Border? historyWarning, stateCard;
    private bool copyRefreshPending, diagnosticCopyHeld;
    private Panel? resultRefreshActions;
    private SelectableTextBlock? diagnosticLog;
    private object? renderedSessionState;
    private Border? leftCard, rightCard;
    private TextBox? attemptLabelInput;
    private readonly List<(int Lane, AttackSide Side, Border Card, TextBlock Number, TextBlock Source, TextBlock Heading)> multiAttackCards = [];
    private readonly List<(int Lane, Border Card, TextBlock Number, TextBlock Source, TextBlock Heading)> relayCards = [];
    private readonly Dictionary<string, ToggleSwitch> preferenceToggles = new();
    private Button? selectedDisplayKindButton;

    public MainWindow()
    {
        preferences = preferenceStore.Load(out preferenceError);
        light = preferences.LightTheme;
        debug = preferences.DiagnosticsEnabled;
        palette = new Palette(light);
        if (Application.Current is { } app)
            app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        archive = historyStore.Load(out historyError);
        var restoredHistory = archive.Active.Attempts;
        liveSession = new TimingSession(false, restoredHistory: restoredHistory);
        savedCount = restoredHistory.Length;
        liveSession.Changed += PersistHistory;
        session = liveSession;
        Title = "FireTime";
        Icon = Branding.CreateWindowIcon();
        Width = 1280; Height = 820; MinWidth = 720; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        mainPlacement = new WindowPlacementTracker(this, preferences.MainWindow);
        Closing += (_, e) =>
        {
            PersistHistory();
            if (UnsavedResults && !allowUnsavedClose)
            {
                e.Cancel = true;
                _ = ConfirmUnsavedCloseAsync();
                return;
            }
            preferences = preferences with { MainWindow = mainPlacement.Snapshot() ?? preferences.MainWindow };
            SavePreferences();
        };
        ticker.Tick += (_, _) => Tick();
        session.Changed += RefreshOnSessionChanged;
        SizeChanged += (_, _) =>
        {
            bool next = Bounds.Width < 1040;
            if (next != compact) { compact = next; BuildShell(); }
        };
        Closed += (_, _) =>
        {
            closing = true;
            listenerGeneration++;
            listenerCancellation?.Cancel();
            updateCancellation?.Cancel();
            ticker.Stop();
            session.Changed -= RefreshOnSessionChanged;
            foreach (var display in displays.ToArray()) display.Close();
        };
        BuildShell();
        ticker.Start();
        _ = RefreshPortsAsync();
    }

    private void BuildShell(string? focusNavigation = null, bool preserveScroll = false)
    {
        double previousOffset = preserveScroll ? body.Offset.Y : 0;
        Background = palette.Background;
        var root = new Grid();
        if (compact)
            root.RowDefinitions = new RowDefinitions("Auto,*");
        else
            root.ColumnDefinitions = new ColumnDefinitions("236,*");
        var navigation = Stack(compact ? 8 : 16);
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        brand.Children.Add(new Image { Source = Branding.Logo, Width = 36, Height = 36 });
        var wordmark = Text("FireTime", palette.Text, 27, true);
        wordmark.VerticalAlignment = VerticalAlignment.Center;
        wordmark.FontStyle = Avalonia.Media.FontStyle.Italic;
        wordmark.FontWeight = Avalonia.Media.FontWeight.Bold;
        brand.Children.Add(wordmark);
        navigation.Children.Add(brand);
        navigation.Children.Add(Text($"{preferences.TimerProfile?.DisplayName ?? "Neznámá časomíra"}  ·  0.2 alpha", palette.Muted, 12));
        if (!compact) navigation.Children.Add(new Border { Height = 1, Background = palette.Border });
        Panel items = compact ? Wrap() : Stack(6);
        Button? focusTarget = null;
        foreach (var (name, icon) in new[]
        {
            ("Přehled", UiIcon.Dashboard), ("Výsledky", UiIcon.Trophy),
            ("Displeje", UiIcon.Monitor), ("Nastavení", UiIcon.Settings), ("Diagnostika", UiIcon.Terminal)
        })
        {
            if (name == "Diagnostika" && !debug) continue;
            var button = ControlDesign.CreateButton(name, () =>
            {
                if (page == name) return;
                page = name;
                BuildShell(name);
            }, page == name ? ActionStyle.SelectedNavigation : ActionStyle.Navigation, icon, light);
            if (name == focusNavigation) focusTarget = button;
            if (compact)
            {
                button.Margin = new Thickness(0, 0, 5, 5);
                items.Children.Add(button);
            }
            else
            {
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                items.Children.Add(button);
            }
        }
        navigation.Children.Add(items);
        var nav = new Border
        {
            Background = palette.Surface, Padding = new Thickness(compact ? 12 : 18), Child = navigation,
            BorderBrush = palette.Border, BorderThickness = compact ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0)
        };
        root.Children.Add(nav);
        body = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            // A long selectable log is already partially visible. Restoring keyboard focus
            // must not scroll its entire visual into view (e.g. after Alt+Tab).
            BringIntoViewOnFocusChange = page is not ("Diagnostika" or "Nastavení" or "Displeje")
        };
        if (compact) Grid.SetRow(body, 1); else Grid.SetColumn(body, 1);
        root.Children.Add(body);
        Content = root;
        Refresh(previousOffset);
        if (focusTarget is { } target)
            Dispatcher.UIThread.Post(() => { if (Content == root) target.Focus(); }, DispatcherPriority.Loaded);
    }

    // Session events can arrive much faster than the user can drag across text.
    // Avoid rebuilding static pages on irrelevant messages; pause only log/history
    // presentation during selection, never the underlying timing or capture.
    private object? SessionViewState() => page switch
    {
        "Přehled" => (session.Connection, session.Configuration, session.Targets,
            session.AttemptNumber, session.ActiveLane, demoSession.ReplayActive, historyError),
        "Nastavení" => (session.Connection, session.Configuration, session.SwitchingTargets,
            session.TargetTime, session.TargetTimeAnomaly, session.TargetLedCount, session.FinalTimeFlashes, session.InfoDisplay, session.BottomRowTime,
            session.ConnectionError, ListenerActive, historyError),
        "Displeje" => (session.Connection, session.Configuration, historyError),
        "Výsledky" => (session.History.Count, session.Connection, historyError, UnsavedResults, session.CanManageHistory, archive.Active.Id, viewedArchiveId),
        "Diagnostika" => (session.Events.Count, session.Events.LastOrDefault(), session.Connection, historyError),
        _ => null
    };

    private bool SelectingText()
    {
        var focused = FocusManager?.GetFocusedElement();
        return focused is SelectableTextBlock block && TopLevel.GetTopLevel(block) == this &&
            (block.SelectionStart != block.SelectionEnd || block.IsPointerOver);
    }

    private bool HoldingCopyView()
    {
        if (page == "Diagnostika")
        {
            // A selection belongs to the displayed snapshot, not to the active window.
            // Keep it frozen even if the platform clears focus/selection on deactivation.
            if (diagnosticLog is { } log && log.SelectionStart != log.SelectionEnd)
                diagnosticCopyHeld = true;
            if (diagnosticCopyHeld || !IsActive) return true;
        }
        return SelectingText() || FocusManager?.GetFocusedElement() is Button { IsPressed: true };
    }

    private void TrackDiagnosticSelection(SelectableTextBlock log)
    {
        diagnosticLog = log;
        // A selected log must not reposition the outer scroll viewer when focus returns.
        log.AddHandler(Control.RequestBringIntoViewEvent, (_, e) =>
        {
            if (diagnosticCopyHeld || log.SelectionStart != log.SelectionEnd)
                e.Handled = true;
        });
        log.PropertyChanged += (_, e) =>
        {
            if (e.Property != SelectableTextBlock.SelectionStartProperty &&
                e.Property != SelectableTextBlock.SelectionEndProperty) return;
            // Both bounds can change in one input event; observe the final range.
            Dispatcher.UIThread.Post(() =>
            {
                if (diagnosticLog == log && log.SelectionStart != log.SelectionEnd)
                {
                    diagnosticCopyHeld = true;
                    if (copyRefreshNotice is not null)
                        SetDisplayText(copyRefreshNotice, "Výpis pozastaven – Ctrl+C / Obnovit.");
                }
            }, DispatcherPriority.Input);
        };
    }

    private void RefreshOnSessionChanged()
    {
        var state = SessionViewState();
        UpdateHeader();
        if (state is not null && Equals(state, renderedSessionState))
        {
            if (page == "Přehled") RefreshTiming(session.GetTimingSnapshot());
            return;
        }
        if (page is "Výsledky" or "Diagnostika" && HoldingCopyView())
        {
            copyRefreshPending = true;
            if (page == "Výsledky" && resultRefreshActions is not null)
                resultRefreshActions.IsVisible = true;
            if (copyRefreshNotice is not null)
                SetDisplayText(copyRefreshNotice, page == "Diagnostika" && diagnosticCopyHeld
                    ? "Výpis pozastaven – Ctrl+C / Obnovit." : "Nové záznamy čekají na obnovení.");
            return;
        }
        Refresh();
    }

    private void AddDiagnosticCopyHint(StackPanel stack)
    {
        copyRefreshNotice = Text("Označ text myší a použij Ctrl+C.", palette.Muted);
        // Keep the hint and button on a fixed-height row so a status change
        // during selection cannot move the visible log.
        copyRefreshNotice.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        copyRefreshNotice.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        copyRefreshNotice.VerticalAlignment = VerticalAlignment.Center;
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        actions.Children.Add(copyRefreshNotice);
        var refresh = Button("Obnovit", Refresh, icon: UiIcon.Refresh, style: ActionStyle.Quiet);
        Grid.SetColumn(refresh, 1);
        actions.Children.Add(refresh);
        stack.Children.Add(actions);
    }

    private void Refresh() => Refresh(null);

    private void Refresh(double? previousOffset)
    {
        bool restoreLabelFocus = attemptLabelInput?.IsFocused == true;
        int labelCaret = attemptLabelInput?.CaretIndex ?? 0;
        attemptLabelInput = null;
        preferenceToggles.Clear();
        selectedDisplayKindButton = null;
        updateCheckButton = null;
        updateChannelPicker = null;
        updateStatusPanel = null;
        copyRefreshPending = false;
        diagnosticCopyHeld = false;
        diagnosticLog = null;
        copyRefreshNotice = null;
        resultRefreshActions = null;
        lastReceivedLabel = null;
        var stack = Stack(18);
        stack.Margin = new Thickness(compact ? 20 : 32);
        var header = Stack(5);
        header.Children.Add(Text(page, palette.Text, 30, true));
        headerStatus = Text("", palette.Warning, 13, true);
        header.Children.Add(headerStatus);
        stack.Children.Add(header);
        historyWarning = Card(palette, Text("Výsledky nelze načíst nebo uložit. Nové výsledky exportuj do CSV; existující soubor nebude přepsán, pokud se jej nepodařilo načíst.", palette.Warning));
        stack.Children.Add(historyWarning);
        UpdateHeader();
        switch (page)
        {
            case "Výsledky": Results(stack); break;
            case "Displeje": Displays(stack); break;
            case "Nastavení": Settings(stack); break;
            case "Diagnostika": Diagnostics(stack); break;
            default: Dashboard(stack); break;
        }
        double offset = previousOffset ?? body.Offset.Y;
        body.Content = stack;
        body.Offset = new Vector(0, offset);
        if (restoreLabelFocus && attemptLabelInput is { IsReadOnly: false } input)
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && attemptLabelInput == input && !input.IsReadOnly)
                {
                    input.Focus();
                    input.CaretIndex = Math.Min(labelCaret, input.Text?.Length ?? 0);
                }
            }, DispatcherPriority.Loaded);
        if (page is ("Diagnostika" or "Nastavení" or "Displeje" or "Výsledky") && offset > 0)
        {
            // On a content replacement the old offset can be coerced against a
            // transient extent. Reapply it once the replacement has been laid out.
            var viewer = body;
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && body == viewer && viewer.Content == stack)
                    viewer.Offset = new Vector(0, Math.Min(offset, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height)));
            }, DispatcherPriority.Loaded);
        }
        renderedSessionState = SessionViewState();
    }

    private void UpdateHeader()
    {
        if (headerStatus is not null)
        {
            if (!session.IsSimulation && session.UnknownCommunicationHex is string hex &&
                session.Connection is DeviceConnection.Connected or DeviceConnection.WaitingForConfiguration)
            {
                string preview = hex.Length > 32 ? hex[..32] + "…" : hex;
                SetDisplayText(headerStatus, $"{preferences.TimerProfile?.DisplayName ?? "Neznámá časomíra"}  •  Neznámá komunikace (0x{preview})");
                headerStatus.Foreground = palette.Error;
            }
            else
            {
                SetDisplayText(headerStatus, session.IsSimulation ? "SIMULACE  •  Neoficiální výsledky" :
                    (preferences.TimerProfile?.DisplayName ?? "Neznámá časomíra") + "  •  " + ConnectionLabel(session));
                headerStatus.Foreground = !session.IsSimulation && session.Connection == DeviceConnection.Connected
                    ? palette.Good : palette.Warning;
            }
        }
        if (historyWarning is not null) historyWarning.IsVisible = historyError is not null;
    }

    private void Dashboard(StackPanel stack)
    {
        multiAttackCards.Clear();
        relayCards.Clear();
        leftCard = rightCard = null;
        var state = Stack(5);
        phaseLabel = CopyText("", palette.Accent, 24, true);
        state.Children.Add(phaseLabel);
        preparationLabel = CopyText("", palette.Warning, 32, true);
        state.Children.Add(preparationLabel);
        string activeLane = session.MeasurementMode?.SelectLaneOnFirstResult == true ? $"  ·  Dráha {session.ActiveLane?.ToString() ?? "—"}" : "";
        stateSummaryLabel = CopyText(session.Configuration is null
            ? "Režim měření se zobrazí po načtení konfigurace časomíry."
            : $"Pokus {session.AttemptNumber}  ·  {Mode(session.Configuration?.Mode)}{activeLane}{(session.Capabilities.Preparation ? $"  ·  Příprava {Preparation(session.Configuration)}" : "")}", palette.Muted);
        state.Children.Add(stateSummaryLabel);
        if (!session.IsSimulation)
        {
            if (session.Connection != DeviceConnection.Connected)
            {
                state.Children.Add(Text(ConnectionHint(session), palette.Muted));
                var connectionActions = Wrap();
                if (preferences.TimerProfile is not null && preferences.PreferredPort is { } preferred && !ListenerActive &&
                    session.Connection is DeviceConnection.Disconnected or DeviceConnection.Faulted)
                {
                    var quickConnect = Button($"Začít poslouchat ({preferences.TimerVersion} · {preferred})", () => _ = StartPreferredPortAsync(), true, UiIcon.Plug);
                    quickConnect.IsEnabled = !listingPorts;
                    AddWrapped(connectionActions, quickConnect);
                }
                AddWrapped(connectionActions, Button("Nastavení připojení", () => { page = "Nastavení"; BuildShell(); }, icon: UiIcon.Settings));
                state.Children.Add(connectionActions);
                if (portListError is not null) state.Children.Add(CopyText(portListError, palette.Error));
                if (session.ConnectionError is not null) state.Children.Add(CopyText(session.ConnectionError, palette.Error));
            }
            lastReceivedLabel = CopyText("", palette.Muted);
            state.Children.Add(lastReceivedLabel);
        }
        stateCard = Card(palette, state);
        stack.Children.Add(stateCard);
        // Do not assume a measurement mode before receiving a valid configuration.
        if (session.Configuration is null)
        {
            RefreshTiming(session.GetTimingSnapshot());
            return;
        }
        if (preferences.ShowAttemptLabel)
        {
            var owner = session;
            bool running = owner.Phase == AttemptPhase.Running;
            var group = Stack(6);
            group.Children.Add(Text("Označení týmu / pokusu", palette.Text, 14, true));
            var input = new TextBox
            {
                Text = running ? owner.CurrentAttemptLabel ?? "" : owner.NextAttemptLabel,
                PlaceholderText = "Např. SDH Měrotín",
                MaxLength = TimingSession.MaxAttemptLabelLength,
                IsReadOnly = running
            };
            AutomationProperties.SetName(input, "Označení týmu nebo pokusu");
            input.TextChanged += (_, _) =>
            {
                if (session == owner && !input.IsReadOnly && preferences.ShowAttemptLabel)
                    owner.SetNextAttemptLabel(input.Text);
            };
            attemptLabelInput = input;
            group.Children.Add(input);
            stack.Children.Add(Card(palette, group, 14));
        }
        if (session.IsSimulation)
        {
            var actions = Stack(10);
            actions.Children.Add(Text("Ukázkový pokus", palette.Text, 19, true));
            var modes = TimingModes.All.Where(m => demoSession.Capabilities.Supports(m.Mode)).Select(m => m.Mode).ToArray();
            var modePicker = new ComboBox
            {
                ItemsSource = modes.Select(mode => Mode(mode)).ToArray(),
                SelectedIndex = Array.FindIndex(modes, mode => mode == demoSession.Configuration?.Mode),
                IsEnabled = !demoSession.ReplayActive
            };
            AutomationProperties.SetName(modePicker, "Režim simulace");
            actions.Children.Add(Text("Režim simulace", palette.Text, 14, true));
            actions.Children.Add(modePicker);
            modePicker.SelectionChanged += (_, _) =>
            {
                int index = modePicker.SelectedIndex;
                if (session == demoSession && !demoSession.ReplayActive && index >= 0 && index < modes.Length &&
                    demoSession.Configuration?.Mode != modes[index])
                    demoSession.SelectMode(modes[index]);
            };
            actions.Children.Add(Text("Simulovaný start po 5 s přípravy. Časy terčů a drah se zobrazují postupně.", palette.Muted));
            var buttons = Wrap();
            var play = Button("Spustit simulaci", StartDemo, true, UiIcon.Play);
            play.IsEnabled = !demoSession.ReplayActive;
            AddWrapped(buttons, play);
            AddWrapped(buttons, Button("Reset simulace", ResetDemo, icon: UiIcon.Refresh));
            actions.Children.Add(buttons);
            stack.Children.Add(Card(palette, actions));
        }
        int relayCount = session.MeasurementMode?.RelayLaneCount ?? 0;
        if (relayCount > 0)
        {
            // Each lane shows the shared elapsed time until its own result arrives.
            var results = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(relayCount == 1 ? "*" : relayCount == 3 && !compact ? "*,*,*" : "*,*"),
                ColumnSpacing = 14,
                RowSpacing = 14
            };
            int columns = results.ColumnDefinitions.Count;
            for (int i = 0; i < relayCount; i++)
            {
                int row = i / columns;
                if (row >= results.RowDefinitions.Count)
                    results.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var card = TimeCard($"DRÁHA {i + 1}", out var number, out var source, out var heading);
                relayCards.Add((i + 1, card, number, source, heading));
                Grid.SetRow(card, row);
                Grid.SetColumn(card, i % columns);
                results.Children.Add(card);
            }
            stack.Children.Add(results);
        }
        else if (session.MeasurementMode is { Kind: MeasurementKind.Attack, SelectLaneOnFirstResult: false })
        {
            var pair = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
            for (int lane = 1; lane <= session.MeasurementMode!.LaneCount; lane++)
            {
                var column = Stack(10);
                column.Children.Add(Text($"Dráha {lane}", palette.Text, 20, true));
                foreach (var side in new[] { AttackSide.Left, AttackSide.Right })
                {
                    var card = TimeCard(side == AttackSide.Left ? "LEVÝ PROUD" : "PRAVÝ PROUD",
                        out var number, out var source, out var heading);
                    multiAttackCards.Add((lane, side, card, number, source, heading));
                    column.Children.Add(card);
                }
                Grid.SetColumn(column, lane - 1);
                pair.Children.Add(column);
            }
            stack.Children.Add(pair);
        }
        else
        {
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
        }


        if (!session.Capabilities.TargetStatus)
        {
            RefreshTiming(session.GetTimingSnapshot());
            return;
        }
        var targets = Stack(10);
        targets.Children.Add(Text("Stav terčů", palette.Text, 19, true));
        var targetGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var lane1 = TargetLane(1, session.Targets?.L1Error, session.Targets?.P1Error);
        var lane2 = TargetLane(2, session.Targets?.L2Error, session.Targets?.P2Error);
        Grid.SetColumn(lane2, 1);
        if (relayCount == 0)
        {
            targetGrid.Children.Add(lane1);
            targetGrid.Children.Add(lane2);
            targets.Children.Add(targetGrid);
        }
        else
        {
            bool?[] errors = [session.Targets?.L1Error, session.Targets?.P1Error, session.Targets?.L2Error, session.Targets?.P2Error];
            var relayTargets = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(relayCount > 2 ? "*,*" : "*"),
                ColumnSpacing = 14,
                RowSpacing = 8
            };
            int columns = relayTargets.ColumnDefinitions.Count;
            for (int i = 0; i < relayCount; i++)
            {
                int row = i / columns;
                if (row >= relayTargets.RowDefinitions.Count)
                    relayTargets.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var status = CopyText($"Dráha {i + 1} — {Target(errors[i])}",
                    errors[i] == true ? palette.Error : errors[i] == false ? palette.Good : palette.Muted, 16, true);
                Grid.SetRow(status, row);
                Grid.SetColumn(status, i % columns);
                relayTargets.Children.Add(status);
            }
            targets.Children.Add(relayTargets);
        }
        if (session.IsSimulation)
        {
            var tests = Wrap();
            AddWrapped(tests, Button("Ukázat chybu terčů", () => demoSession.Emit(new(TimingMessageKind.Targets, [], Targets: new(true, true, true, true))), icon: UiIcon.Warning));
            AddWrapped(tests, Button("Obnovit stav terčů", () => demoSession.Emit(new(TimingMessageKind.Targets, [], Targets: new(false, false, false, false))), icon: UiIcon.Check));
            targets.Children.Add(tests);
        }
        stack.Children.Add(Card(palette, targets));
        RefreshTiming(session.GetTimingSnapshot());
    }

    private StackPanel TargetLane(int lane, bool? left, bool? right)
    {
        var group = Stack(6);
        group.Children.Add(Text($"Dráha {lane}", palette.Muted, 14, true));
        group.Children.Add(CopyText($"L{lane} — {Target(left)}", left == true ? palette.Error : left == false ? palette.Good : palette.Muted, 16, true));
        group.Children.Add(CopyText($"P{lane} — {Target(right)}", right == true ? palette.Error : right == false ? palette.Good : palette.Muted, 16, true));
        return group;
    }

    private Border TimeCard(string title, out TextBlock number, out TextBlock source, out TextBlock heading)
    {
        var content = Stack(10);
        heading = Text(title, palette.Muted, 13, true);
        content.Children.Add(heading);
        number = CopyText("—", palette.Text, 64, true);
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
        if (attemptLabelInput is { } labelInput)
        {
            bool running = session.Phase == AttemptPhase.Running;
            if (labelInput.IsReadOnly != running)
            {
                labelInput.IsReadOnly = running;
                labelInput.Text = running ? session.CurrentAttemptLabel ?? "" : session.NextAttemptLabel;
            }
        }
        SetDisplayText(phaseLabel, session.IsSimulation || session.Connection == DeviceConnection.Connected
            ? LivePhase(session.Phase, timing) : ConnectionLabel(session));
        if (lastReceivedLabel is not null)
        {
            lastReceivedLabel.IsVisible = session.LastReceivedAt.HasValue;
            SetDisplayText(lastReceivedLabel, session.LastReceivedAt is { } received ? $"Poslední data: {received:HH:mm:ss}" : "");
        }
        bool preparationWarning = session.Phase == AttemptPhase.Preparation && timing.PreparationEndingSoon;
        if (stateCard is not null)
        {
            stateCard.Background = preparationWarning ? palette.WarningBackground : palette.Surface;
            stateCard.BorderBrush = preparationWarning ? palette.WarningBorder : palette.Border;
        }
        phaseLabel.Foreground = preparationWarning ? palette.WarningText : timing.StartHighlight ? palette.Warning
            : session.Phase == AttemptPhase.Complete ? palette.Good : session.Phase == AttemptPhase.DataError ? palette.Error : palette.Accent;
        preparationLabel.Foreground = preparationWarning ? palette.WarningText : palette.Warning;
        if (stateSummaryLabel is not null)
            stateSummaryLabel.Foreground = preparationWarning ? palette.WarningText : palette.Muted;
        if (lastReceivedLabel is not null)
            lastReceivedLabel.Foreground = preparationWarning ? palette.WarningText : palette.Muted;
        preparationLabel.IsVisible = session.Phase == AttemptPhase.Preparation;
        SetDisplayText(preparationLabel, timing.PreparationRemainingSeconds is int seconds
            ? Countdown(seconds) : "Čas přípravy neznámý");
        foreach (var item in relayCards)
        {
            int? captured = session.GetLaneMeasurement(item.Lane).RelayMilliseconds;
            bool finished = captured.HasValue &&
                session.Phase is (AttemptPhase.Running or AttemptPhase.Complete or AttemptPhase.Recall);
            UpdateTime(item.Card, item.Heading, item.Number, item.Source, captured, timing, finished);
        }
        foreach (var item in multiAttackCards)
        {
            var lane = session.GetLaneMeasurement(item.Lane);
            int? captured = item.Side == AttackSide.Left ? lane.LeftMilliseconds : lane.RightMilliseconds;
            UpdateTime(item.Card, item.Heading, item.Number, item.Source, captured, timing,
                session.IsMultiAttackResultSide(item.Lane, item.Side));
        }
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
        SetDisplayText(number, DisplayTime(captured, timing));
        number.Foreground = isResult ? palette.ResultText : captured.HasValue ? palette.Good
            : timing.ElapsedMilliseconds.HasValue ? palette.Accent : palette.Text;
        source.Foreground = isResult ? palette.ResultText : palette.Muted;
        source.Text = session.Phase == AttemptPhase.Recall
            ? (captured.HasValue ? "Paměť" : "Paměť – časy nejsou dostupné")
            : isResult ? "Výsledný čas" : TimeSource(captured, timing, session.IsSimulation);
    }

    private void Tick()
    {
        if (copyRefreshPending && !HoldingCopyView()) Refresh();
        if (session.IsSimulation) demoSession.AdvanceReplay();
        var timing = session.GetTimingSnapshot();
        RefreshTiming(timing);
        foreach (var display in displays) display.RefreshTiming(timing);
    }

    private void StartDemo()
    {
        if (session.IsSimulation) demoSession.StartReplay();
    }

    private void ResetDemo()
    {
        if (session.IsSimulation) demoSession.ResetReplay();
    }

    private void Results(StackPanel stack)
    {
        stack.Children.Add(Text(session.IsSimulation ? "Historie simulovaných pokusů v této relaci. Po zavření aplikace se neukládá." : "Dokončené pokusy z časomíry se automaticky ukládají do historie.", palette.Muted));
        if (!session.IsSimulation && UnsavedResults)
            stack.Children.Add(Button("Zkusit znovu uložit výsledky", () => { PersistHistory(); Refresh(); }, true, UiIcon.Refresh));
        ResultSession? viewingArchive = null;
        if (!session.IsSimulation)
        {
            var previous = archive.Archived.Reverse().ToArray();
            int selected = Array.FindIndex(previous, entry => entry.Id == viewedArchiveId) + 1;
            if (selected > 0) viewingArchive = previous[selected - 1];
            stack.Children.Add(Text("Soutěž / trénink", palette.Text, 14, true));
            var picker = new ComboBox
            {
                ItemsSource = new[] { $"Aktuální: {SessionLabel(archive.Active)}" }
                    .Concat(previous.Select(entry => $"Archiv: {SessionLabel(entry)} ({entry.Attempts.Length})")).ToArray(),
                SelectedIndex = selected
            };
            picker.SelectionChanged += (_, _) =>
            {
                int index = picker.SelectedIndex;
                if (index < 0 || index > previous.Length) return;
                Guid? next = index == 0 ? null : previous[index - 1].Id;
                if (viewedArchiveId == next) return;
                viewedArchiveId = next;
                historyActionMessage = null;
                Refresh();
            };
            stack.Children.Add(picker);
            if (viewingArchive is not null)
                stack.Children.Add(Text("Archivované výsledky lze exportovat, upravit jejich označení nebo smazat celý archiv.", palette.Muted));
        }
        IReadOnlyList<CompletedAttempt> shownAttempts = viewingArchive is { } past ? past.Attempts : session.History;
        var export = Button("Exportovat CSV", () => _ = SaveExportAsync(
            SessionExports.ResultsCsv(shownAttempts, session.IsSimulation), "csv",
            $"FireTime-vysledky-{(session.IsSimulation ? "simulace-" : "")}{DateTime.Now:yyyyMMdd-HHmmss}",
            "Výsledky CSV", "Výsledky"), icon: UiIcon.Download);
        export.IsEnabled = shownAttempts.Count > 0 && !exporting;
        var actions = Wrap();
        AddWrapped(actions, export);
        if (viewingArchive is { } archived)
        {
            var delete = Button("Smazat archivovanou soutěž / trénink", () => _ = DeleteArchivedSessionAsync(archived.Id), icon: UiIcon.Trash, style: ActionStyle.Danger);
            delete.IsEnabled = session.CanManageHistory;
            AddWrapped(actions, delete);
        }
        else
        {
            var clear = Button("Vymazat aktuální historii", () => _ = ClearHistoryAsync(), icon: UiIcon.Trash, style: ActionStyle.Danger);
            clear.IsEnabled = session.History.Count > 0 && session.CanManageHistory;
            AddWrapped(actions, clear);
        }
        if (!session.IsSimulation)
        {
            var start = Button("Nová soutěž / trénink", () => _ = NewSessionAsync(), true, UiIcon.Plus);
            start.IsEnabled = session.CanManageHistory;
            AddWrapped(actions, start);
        }
        stack.Children.Add(actions);
        if (!session.CanManageHistory)
            stack.Children.Add(Text("Historii lze měnit až po skončení pokusu nebo resetu časomíry.", palette.Muted));
        HistoryActionStatus(stack);
        ExportStatus(stack, "Výsledky");
        if (shownAttempts.Count == 0)
            stack.Children.Add(Card(palette, Text("Zatím žádný dokončený pokus.", palette.Muted, 16)));
        foreach (var attempt in shownAttempts.Reverse())
        {
            // One text selection per attempt, including the green final result.
            // Use one font size so Avalonia's selection foreground does not alter layout.
            var result = CopyText("", palette.Text, 18, true);
            result.LineSpacing = 6;
            string attemptLabel = string.IsNullOrWhiteSpace(attempt.Label) ? "" : $"  ·  {attempt.Label}";
            string deviceLabel = attempt.DeviceModel ?? "Model neznámý";
            Guid? editArchiveId = viewingArchive?.Id;
            var edit = Button("Upravit označení", () => _ = EditAttemptLabelAsync(attempt, editArchiveId), style: ActionStyle.Quiet);
            edit.Content = ControlDesign.Icon(UiIcon.Edit);
            edit.IsEnabled = session.CanManageHistory;
            edit.Padding = new Thickness(3);
            edit.MinHeight = edit.Height = 28;
            edit.MinWidth = edit.Width = 28;
            edit.VerticalAlignment = VerticalAlignment.Top;
            ToolTip.SetTip(edit, "Upravit označení");
            AutomationProperties.SetName(edit, $"Upravit označení pokusu {attempt.Number}");
            // Keep the entire result selectable and the edit action beside it,
            // not in a separate row that increases every card's height.
            var resultContent = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
            resultContent.Children.Add(result);
            Grid.SetColumn(edit, 1);
            resultContent.Children.Add(edit);
            if (attempt.LaneResults is { } lanes)
            {
                result.Text = $"Pokus {attempt.Number}{attemptLabel}  ·  {Mode(attempt.Mode)}  ·  {deviceLabel}  ·  {attempt.FinishedAt:HH:mm:ss}  ·  {attempt.FinishedAt:dd.MM.yyyy}\n" +
                    string.Join("\n", lanes.OrderBy(lane => lane.ResultMilliseconds).ThenBy(lane => lane.Lane).Select(lane =>
                        lane.RelayMilliseconds.HasValue
                            ? $"Dráha {lane.Lane}  ·  {Time(lane.RelayMilliseconds)} s"
                            : $"Dráha {lane.Lane}  ·  LP {Time(lane.LeftMilliseconds)} s  ·  PP {Time(lane.RightMilliseconds)} s  ·  C {Time(lane.ResultMilliseconds)} s"));
                stack.Children.Add(Card(palette, resultContent));
                continue;
            }
            result.Inlines = new InlineCollection
            {
                new Run { Text = $"Pokus {attempt.Number}{attemptLabel}  ·  Dráha {attempt.Lane}  ·  {deviceLabel}  ·  {attempt.FinishedAt:HH:mm:ss}  ·  {attempt.FinishedAt:dd.MM.yyyy}" },
                new LineBreak(),
                new Run { Text = $"LP  {Time(attempt.LeftMilliseconds)} s     PP  {Time(attempt.RightMilliseconds)} s" },
                new LineBreak(),
                new Run { Text = $"Výsledný čas: {Time(attempt.ResultMilliseconds)} s", Foreground = palette.Good }
            };
            stack.Children.Add(Card(palette, resultContent));
        }

        // Do not insert controls above selected results. Only expose manual
        // refresh after a queued update, below the unchanged result cards.
        var refreshActions = Wrap();
        refreshActions.IsVisible = false;
        var pending = Text("Výpis čeká na obnovení.", palette.Muted);
        pending.VerticalAlignment = VerticalAlignment.Center;
        AddWrapped(refreshActions, pending);
        AddWrapped(refreshActions, Button("Obnovit", Refresh, icon: UiIcon.Refresh, style: ActionStyle.Quiet));
        resultRefreshActions = refreshActions;
        stack.Children.Add(refreshActions);
    }

    private void Displays(StackPanel stack)
    {
        stack.Children.Add(Text("Vyber monitor pro nové okno nebo použij poslední umístění. F11 přepíná celou obrazovku.", palette.Muted));
        var options = Stack(10);
        options.Children.Add(Text("Nový virtuální displej", palette.Text, 19, true));
        var screens = Screens.All.ToArray();
        var monitorNames = new[] { "Poslední umístění / výchozí monitor" }.Concat(
            screens.Select((screen, index) => $"Monitor {index + 1} — {screen.Bounds.Width} × {screen.Bounds.Height} px ({screen.Scaling:P0})")).ToArray();
        int selectedMonitor = Array.FindIndex(screens, screen => displayMonitorBounds is { } bounds && screen.Bounds.Equals(bounds)) + 1;
        var monitor = new ComboBox { ItemsSource = monitorNames, SelectedIndex = selectedMonitor };
        monitor.SelectionChanged += (_, _) => displayMonitorBounds = monitor.SelectedIndex > 0
            && monitor.SelectedIndex <= screens.Length ? screens[monitor.SelectedIndex - 1].Bounds : null;
        options.Children.Add(Text("Monitor", palette.Muted, 14, true));
        options.Children.Add(monitor);
        var buttons = Wrap();
        int relayCount = session.MeasurementMode?.RelayLaneCount ?? 0;
        if (relayCount > 0 || session.MeasurementMode is { Kind: MeasurementKind.Attack, SelectLaneOnFirstResult: false })
        {
            AddWrapped(buttons, Button("Všechny dráhy", () => OpenDisplay(DisplayKind.Both), true, UiIcon.Monitor));
            for (int lane = 1; lane <= session.MeasurementMode!.LaneCount; lane++)
            {
                int selected = lane;
                AddWrapped(buttons, Button($"Dráha {lane}", () => OpenDisplay(DisplayKind.Both, selected), icon: UiIcon.Monitor));
            }
        }
        else
        {
            AddWrapped(buttons, Button("Oba proudy", () => OpenDisplay(DisplayKind.Both), true, UiIcon.Monitor));
            AddWrapped(buttons, Button("Levý proud", () => OpenDisplay(DisplayKind.Left), icon: UiIcon.Monitor));
            AddWrapped(buttons, Button("Pravý proud", () => OpenDisplay(DisplayKind.Right), icon: UiIcon.Monitor));
        }
        options.Children.Add(buttons);
        stack.Children.Add(Card(palette, options));
        DisplayConfiguration(stack);
        foreach (var display in displays.ToArray())
        {
            var open = Wrap();
            AddWrapped(open, Text(display.Title ?? "Displej", palette.Text, 16, true));
            AddWrapped(open, Button("Zobrazit", () => display.Activate(), icon: UiIcon.Monitor));
            AddWrapped(open, Button("Zavřít", () => display.Close(), icon: UiIcon.Close));
            stack.Children.Add(Card(palette, open));
        }
    }

    private ScoreboardPreferences DisplayOptions(DisplayKind kind) =>
        preferences.DisplayOptions.TryGetValue(kind.ToString(), out var option) ? option : new();

    private void DisplayConfiguration(StackPanel stack)
    {
        var config = Stack(10);
        config.Children.Add(Text("Nastavení virtuálních displejů", palette.Text, 19, true));
        var kinds = new[]
        {
            (Kind: DisplayKind.Both, Label: "Oba proudy"),
            (Kind: DisplayKind.Left, Label: "Levý proud"),
            (Kind: DisplayKind.Right, Label: "Pravý proud")
        };

        // A full-width segmented header, not another form field.
        var segments = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*"), ColumnSpacing = 4 };
        void SelectKind(int index)
        {
            if (kinds[index].Kind == editedDisplayKind) return;
            editedDisplayKind = kinds[index].Kind;
            Refresh();
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && page == "Displeje") selectedDisplayKindButton?.Focus();
            }, DispatcherPriority.Loaded);
        }

        for (int i = 0; i < kinds.Length; i++)
        {
            int index = i;
            var entry = kinds[index];
            bool selected = entry.Kind == editedDisplayKind;
            var segment = ControlDesign.CreateButton(entry.Label, () => SelectKind(index),
                selected ? ActionStyle.SelectedSegment : ActionStyle.Segment, lightTheme: light);
            segment.HorizontalAlignment = HorizontalAlignment.Stretch;
            segment.KeyDown += (_, e) =>
            {
                int next = e.Key switch
                {
                    Avalonia.Input.Key.Left => (index + kinds.Length - 1) % kinds.Length,
                    Avalonia.Input.Key.Right => (index + 1) % kinds.Length,
                    Avalonia.Input.Key.Home => 0,
                    Avalonia.Input.Key.End => kinds.Length - 1,
                    _ => -1
                };
                if (next < 0) return;
                e.Handled = true;
                SelectKind(next);
            };
            if (selected) selectedDisplayKindButton = segment;
            Grid.SetColumn(segment, index);
            segments.Children.Add(segment);
        }
        var header = new Border
        {
            Child = segments, Padding = new Thickness(4), CornerRadius = new CornerRadius(10),
            Background = palette.Background, BorderBrush = palette.Border, BorderThickness = new Thickness(1)
        };
        AutomationProperties.SetName(header, "Typ displeje pro nastavení");
        config.Children.Add(header);
        config.Children.Add(DisplaySettings(editedDisplayKind));
        stack.Children.Add(Card(palette, config));
    }

    private Control DisplaySettings(DisplayKind kind)
    {
        var config = Stack(10);
        config.Margin = new Thickness(0, 10, 0, 0);
        var current = DisplayOptions(kind);
        void Change(ScoreboardPreferences next)
        {
            editedDisplayKind = kind;
            preferences.DisplayOptions[kind.ToString()] = next;
            SavePreferences();
            foreach (var display in displays.Where(d => d.Kind == kind)) display.ApplyOptions(next);
            Refresh();
        }
        config.Children.Add(PreferenceToggle($"display-brand-{kind}", "Zobrazovat značku FireTime", current.ShowBrand,
            value => Change(current with { ShowBrand = value })));
        config.Children.Add(PreferenceToggle($"display-labels-{kind}", "Zobrazovat názvy proudů", current.ShowLabels,
            value => Change(current with { ShowLabels = value })));
        config.Children.Add(Text("Styl označení proudů", palette.Text));
        var labelStyle = new ComboBox { ItemsSource = new[] { "Podle nastavení časomíry (L, P, C)", "Klasické označení FireTime" }, SelectedIndex = current.FollowTimerLabels ? 0 : 1, IsEnabled = current.ShowLabels };
        labelStyle.SelectionChanged += (_, _) =>
        {
            if (labelStyle.SelectedIndex >= 0 && (labelStyle.SelectedIndex == 0) != current.FollowTimerLabels)
                Change(current with { FollowTimerLabels = labelStyle.SelectedIndex == 0 });
        };
        config.Children.Add(labelStyle);
        config.Children.Add(PreferenceToggle($"display-phase-{kind}", "Zobrazovat běžný stav pokusu", current.ShowPhase,
            value => Change(current with { ShowPhase = value })));
        config.Children.Add(PreferenceToggle($"display-fullscreen-{kind}", "Skrýt ovládání na celé obrazovce", current.HideFullscreenControls,
            value => Change(current with { HideFullscreenControls = value })));
        if (kind == DisplayKind.Both)
            config.Children.Add(PreferenceToggle($"display-horizontal-{kind}", "Proudy vedle sebe", current.SideBySide,
                value => Change(current with { SideBySide = value })));
        config.Children.Add(Button("Obnovit výchozí nastavení", () => Change(new()), icon: UiIcon.Refresh, style: ActionStyle.Quiet));
        config.Children.Add(Text("Simulace, START, chyby a nesynchronizovaná časomíra zůstávají vždy označené. F11 nebo Esc ukončí celou obrazovku.", palette.Muted));
        if (preferenceError is not null) config.Children.Add(Text("Nastavení se nepodařilo uložit.", palette.Warning));
        return config;
    }

    private void OpenDisplay(DisplayKind kind, int? lane = null)
    {
        var display = new ScoreboardWindow(session, kind, DisplayOptions(kind), lane);
        string placementKey = lane is int selectedLane ? $"Lane{selectedLane}" : kind.ToString();
        preferences.DisplayWindows.TryGetValue(placementKey, out var saved);
        if (Screens.All.FirstOrDefault(screen => displayMonitorBounds is { } bounds && screen.Bounds.Equals(bounds)) is { } screen)
        {
            var area = screen.WorkingArea;
            double scale = screen.Scaling > 0 ? screen.Scaling : 1;
            double width = Math.Clamp(saved?.Width ?? display.Width, display.MinWidth, Math.Max(display.MinWidth, area.Width / scale));
            double height = Math.Clamp(saved?.Height ?? display.Height, display.MinHeight, Math.Max(display.MinHeight, area.Height / scale));
            int x = area.X + Math.Max(0, (area.Width - (int)Math.Ceiling(width * scale)) / 2);
            int y = area.Y + Math.Max(0, (area.Height - (int)Math.Ceiling(height * scale)) / 2);
            saved = new WindowPlacement(x, y, width, height);
        }
        var placement = new WindowPlacementTracker(display, saved);
        display.Closing += (_, _) =>
        {
            if (placement.Snapshot() is { } snapshot)
            {
                preferences.DisplayWindows[placementKey] = snapshot;
                SavePreferences();
            }
        };
        displays.Add(display);
        display.Closed += (_, _) => { displays.Remove(display); if (page == "Displeje") Refresh(); };
        display.Show();
        Refresh();
    }

    private Control PreferenceToggle(string key, string label, bool current, Action<bool> change)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        var caption = Text(label, palette.Text);
        caption.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(caption);
        var toggle = new ToggleSwitch
        {
            IsChecked = current, OnContent = "Ano", OffContent = "Ne",
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(toggle, label);
        preferenceToggles[key] = toggle;
        toggle.IsCheckedChanged += (_, _) =>
        {
            if (toggle.IsChecked is not bool value || value == current) return;
            // A preference update rebuilds the settings controls. Restore keyboard
            // focus to the replacement switch, not the scroll container.
            bool restoreFocus = toggle.IsFocused;
            change(value);
            if (restoreFocus)
                Dispatcher.UIThread.Post(() =>
                {
                    if (!closing && preferenceToggles.TryGetValue(key, out var next))
                        next.Focus();
                }, DispatcherPriority.Loaded);
        };
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        return row;
    }

    private void Settings(StackPanel stack)
    {
        var connection = Stack(12);
        connection.Children.Add(Text("Připojení časomíry", palette.Text, 19, true));
        var modeButtons = Wrap();
        var liveMode = Button("Skutečná časomíra", () => SwitchSession(liveSession), !session.IsSimulation);
        liveMode.IsEnabled = session.IsSimulation;
        var simulationMode = Button("Simulace", () => SwitchSession(demoSession), session.IsSimulation);
        simulationMode.IsEnabled = !session.IsSimulation && !ListenerActive;
        AddWrapped(modeButtons, liveMode);
        AddWrapped(modeButtons, simulationMode);
        connection.Children.Add(modeButtons);
        if (!session.IsSimulation)
        {
            connection.Children.Add(Text(ConnectionHint(session), palette.Muted));
            var version = new ComboBox { ItemsSource = TimingDeviceProfiles.All.Select(p => p.DisplayName).ToArray(),
                SelectedItem = preferences.TimerProfile?.DisplayName, PlaceholderText = "Vyber verzi časomíry", IsEnabled = !ListenerActive };
            connection.Children.Add(Text("Verze časomíry", palette.Text, 14, true));
            connection.Children.Add(version);
            var portChoice = new ComboBox { ItemsSource = ports, SelectedItem = selectedPort, PlaceholderText = "Vyber sériový port", MinWidth = 200, IsEnabled = !ListenerActive };
            connection.Children.Add(Text("Sériový port", palette.Text, 14, true));
            connection.Children.Add(portChoice);
            var buttons = Wrap();
            var connect = Button("Začít poslouchat", StartListening, true, UiIcon.Plug);
            connect.IsEnabled = !ListenerActive && selectedPort is not null && preferences.TimerProfile is not null;
            version.SelectionChanged += (_, _) =>
            {
                if (ListenerActive || version.SelectedItem is not string name) return;
                var profile = TimingDeviceProfiles.All.FirstOrDefault(p => p.DisplayName == name);
                if (profile is null) return;
                preferences = preferences with { TimerProfileId = profile.Id, TimerVersion = profile.DisplayName };
                SavePreferences();
                liveSession.Disconnect();
                connect.IsEnabled = selectedPort is not null;
            };
            if (preferences.TimerProfile is null)
                connection.Children.Add(Text("Uložená verze časomíry není podporována. Vyber dostupnou verzi.", palette.Warning));
            portChoice.SelectionChanged += (_, _) =>
            {
                selectedPort = portChoice.SelectedItem as string;
                if (selectedPort is not null)
                {
                    preferences = preferences with { PreferredPort = selectedPort };
                    SavePreferences();
                }
                connect.IsEnabled = !ListenerActive && selectedPort is not null && preferences.TimerProfile is not null;
            };
            var scan = Button(listingPorts ? "Načítám porty…" : "Obnovit porty", () => _ = RefreshPortsAsync(), icon: UiIcon.Refresh);
            scan.IsEnabled = !ListenerActive && !listingPorts;
            var stop = Button(stopping ? "Odpojuji…" : "Odpojit", () => _ = StopListeningAsync(), icon: UiIcon.Stop);
            stop.IsEnabled = ListenerActive && !stopping;
            AddWrapped(buttons, scan);
            AddWrapped(buttons, connect);
            AddWrapped(buttons, stop);
            connection.Children.Add(buttons);
            if (ports.Length == 0 && !listingPorts) connection.Children.Add(Text("Nebyl nalezen žádný sériový port.", palette.Warning));
            if (!listingPorts && selectedPort is null && preferences.PreferredPort is { } preferred)
                connection.Children.Add(CopyText($"Uložený port {preferred} není dostupný.", palette.Warning));
            if (portListError is not null) connection.Children.Add(CopyText(portListError, palette.Error));
            if (session.ConnectionError is not null)
            {
                connection.Children.Add(CopyText(session.ConnectionError, palette.Error));
                connection.Children.Add(Text("Po připojení kabelu obnov seznam portů a začni znovu poslouchat. Časomíra musí odeslat konfiguraci.", palette.Muted));
            }
        }
        stack.Children.Add(Card(palette, connection));
        var device = Stack(12);
        device.Children.Add(Text($"Časomíra {preferences.TimerProfile?.DisplayName ?? "—"}", palette.Text, 19, true));
        device.Children.Add(Text(session.IsSimulation ? "Pouze čtení – hodnoty ze simulované konfigurace." :
            session.Connection == DeviceConnection.Connected ? "Nastavení přijaté z časomíry (pouze čtení)." : "Čeká na konfiguraci z časomíry.", palette.Muted));
        var capabilities = session.IsSimulation ? session.Capabilities : preferences.TimerProfile?.Capabilities;
        if (capabilities?.Preparation == true)
            device.Children.Add(CopyText($"Čas přípravy: {Preparation(session.Configuration)}", palette.Text));
        device.Children.Add(CopyText($"Dráhy: {Mode(session.Configuration?.Mode)}", palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.SwitchingTargets) == true)
            device.Children.Add(CopyText($"Spínací terče: {YesNo(session.SwitchingTargets)}", palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.TargetTime) == true)
        {
            if (session.TargetTimeAnomaly is byte unexpectedTargetTime)
                device.Children.Add(CopyText($"Čas na terči: Neznámé (0x{unexpectedTargetTime:X2})", palette.Warning));
            else
                device.Children.Add(CopyText($"Čas na terči: {YesNo(session.TargetTime)}", palette.Text));
        }
        if (capabilities?.HasSetting(DeviceSetting.TargetLedCount) == true)
            device.Children.Add(CopyText($"Počet LED terče: {session.TargetLedCount?.ToString() ?? "Neznámé"}", palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.FinalTimeFlashes) == true)
            device.Children.Add(CopyText($"Čas konec bliká: {YesNo(session.FinalTimeFlashes)}", palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.InfoDisplay) == true)
            device.Children.Add(CopyText($"Info displej: {session.InfoDisplay switch { InfoDisplayMode.SideAndOverall => capabilities.DisplayLabels is { } displayLabels ? $"Označení {displayLabels.Left}/{displayLabels.Right}, {displayLabels.Overall}" : "Označení včetně výsledku", InfoDisplayMode.SidesOnly => capabilities.DisplayLabels is { } sideLabels ? $"Označení {sideLabels.Left}, {sideLabels.Right}" : "Označení stran", _ => "Neznámé" }}", palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.BottomRowTime) == true)
            device.Children.Add(CopyText($"Čas spodní řádek: {YesNo(session.BottomRowTime)}", palette.Text));
        stack.Children.Add(Card(palette, device));

        var appearance = Stack(12);
        appearance.Children.Add(Text("Aplikace", palette.Text, 19, true));
        appearance.Children.Add(PreferenceToggle("app-light", "Světlý režim", light, value =>
        {
            light = value;
            preferences = preferences with { LightTheme = light };
            SavePreferences();
            palette = new Palette(light);
            if (Application.Current is { } app)
                app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
            BuildShell(preserveScroll: true);
        }));
        appearance.Children.Add(PreferenceToggle("app-diagnostics", "Diagnostika", debug, value =>
        {
            debug = value;
            preferences = preferences with { DiagnosticsEnabled = debug };
            SavePreferences();
            BuildShell(preserveScroll: true);
        }));
        appearance.Children.Add(PreferenceToggle("app-attempt-label", "Označení týmu / pokusu v přehledu", preferences.ShowAttemptLabel, value =>
        {
            preferences = preferences with { ShowAttemptLabel = value };
            if (!value)
            {
                liveSession.SetNextAttemptLabel(null);
                demoSession.SetNextAttemptLabel(null);
            }
            SavePreferences();
            Refresh();
        }));
        if (preferenceError is not null)
            appearance.Children.Add(CopyText("Nastavení aplikace nelze načíst nebo uložit: " + preferenceError, palette.Warning));
        stack.Children.Add(Card(palette, appearance));
        var about = Stack(8);
        about.Children.Add(Text("O aplikaci", palette.Text, 19, true));
        string informationalVersion = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(MainWindow).Assembly.GetName().Version?.ToString() ?? "Neznámá";
        string[] versionParts = informationalVersion.Split('+', 2);
        about.Children.Add(CopyText($"FireTime  {versionParts[0]}", palette.Text, 21, true));
        if (versionParts.Length > 1)
            about.Children.Add(CopyText("Sestavení: " + versionParts[1], palette.Muted, 12));
        about.Children.Add(Text("Aplikace pro hasičský sport", palette.Text));
        about.Children.Add(CopyText($"Platforma: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})", palette.Muted));
        about.Children.Add(CopyText($"Runtime: {RuntimeInformation.FrameworkDescription}", palette.Muted));
        about.Children.Add(CopyText("Copyright © 2026 Patrik Horák", palette.Muted));
        about.Children.Add(CopyText("Licence: GPL-3.0-only", palette.Muted));
        about.Children.Add(new HyperlinkButton
        {
            Content = "https://github.com/pataho/FireTime",
            NavigateUri = new Uri("https://github.com/pataho/FireTime"),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left
        });
        AddUpdateControls(about, informationalVersion);
        stack.Children.Add(Card(palette, about));
    }

    private void SwitchSession(TimingSession next)
    {
        if (session == next || ListenerActive) return;
        if (session.IsSimulation) ResetDemo();
        session.Changed -= RefreshOnSessionChanged;
        session = next;
        viewedArchiveId = null;
        historyActionMessage = null;
        session.Changed += RefreshOnSessionChanged;
        foreach (var display in displays) display.SetSession(next);
        BuildShell();
    }

    private async Task RefreshPortsAsync()
    {
        if (listingPorts || ListenerActive || closing) return;
        listingPorts = true;
        if (page is "Nastavení" or "Přehled") Refresh();
        try
        {
            ports = await Task.Run(SerialTimingListener.ListPorts);
            var portComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            selectedPort = ports.FirstOrDefault(port => string.Equals(port, preferences.PreferredPort, portComparison));
            portListError = null;
        }
        catch (Exception ex) { portListError = "Nelze načíst porty: " + ex.Message; }
        finally
        {
            listingPorts = false;
            if (!closing && (page is "Nastavení" or "Přehled")) Refresh();
        }
    }

    private async Task StartPreferredPortAsync()
    {
        if (session.IsSimulation || ListenerActive || listingPorts || closing ||
            preferences.PreferredPort is not string preferred) return;
        await RefreshPortsAsync();
        if (closing || session.IsSimulation || ListenerActive) return;
        if (portListError is not null || selectedPort is null)
        {
            portListError ??= $"Uložený port {preferred} není dostupný.";
            Refresh();
            return;
        }
        StartListening();
    }

    private void SavePreferences()
    {
        preferenceError = preferenceStore.TrySave(preferences, out var error) ? null : error;
    }

    private void StartListening()
    {
        if (session.IsSimulation || ListenerActive || selectedPort is null || closing ||
            preferences.TimerProfile is not { } profile) return;
        listenerCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        listenerCancellation = cancellation;
        int generation = ++listenerGeneration;
        string port = selectedPort;
        liveSession.BeginConnection(profile);
        void Post(Action action) => Dispatcher.UIThread.Post(() =>
        {
            if (!closing && generation == listenerGeneration) action();
        });
        listenerTask = SerialTimingListener.ListenAsync(profile, port,
            () => Post(liveSession.PortOpened),
            frames => Post(() => liveSession.Receive(frames)),
            error => Post(() => liveSession.Disconnect("Připojení selhalo. Zkontroluj port, kabel a oprávnění. " + error.Message)),
            cancellation.Token);
        _ = ObserveListenerAsync(listenerTask, generation);
        Refresh();
    }

    private async Task ObserveListenerAsync(Task worker, int generation)
    {
        try { await worker; }
        catch (Exception)
        {
            if (!closing && generation == listenerGeneration)
                liveSession.Disconnect("Poslech časomíry byl neočekávaně ukončen.");
        }
        if (!closing && generation == listenerGeneration) RefreshOnSessionChanged();
    }

    private async Task StopListeningAsync()
    {
        if (stopping) return;
        stopping = true;
        listenerGeneration++;
        listenerCancellation?.Cancel();
        liveSession.Disconnect();
        if (listenerTask is { } worker)
            try { await worker; } catch (Exception) { /* Observed by the listener; teardown must finish. */ }
        listenerTask = null;
        listenerCancellation?.Dispose();
        listenerCancellation = null;
        stopping = false;
        if (!closing) Refresh();
    }

    private void Diagnostics(StackPanel stack)
    {
        stack.Children.Add(Text(session.IsSimulation ? "Technický protokol simulace (nejvýše 500)." : "Technický protokol přijatých zpráv (nejvýše 500). Pouze příjem.", palette.Muted));
        var export = Button("Exportovat diagnostiku", () => _ = SaveExportAsync(
            SessionExports.DiagnosticsText(session.Events, session.IsSimulation), "txt",
            $"FireTime-diagnostika-{(session.IsSimulation ? "simulace-" : "")}{DateTime.Now:yyyyMMdd-HHmmss}",
            "Diagnostika TXT", "Diagnostika"), icon: UiIcon.Download);
        export.IsEnabled = session.Events.Count > 0 && !exporting;
        stack.Children.Add(export);
        stack.Children.Add(Text("Soubor obsahuje přijatá HEX data. Před sdílením jej zkontroluj.", palette.Muted));
        ExportStatus(stack, "Diagnostika");
        if (session.TargetTimeAnomaly is byte unexpectedTargetTime)
            stack.Children.Add(CopyText($"Nestandardní hodnota nastavení času na terči (0x{unexpectedTargetTime:X2}). Ostatní nastavení a měření zůstávají dostupné.", palette.Warning));
        AddDiagnosticCopyHint(stack);
        // A single read-only text surface allows selecting even several messages.
        string log = string.Join("\n\n", session.Events.Reverse()
            .Select(entry => $"{entry.Timestamp:HH:mm:ss.fff}   {entry.Description}\n{entry.Hex}"));
        if (log.Length == 0)
            stack.Children.Add(Card(palette, Text("Zatím žádné přijaté zprávy.", palette.Muted)));
        else
        {
            var logText = CopyText(log, palette.Text, 14);
            logText.FontFamily = new Avalonia.Media.FontFamily("monospace");
            TrackDiagnosticSelection(logText);
            stack.Children.Add(Card(palette, logText, 12));
        }
    }
}

