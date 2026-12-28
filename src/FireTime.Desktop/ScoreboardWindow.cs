using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FireTime.Core;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal enum DisplayKind { Both, Left, Right }

internal sealed class ScoreboardWindow : Window
{
    private readonly DemoSession session;
    private readonly TextBlock phase, countdown;
    private readonly StackPanel preparationPanel, resultPanel;
    private static readonly IBrush FinishedBrush = new SolidColorBrush(Color.Parse("#68F2A7"));
    private static readonly IBrush EstimateBrush = new SolidColorBrush(Color.Parse("#9BC7FF"));
    private static readonly IBrush StartBrush = new SolidColorBrush(Color.Parse("#FFCE45"));
    private readonly TextBlock? left, right;
    private WindowState previous = WindowState.Normal;

    public ScoreboardWindow(DemoSession session, DisplayKind kind)
    {
        this.session = session;
        Title = kind switch { DisplayKind.Left => "FireTime — LP", DisplayKind.Right => "FireTime — PP", _ => "FireTime — LP + PP" };
        Width = 850; Height = 480; MinWidth = 320; MinHeight = 220;
        Background = Brushes.Black;
        var root = new Grid { RowDefinitions = new RowDefinitions("*,Auto") };
        var canvas = new StackPanel { Width = 1000, Spacing = 28, Margin = new Thickness(24) };
        var demo = Text("FIRETIME   /   SIMULACE", Brushes.Orange, 29, true);
        demo.TextAlignment = TextAlignment.Center;
        canvas.Children.Add(demo);
        phase = Text("", Brushes.White, 38, true);
        phase.TextAlignment = TextAlignment.Center;
        canvas.Children.Add(phase);
        preparationPanel = Stack(8);
        countdown = Digits();
        countdown.Foreground = StartBrush;
        preparationPanel.Children.Add(countdown);
        var estimateLabel = Text("Orientační odpočet z PC", Brushes.White, 30, true);
        estimateLabel.TextAlignment = TextAlignment.Center;
        preparationPanel.Children.Add(estimateLabel);
        canvas.Children.Add(preparationPanel);
        resultPanel = Stack(28);
        canvas.Children.Add(resultPanel);
        if (kind != DisplayKind.Right)
        {
            left = Digits();
            resultPanel.Children.Add(Line("LEVÝ PROUD", left));
        }
        if (kind != DisplayKind.Left)
        {
            right = Digits();
            resultPanel.Children.Add(Line("PRAVÝ PROUD", right));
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

    private static Control Line(string label, TextBlock value)
    {
        var group = Stack(0);
        var caption = Text(label, Brushes.White, 30, true);
        caption.TextAlignment = TextAlignment.Center;
        group.Children.Add(caption);
        group.Children.Add(value);
        return group;
    }

    private void Refresh()
    {
        RefreshTiming(session.GetTimingSnapshot());
    }

    internal void RefreshTiming(TimingSnapshot timing)
    {
        phase.Text = LivePhase(session.Phase, timing);
        phase.Foreground = timing.StartHighlight ? StartBrush : session.Phase == AttemptPhase.Complete ? FinishedBrush : Brushes.White;
        bool preparing = session.Phase == AttemptPhase.Preparation;
        preparationPanel.IsVisible = preparing;
        resultPanel.IsVisible = !preparing;
        countdown.Text = timing.PreparationRemainingSeconds is int seconds ? Countdown(seconds) : "—";
        UpdateDigits(left, session.LeftMilliseconds, timing);
        UpdateDigits(right, session.RightMilliseconds, timing);
    }

    private static void UpdateDigits(TextBlock? digits, int? captured, TimingSnapshot timing)
    {
        if (digits is null) return;
        digits.Text = DisplayTime(captured, timing);
        digits.Foreground = captured.HasValue ? FinishedBrush : timing.ElapsedMilliseconds.HasValue ? EstimateBrush : Brushes.White;
    }

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen) WindowState = previous;
        else { previous = WindowState; WindowState = WindowState.FullScreen; }
    }
}
