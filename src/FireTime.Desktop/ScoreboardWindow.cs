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
    private readonly StackPanel preparationPanel, resultPanel;
    private static readonly IBrush FinishedBrush = new SolidColorBrush(Color.Parse("#68F2A7"));
    private static readonly IBrush EstimateBrush = new SolidColorBrush(Color.Parse("#9BC7FF"));
    private static readonly IBrush StartBrush = new SolidColorBrush(Color.Parse("#FFCE45"));
    private readonly TextBlock? left, right;
    private readonly Border? leftCard, rightCard;
    private static readonly IBrush ResultBackground = new SolidColorBrush(Color.Parse("#12663D"));
    private WindowState previous = WindowState.Normal;

    public ScoreboardWindow(TimingSession session, DisplayKind kind)
    {
        this.session = session;
        Title = kind switch { DisplayKind.Left => "FireTime — LP", DisplayKind.Right => "FireTime — PP", _ => "FireTime — LP + PP" };
        Icon = Branding.CreateWindowIcon();
        Width = 850; Height = 480; MinWidth = 320; MinHeight = 220;
        Background = Brushes.Black;
        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        var canvas = new StackPanel { Width = 1000, Spacing = 28, Margin = new Thickness(24) };
        sourceLabel = Text("", Brushes.Orange, 29, true);
        sourceLabel.TextAlignment = TextAlignment.Center;
        canvas.Children.Add(sourceLabel);
        phase = Text("", Brushes.White, 38, true);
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
            leftCard = Line("LEVÝ PROUD", left);
            resultPanel.Children.Add(leftCard);
        }
        if (kind != DisplayKind.Left)
        {
            right = Digits();
            rightCard = Line("PRAVÝ PROUD", right);
            resultPanel.Children.Add(rightCard);
        }
        var view = new Viewbox { Child = canvas, Stretch = Stretch.Uniform };
        root.Children.Add(view);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 12, Margin = new Thickness(10) };
        controls.Children.Add(Button("Celá obrazovka / F11", ToggleFullscreen));
        controls.Children.Add(Button("Zavřít", Close));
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
        Refresh();
    }

    private static TextBlock Digits() => new()
    {
        Foreground = FinishedBrush,
        FontSize = 154, FontWeight = FontWeight.Bold,
        FontFamily = new FontFamily("monospace"),
        TextAlignment = TextAlignment.Center,
        TextWrapping = TextWrapping.NoWrap
    };

    private static Border Line(string label, TextBlock value)
    {
        var group = Stack(0);
        var caption = Text(label, Brushes.White, 30, true);
        caption.TextAlignment = TextAlignment.Center;
        group.Children.Add(caption);
        group.Children.Add(value);
        return new Border { Child = group, CornerRadius = new CornerRadius(14), Padding = new Thickness(10), Background = Brushes.Black };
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
        sourceLabel.Text = session.IsSimulation ? "FIRETIME   /   SIMULACE" : "FIRETIME";
        sourceLabel.Foreground = session.IsSimulation ? Brushes.Orange : Brushes.White;
        bool available = session.IsSimulation || session.Connection == DeviceConnection.Connected;
        bool supported = session.Configuration?.Mode == LaneMode.OneAttack;
        phase.Text = !available ? ConnectionLabel(session) : !supported && session.Phase != AttemptPhase.Preparation
            ? "Režim zatím nepodporovaný" : LivePhase(session.Phase, timing);
        phase.Foreground = timing.StartHighlight ? StartBrush : session.Phase == AttemptPhase.Complete ? FinishedBrush : session.Phase == AttemptPhase.DataError ? Brushes.OrangeRed : Brushes.White;
        bool preparing = available && session.Phase == AttemptPhase.Preparation;
        preparationPanel.IsVisible = preparing;
        resultPanel.IsVisible = available && supported && !preparing;
        countdown.Text = timing.PreparationRemainingSeconds is int seconds ? Countdown(seconds) : "—";
        UpdateDigits(leftCard, left, session.LeftMilliseconds, timing, session.IsResultSide(AttackSide.Left));
        UpdateDigits(rightCard, right, session.RightMilliseconds, timing, session.IsResultSide(AttackSide.Right));
    }

    private static void UpdateDigits(Border? card, TextBlock? digits, int? captured, TimingSnapshot timing, bool isResult)
    {
        if (card is null || digits is null) return;
        card.Background = isResult ? ResultBackground : Brushes.Black;
        digits.Text = DisplayTime(captured, timing);
        digits.Foreground = isResult ? Brushes.White : captured.HasValue ? FinishedBrush : timing.ElapsedMilliseconds.HasValue ? EstimateBrush : Brushes.White;
    }

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen) WindowState = previous;
        else { previous = WindowState; WindowState = WindowState.FullScreen; }
    }
}
