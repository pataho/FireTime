// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FireTime.Core;
using FireTime.Protocol;

namespace FireTime.Desktop;

internal sealed class Palette(bool light)
{
    private static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex));
    public IBrush Background { get; } = Brush(light ? "#F3F6FB" : "#101722");
    public IBrush Surface { get; } = Brush(light ? "#FFFFFF" : "#182332");
    public IBrush Raised { get; } = Brush(light ? "#E9EFF8" : "#202E40");
    public IBrush Border { get; } = Brush(light ? "#D5DFEC" : "#304055");
    public IBrush Text { get; } = Brush(light ? "#182839" : "#F2F6FB");
    public IBrush Muted { get; } = Brush(light ? "#4C6177" : "#A3B4C9");
    public IBrush Accent { get; } = Brush(light ? "#1957BF" : "#7DB6FF");
    public IBrush Good { get; } = Brush(light ? "#147044" : "#68D8A2");
    public IBrush ResultBackground { get; } = Brush(light ? "#C3F0D2" : "#12663D");
    public IBrush ResultBorder { get; } = Brush(light ? "#21854C" : "#69DE9B");
    public IBrush ResultText { get; } = Brush(light ? "#104528" : "#F2FFF6");
    public IBrush Warning { get; } = Brush(light ? "#8F5408" : "#FFCE78");
    public IBrush WarningBackground { get; } = Brush(light ? "#FFE3A5" : "#FFCE78");
    public IBrush WarningBorder { get; } = Brush(light ? "#AB700D" : "#E4A536");
    public IBrush WarningText { get; } = Brush("#30200A");
    public IBrush Error { get; } = Brush(light ? "#BA2937" : "#FF8D99");
}

internal static class Presentation
{
    public static IReadOnlyList<LaneMeasurement> CapturedLanes(CompletedAttempt result) =>
        result.LaneResults ?? [new LaneMeasurement(result.Lane, result.LeftMilliseconds, result.RightMilliseconds, null)];

    public static string Time(int? milliseconds) => milliseconds is int ms
        ? (ms / 1000m).ToString("0.000", L.Current.Culture)
        : "—";

    public static string Estimate(int milliseconds) => Math.Min(milliseconds / 1000m, 999.99m).ToString("0.00", L.Current.Culture);

    public static string Countdown(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    public static string DisplayTime(int? captured, TimingSnapshot timing) => captured.HasValue
        ? Time(captured) : timing.ElapsedMilliseconds is int ms ? Estimate(ms) : "—";

    public static string TimeSource(int? captured, TimingSnapshot timing, bool simulation) => captured.HasValue
        ? (simulation ? L.T("Čas z časomíry (simulace)") : L.T("Čas z časomíry")) : timing.ElapsedMilliseconds.HasValue ? L.T("Průběžný čas") : L.T("sekundy");

    public static string LivePhase(AttemptPhase phase, TimingSnapshot timing) =>
        timing.StartHighlight ? "START!" : Phase(phase);

    public static string Phase(AttemptPhase phase) => phase switch
    {
        AttemptPhase.Preparation => L.T("Příprava probíhá"),
        AttemptPhase.Running => L.T("Měření probíhá"),
        AttemptPhase.Complete => L.T("Pokus dokončen"),
        AttemptPhase.Recall => L.T("Poslední časy – paměť"),
        AttemptPhase.DataError => L.T("Chyba dat měření – čeká na reset nebo start"),
        AttemptPhase.Unknown => L.T("Čeká na reset nebo start"),
        _ => L.T("Připraveno")
    };

    public static string ConnectionLabel(TimingSession session) => session.Connection switch
    {
        DeviceConnection.Opening => L.T("Otevírání portu"),
        DeviceConnection.WaitingForConfiguration => L.T("Poslouchám – čekám na časomíru"),
        DeviceConnection.Connected => L.T("Časomíra synchronizována"),
        DeviceConnection.Faulted => L.T("Chyba připojení"),
        _ => L.T("Časomíra nepřipojena")
    };

    public static string ConnectionHint(TimingSession session) => session.Connection switch
    {
        DeviceConnection.Opening => L.T("Otevírám sériový port."),
        DeviceConnection.WaitingForConfiguration => session.DeviceProfile.Id == TimingDeviceProfiles.Lv470Id
            ? L.T("Port je otevřený. V klidu otevři a opusť nastavení časomíry, není nutné nic měnit.")
            : L.T("Port je otevřený. Zapni časomíru; pokud už běží, vypni ji a znovu zapni v klidu."),
        DeviceConnection.Connected => L.T("Konfigurace byla přijata. Aplikace pouze poslouchá; samotné ticho neznamená odpojení."),
        DeviceConnection.Faulted => L.T("Zkontroluj kabel, oprávnění a jestli port nepoužívá jiný program."),
        _ => L.T("Nejdřív vyber port a začni poslouchat. Potom zapni časomíru.")
    };

    public static string Mode(LaneMode? mode) => mode switch
    {
        LaneMode.OneLane => L.T("Jedna dráha"), LaneMode.TwoLanes => L.T("Dvě dráhy"),
        LaneMode.ThreeLanes => L.T("Tři dráhy"), LaneMode.FourLanes => L.T("Čtyři dráhy"),
        LaneMode.OneAttack => L.T("Jeden útok"), LaneMode.TwoAttacks => L.T("Dva útoky"), _ => L.T("Neznámý")
    };

    public static string Preparation(TimerConfiguration? config) => config is { } c
        ? $"{c.PreparationSeconds / 60}:{c.PreparationSeconds % 60:00}" : "—";

    public static string YesNo(bool? value) => value switch { true => L.T("Ano"), false => L.T("Ne"), _ => L.T("Neznámé") };
    public static string Target(bool? error) => error switch { true => L.T("Chyba"), false => L.T("Připraven"), _ => L.T("Neznámý") };

    public static TextBlock Text(string text, IBrush color, double size = 14, bool strong = false) => new()
    {
        Text = text, Foreground = color, FontSize = size,
        FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal,
        TextWrapping = TextWrapping.Wrap
    };

    // Read-only, keyboard-accessible data. Do not make decorative labels tab stops.
    public static SelectableTextBlock CopyText(string text, IBrush color, double size = 14, bool strong = false) => new()
    {
        Text = text, Foreground = color, FontSize = size, Focusable = true,
        FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal,
        TextWrapping = TextWrapping.Wrap,
        SelectionBrush = new SolidColorBrush(Color.Parse("#2766B5")),
        SelectionForegroundBrush = Brushes.White
    };

    // Avoid replacing a stable value on every 50 ms timing tick.
    public static void SetDisplayText(TextBlock block, string text)
    {
        if (block.Text != text) block.Text = text;
    }

    public static Border Card(Palette p, Control content, double padding = 20) => new()
    {
        Background = p.Surface, BorderBrush = p.Border, BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(14), Padding = new Thickness(padding), Child = content
    };

    public static Button Button(string label, Action click, bool primary = false, UiIcon icon = UiIcon.None,
        ActionStyle? style = null, bool? lightTheme = null) =>
        ControlDesign.CreateButton(label, click, style ?? (primary ? ActionStyle.Primary : ActionStyle.Secondary), icon, lightTheme);

    public static StackPanel Stack(double spacing = 12) => new() { Spacing = spacing };
    public static WrapPanel Wrap() => new() { Orientation = Orientation.Horizontal };
    public static void AddWrapped(WrapPanel panel, Control control)
    {
        control.Margin = new Thickness(0, 0, 8, 8);
        panel.Children.Add(control);
    }
}
