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
    private static readonly CultureInfo Czech = CultureInfo.GetCultureInfo("cs-CZ");
    public static string Time(int? milliseconds) => milliseconds is int ms
        ? (ms / 1000m).ToString("0.000", Czech)
        : "—";

    public static string Estimate(int milliseconds) => (milliseconds / 1000m).ToString("0.00", Czech);

    public static string Countdown(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    public static string DisplayTime(int? captured, TimingSnapshot timing) => captured.HasValue
        ? Time(captured) : timing.ElapsedMilliseconds is int ms ? Estimate(ms) : "—";

    public static string TimeSource(int? captured, TimingSnapshot timing, bool simulation) => captured.HasValue
        ? (simulation ? "Čas z časomíry (simulace)" : "Čas z časomíry") : timing.ElapsedMilliseconds.HasValue ? "Průběžný čas" : "sekundy";

    public static string LivePhase(AttemptPhase phase, TimingSnapshot timing) =>
        timing.StartHighlight ? "START!" : Phase(phase);

    public static string Phase(AttemptPhase phase) => phase switch
    {
        AttemptPhase.Preparation => "Příprava probíhá",
        AttemptPhase.Running => "Měření probíhá",
        AttemptPhase.Complete => "Pokus dokončen",
        AttemptPhase.Recall => "Poslední časy – paměť",
        AttemptPhase.DataError => "Chyba dat měření – čeká na reset nebo start",
        AttemptPhase.Unknown => "Čeká na reset nebo start",
        _ => "Připraveno"
    };

    public static string ConnectionLabel(TimingSession session) => session.Connection switch
    {
        DeviceConnection.Opening => "Otevírání portu",
        DeviceConnection.WaitingForConfiguration => "Poslouchám – čekám na časomíru",
        DeviceConnection.Connected => "Časomíra synchronizována",
        DeviceConnection.Faulted => "Chyba připojení",
        _ => "Časomíra nepřipojena"
    };

    public static string ConnectionHint(TimingSession session) => session.Connection switch
    {
        DeviceConnection.Opening => "Otevírám sériový port.",
        DeviceConnection.WaitingForConfiguration => "Port je otevřený. Zapni časomíru; pokud už běží, vypni ji a znovu zapni v klidu.",
        DeviceConnection.Connected => "Konfigurace byla přijata. Aplikace pouze poslouchá; samotné ticho neznamená odpojení.",
        DeviceConnection.Faulted => "Zkontroluj kabel, oprávnění a jestli port nepoužívá jiný program.",
        _ => "Nejdřív vyber port a začni poslouchat. Potom zapni časomíru."
    };

    public static string Mode(LaneMode? mode) => mode switch
    {
        LaneMode.OneLane => "Jedna dráha", LaneMode.TwoLanes => "Dvě dráhy",
        LaneMode.ThreeLanes => "Tři dráhy", LaneMode.FourLanes => "Čtyři dráhy",
        LaneMode.OneAttack => "Jeden útok", LaneMode.TwoAttacks => "Dva útoky", _ => "Neznámý"
    };

    public static string Preparation(TimerConfiguration? config) => config is { } c
        ? $"{c.PreparationSeconds / 60}:{c.PreparationSeconds % 60:00}" : "—";

    public static string YesNo(bool? value) => value switch { true => "Ano", false => "Ne", _ => "Neznámé" };
    public static string Target(bool? error) => error switch { true => "Chyba", false => "Připraven", _ => "Neznámý" };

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

    public static Button Button(string label, Action click, bool primary = false)
    {
        var button = new Button { Content = label, Padding = new Thickness(14, 9), MinHeight = 38 };
        if (primary) button.Classes.Add("accent");
        button.Click += (_, _) => click();
        return button;
    }

    public static StackPanel Stack(double spacing = 12) => new() { Spacing = spacing };
    public static WrapPanel Wrap() => new() { Orientation = Orientation.Horizontal };
    public static void AddWrapped(WrapPanel panel, Control control)
    {
        control.Margin = new Thickness(0, 0, 8, 8);
        panel.Children.Add(control);
    }
}
