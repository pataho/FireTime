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
    private readonly TextBlock phase;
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
        if (kind != DisplayKind.Right)
        {
            left = Digits();
            canvas.Children.Add(Line("LEVÝ PROUD", left));
        }
        if (kind != DisplayKind.Left)
        {
            right = Digits();
            canvas.Children.Add(Line("PRAVÝ PROUD", right));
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
        Foreground = new SolidColorBrush(Color.Parse("#68F2A7")),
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
        phase.Text = Phase(session.Phase);
        if (left is not null) left.Text = Time(session.LeftMilliseconds);
        if (right is not null) right.Text = Time(session.RightMilliseconds);
    }

    private void ToggleFullscreen()
    {
        if (WindowState == WindowState.FullScreen) WindowState = previous;
        else { previous = WindowState; WindowState = WindowState.FullScreen; }
    }
}
