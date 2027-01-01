// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FireTime.Core;
using FireTime.Protocol;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal enum DisplayKind { Both, Left, Right }

internal sealed class ScoreboardWindow : Window
{
    private TimingSession session;
    private readonly TextBlock sourceLabel;
    private readonly TextBlock phase, countdown;
    private readonly StackPanel preparationPanel, resultPanel, canvas, controls;
    private readonly TextBlock? leftCaption, rightCaption;
    private readonly StackPanel multiPanel;
    private readonly (TextBlock Caption, TextBlock Digits, Border Card)[] multiRows;
    private readonly int? fixedLane;
    private ScoreboardPreferences options;
    private bool optionsApplied;
    public DisplayKind Kind { get; }
    internal int? FixedLane => fixedLane;
    private static readonly IBrush FinishedBrush = new SolidColorBrush(Color.Parse("#68F2A7"));
    private static readonly IBrush EstimateBrush = new SolidColorBrush(Color.Parse("#9BC7FF"));
    private static readonly IBrush StartBrush = new SolidColorBrush(Color.Parse("#FFCE45"));
    private readonly TextBlock? left, right;
    private readonly Border? leftCard, rightCard;
    private static readonly IBrush ResultBackground = new SolidColorBrush(Color.Parse("#12663D"));
    private WindowState previous = WindowState.Normal;

    public ScoreboardWindow(TimingSession session, DisplayKind kind, ScoreboardPreferences options, int? lane = null)
    {
        this.session = session;
        this.options = options;
        Kind = kind;
        fixedLane = lane;
        Title = kind switch { DisplayKind.Left => L.T("FireTime — LP"), DisplayKind.Right => L.T("FireTime — PP"), _ => L.T("FireTime — LP + PP") };
        if (lane.HasValue) Title = L.F($"FireTime — Dráha {lane}");
        Icon = Branding.CreateWindowIcon();
        Width = 850; Height = 480; MinWidth = 320; MinHeight = 220;
        Background = Brushes.Black;
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        canvas = new StackPanel { Width = 1000, Spacing = 28, Margin = new Thickness(24) };
        sourceLabel = Text("", Brushes.Orange, 29, true);
        sourceLabel.TextAlignment = TextAlignment.Center;
        canvas.Children.Add(sourceLabel);
        phase = CopyText("", Brushes.White, 38, true);
        phase.TextAlignment = TextAlignment.Center;
        canvas.Children.Add(phase);
        preparationPanel = Stack(8);
        countdown = Digits();
        countdown.Foreground = StartBrush;
        preparationPanel.Children.Add(countdown);
        canvas.Children.Add(preparationPanel);
        resultPanel = Stack(28);
        canvas.Children.Add(resultPanel);
        if (kind != DisplayKind.Right)
        {
            left = Digits();
            leftCard = Line(L.T("LEVÝ PROUD"), left, out leftCaption);
            resultPanel.Children.Add(leftCard);
        }
        if (kind != DisplayKind.Left)
        {
            right = Digits();
            rightCard = Line(L.T("PRAVÝ PROUD"), right, out rightCaption);
            resultPanel.Children.Add(rightCard);
        }
        multiPanel = Stack(12);
        multiRows = new (TextBlock, TextBlock, Border)[5];
        for (int i = 0; i < multiRows.Length; i++)
        {
            var digits = Digits();
            digits.FontSize = 100;
            var card = Line("", digits, out var caption);
            multiRows[i] = (caption, digits, card);
            multiPanel.Children.Add(card);
        }
        canvas.Children.Add(multiPanel);
        var view = new Viewbox { Child = canvas, Stretch = Stretch.Uniform };
        root.Children.Add(view);
        controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 12, Margin = new Thickness(10) };
        controls.Children.Add(Button(L.T("Celá obrazovka / F11"), ToggleFullscreen, icon: UiIcon.Fullscreen, lightTheme: false));
        controls.Children.Add(Button(L.T("Zavřít"), Close, icon: UiIcon.Close, lightTheme: false));
        Grid.SetRow(controls, 1);
        root.Children.Add(controls);
        Content = root;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F11) { ToggleFullscreen(); e.Handled = true; }
            else if (e.Key == Key.Escape && WindowState == WindowState.FullScreen) { ToggleFullscreen(); e.Handled = true; }
        };
        session.Changed += Refresh;
        Closed += (_, _) => session.Changed -= Refresh;
        ApplyOptions(options);
    }

    private static TextBlock Digits() => new SelectableTextBlock
    {
        Foreground = FinishedBrush,
        FontSize = 154, FontWeight = FontWeight.Bold,
        FontFamily = new FontFamily("monospace"),
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.NoWrap, Focusable = true,
        SelectionBrush = new SolidColorBrush(Color.Parse("#2766B5")),
        SelectionForegroundBrush = Brushes.White
    };

    private static Border Line(string label, TextBlock value, out TextBlock caption)
    {
        var group = Stack(0);
        caption = Text(label, Brushes.White, 30, true);
        caption.TextAlignment = TextAlignment.Center;
        group.Children.Add(caption);
        group.Children.Add(value);
        return new Border { Child = group, CornerRadius = new CornerRadius(14), Padding = new Thickness(10), Background = Brushes.Black };
    }

    internal void ApplyOptions(ScoreboardPreferences next)
    {
        if (optionsApplied && options == next) return;
        optionsApplied = true;
        options = next;
        bool horizontal = Kind == DisplayKind.Both && options.SideBySide;
        canvas.Width = horizontal ? 1700 : 1000;
        resultPanel.Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical;
        resultPanel.HorizontalAlignment = horizontal ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        if (leftCard is not null) leftCard.Width = horizontal ? 800 : double.NaN;
        if (rightCard is not null) rightCard.Width = horizontal ? 800 : double.NaN;
        if (leftCaption is not null) leftCaption.IsVisible = options.ShowLabels;
        if (rightCaption is not null) rightCaption.IsVisible = options.ShowLabels;
        Refresh();
    }

    private void Refresh()
    {
        RefreshTiming(session.GetTimingSnapshot());
    }

    internal void SetSession(TimingSession next)
    {
        session.Changed -= Refresh;
        session = next;
        session.Changed += Refresh;
        Refresh();
    }

    internal void RefreshTiming(TimingSnapshot timing)
    {
        sourceLabel.Text = session.IsSimulation ? L.T("FIRETIME   /   SIMULACE") : "FIRETIME";
        sourceLabel.Foreground = session.IsSimulation ? Brushes.Orange : Brushes.White;
        sourceLabel.IsVisible = session.IsSimulation || options.ShowBrand;
        controls.IsVisible = !options.HideFullscreenControls || WindowState != WindowState.FullScreen;
        bool available = session.IsSimulation || session.Connection == DeviceConnection.Connected;
        var retained = session.DisconnectedResult;
        var mode = retained is null ? session.MeasurementMode : TimingModes.Find(retained.Mode);
        Title = fixedLane is int laneTitle ? L.F($"FireTime — Dráha {laneTitle}") :
            mode is { SelectLaneOnFirstResult: false } && Kind == DisplayKind.Both ? L.T("FireTime — Všechny dráhy") :
            Kind switch { DisplayKind.Left => L.T("FireTime — LP"), DisplayKind.Right => L.T("FireTime — PP"), _ => L.T("FireTime — LP + PP") };
        int relayCount = mode?.RelayLaneCount ?? 0;
        bool multi = mode is { SelectLaneOnFirstResult: false };
        bool oneAttack = mode?.SelectLaneOnFirstResult == true && fixedLane is null;
        bool supported = oneAttack || (multi && Kind == DisplayKind.Both &&
            (fixedLane is null || mode!.ContainsLane(fixedLane.Value)));
        if (retained is not null && supported)
        {
            SetDisplayText(phase, L.T("Poslední dokončený výsledek – časomíra odpojena"));
            phase.IsVisible = true;
            phase.Foreground = StartBrush;
            preparationPanel.IsVisible = false;
            resultPanel.IsVisible = oneAttack;
            multiPanel.IsVisible = multi;
            if (oneAttack)
            {
                if (leftCaption is not null) SetDisplayText(leftCaption, L.T("LEVÝ PROUD"));
                if (rightCaption is not null) SetDisplayText(rightCaption, L.T("PRAVÝ PROUD"));
                UpdateDigits(leftCard, left, retained.LeftMilliseconds, default, retained.LeftMilliseconds == retained.ResultMilliseconds);
                UpdateDigits(rightCard, right, retained.RightMilliseconds, default, retained.RightMilliseconds == retained.ResultMilliseconds);
            }
            else
                RefreshRetainedMulti(retained);
            return;
        }
        SetDisplayText(phase, !available ? ConnectionLabel(session) : !supported && session.Phase != AttemptPhase.Preparation
            ? L.T("Displej není určen pro tento režim") : LivePhase(session.Phase, timing));
        phase.IsVisible = options.ShowPhase || !available || !supported || timing.StartHighlight ||
            session.Phase is AttemptPhase.Unknown or AttemptPhase.Preparation or AttemptPhase.DataError or AttemptPhase.Recall;
        phase.Foreground = timing.StartHighlight ? StartBrush : session.Phase == AttemptPhase.Complete ? FinishedBrush : session.Phase == AttemptPhase.DataError ? Brushes.OrangeRed : Brushes.White;
        bool preparing = available && session.Phase == AttemptPhase.Preparation;
        preparationPanel.IsVisible = preparing;
        resultPanel.IsVisible = available && oneAttack && !preparing;
        multiPanel.IsVisible = available && supported && multi && !preparing;
        if (multiPanel.IsVisible) RefreshMulti(timing, relayCount);
        SetDisplayText(countdown, timing.PreparationRemainingSeconds is int seconds ? Countdown(seconds) : "—");
        if (leftCaption is not null)
            SetDisplayText(leftCaption, (options.FollowTimerLabels ? session.ExternalDisplayLabel(AttackSide.Left) : null) ?? L.T("LEVÝ PROUD"));
        if (rightCaption is not null)
            SetDisplayText(rightCaption, (options.FollowTimerLabels ? session.ExternalDisplayLabel(AttackSide.Right) : null) ?? L.T("PRAVÝ PROUD"));
        UpdateDigits(leftCard, left, session.LeftMilliseconds, timing, session.IsResultSide(AttackSide.Left));
        UpdateDigits(rightCard, right, session.RightMilliseconds, timing, session.IsResultSide(AttackSide.Right));
    }

    private void RefreshRetainedMulti(CompletedAttempt retained)
    {
        var rows = new List<(string Caption, int? Time, bool Highlight)>();
        foreach (var lane in CapturedLanes(retained)
            .Where(lane => fixedLane is null || lane.Lane == fixedLane)
            .OrderBy(lane => lane.RelayMilliseconds ?? lane.Lane).ThenBy(lane => lane.Lane))
        {
            if (lane.RelayMilliseconds is int captured)
                rows.Add((L.F($"DRÁHA {lane.Lane}"), captured, true));
            else
            {
                rows.Add((L.F($"DRÁHA {lane.Lane} – LP"), lane.LeftMilliseconds, lane.LeftMilliseconds == lane.ResultMilliseconds));
                rows.Add((L.F($"DRÁHA {lane.Lane} – PP"), lane.RightMilliseconds, lane.RightMilliseconds == lane.ResultMilliseconds));
            }
        }
        for (int i = 0; i < multiRows.Length; i++)
        {
            var row = multiRows[i];
            row.Card.IsVisible = i < rows.Count;
            if (i >= rows.Count) continue;
            var value = rows[i];
            row.Caption.IsVisible = options.ShowLabels || fixedLane is null;
            SetDisplayText(row.Caption, value.Caption);
            UpdateDigits(row.Card, row.Digits, value.Time, default, value.Highlight);
        }
    }

    private void RefreshMulti(TimingSnapshot timing, int relayCount)
    {
        var rows = new List<(string Caption, int? Time, TimingSnapshot Timing, bool Highlight)>();
        if (relayCount > 0)
        {
            if (fixedLane is int lane)
            {
                var captured = session.GetLaneMeasurement(lane).RelayMilliseconds;
                rows.Add((L.F($"DRÁHA {lane}"), captured, timing, session.IsRelayResult(lane)));
            }
            else
            {
                if (session.Phase == AttemptPhase.Running)
                    rows.Add((L.T("PRŮBĚŽNÝ ČAS"), null, timing, false));
                foreach (var result in session.LaneMeasurements.Where(lane => lane.RelayMilliseconds.HasValue)
                    .OrderBy(lane => lane.RelayMilliseconds).ThenBy(lane => lane.Lane))
                    rows.Add((L.F($"DRÁHA {result.Lane}"), result.RelayMilliseconds, default, session.IsRelayResult(result.Lane)));
                if (rows.Count == 0) rows.Add((L.T("ČAS"), null, default, false));
            }
        }
        else
        {
            foreach (int lane in fixedLane is int selected ? new[] { selected } : Enumerable.Range(1, session.MeasurementMode!.LaneCount).ToArray())
            {
                var result = session.GetLaneMeasurement(lane);
                rows.Add((L.F($"DRÁHA {lane} – LP"), result.LeftMilliseconds, timing, session.IsMultiAttackResultSide(lane, AttackSide.Left)));
                rows.Add((L.F($"DRÁHA {lane} – PP"), result.RightMilliseconds, timing, session.IsMultiAttackResultSide(lane, AttackSide.Right)));
            }
        }
        for (int i = 0; i < multiRows.Length; i++)
        {
            var row = multiRows[i];
            row.Card.IsVisible = i < rows.Count;
            if (i >= rows.Count) continue;
            var value = rows[i];
            row.Caption.IsVisible = options.ShowLabels || fixedLane is null;
            SetDisplayText(row.Caption, value.Caption);
            UpdateDigits(row.Card, row.Digits, value.Time, value.Timing, value.Highlight);
        }
    }

    private static void UpdateDigits(Border? card, TextBlock? digits, int? captured, TimingSnapshot timing, bool isResult)
    {
        if (card is null || digits is null) return;
        card.Background = isResult ? ResultBackground : Brushes.Black;
        SetDisplayText(digits, DisplayTime(captured, timing));
        digits.Foreground = isResult ? Brushes.White : captured.HasValue ? FinishedBrush : timing.ElapsedMilliseconds.HasValue ? EstimateBrush : Brushes.White;
    }

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen) WindowState = previous;
        else { previous = WindowState; WindowState = WindowState.FullScreen; }
    }
}


