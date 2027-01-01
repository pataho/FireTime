// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace FireTime.Desktop;

internal enum ActionStyle { Secondary, Primary, Quiet, Danger, Navigation, SelectedNavigation, Segment, SelectedSegment }
internal enum UiIcon { None, Dashboard, Trophy, Monitor, Settings, Terminal, Refresh, Download, Trash, Plus, Play, Plug, Stop, Close, Fullscreen, Warning, Check, Edit, ChevronLeft, ChevronRight }

internal static class ControlDesign
{
    private static IBrush Brush(string color) => new SolidColorBrush(Color.Parse(color));

    // Small original outline geometries, drawn in a 24 x 24 coordinate space.
    // Filled path strokes keep the icons independent of installed fonts.
    internal static PathIcon Icon(UiIcon icon) => new()
    {
        Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center,
        IsHitTestVisible = false,
        Data = Geometry.Parse(icon switch
        {
            UiIcon.Dashboard => "M2,2 H11 V11 H2 Z M4,4 V9 H9 V4 Z M13,2 H22 V11 H13 Z M15,4 V9 H20 V4 Z M2,13 H11 V22 H2 Z M4,15 V20 H9 V15 Z M13,13 H22 V22 H13 Z M15,15 V20 H20 V15 Z",
            UiIcon.Trophy => "M6,2 H18 V4 H22 V8 Q22,13 16,13 Q15,15 13,16 V20 H17 V22 H7 V20 H11 V16 Q9,15 8,13 Q2,13 2,8 V4 H6 Z M8,4 V9 Q8,14 12,14 Q16,14 16,9 V4 Z M4,6 V8 Q4,10 7,11 L6,6 Z M18,6 L17,11 Q20,10 20,8 V6 Z",
            UiIcon.Monitor => "M2,3 H22 V17 H13 V20 H18 V22 H6 V20 H11 V17 H2 Z M4,5 V15 H20 V5 Z",
            UiIcon.Settings => "M10,1 H14 L15,4 L18,5 L21,4 L23,8 L21,11 V13 L23,16 L21,20 L18,19 L15,20 L14,23 H10 L9,20 L6,19 L3,20 L1,16 L3,13 V11 L1,8 L3,4 L6,5 L9,4 Z M11,3 L10,6 L6,8 L4,7 L3,8 L5,11 V13 L3,16 L4,17 L6,16 L10,18 L11,21 H13 L14,18 L18,16 L20,17 L21,16 L19,13 V11 L21,8 L20,7 L18,8 L14,6 L13,3 Z M12,8 A4,4 0 1 1 12,16 A4,4 0 1 1 12,8 Z M12,10 A2,2 0 1 0 12,14 A2,2 0 1 0 12,10 Z",
            UiIcon.Terminal => "M2,3 H22 V21 H2 Z M4,5 V19 H20 V5 Z M6,8 L10,12 L6,16 L5,14 L7,12 L5,10 Z M12,14 H18 V16 H12 Z",
            UiIcon.Refresh => "M20,3 V10 H13 V8 H17 Q15,4 10,5 Q4,6 4,12 Q4,18 10,19 Q16,20 19,14 H21 Q18,23 10,21 Q2,20 2,12 Q2,3 11,3 Q16,3 18,6 V3 Z",
            UiIcon.Download => "M11,2 H13 V12 L17,8 L19,10 L12,17 L5,10 L7,8 L11,12 Z M3,17 H5 V20 H19 V17 H21 V22 H3 Z",
            UiIcon.Trash => "M8,2 H16 L17,5 H22 V7 H2 V5 H7 Z M5,9 H7 L8,20 H16 L17,9 H19 L18,22 H6 Z M10,9 H12 V18 H10 Z M13,9 H15 V18 H13 Z",
            UiIcon.Plus => "M11,3 H13 V11 H21 V13 H13 V21 H11 V13 H3 V11 H11 Z",
            UiIcon.Play => "M6,3 L21,12 L6,21 Z M8,7 V17 L17,12 Z",
            UiIcon.Plug => "M7,2 H9 V7 H15 V2 H17 V7 H20 V9 H18 V12 Q18,17 13,18 V22 H11 V18 Q6,17 6,12 V9 H4 V7 H7 Z M8,9 V12 Q8,16 12,16 Q16,16 16,12 V9 Z",
            UiIcon.Stop => "M4,4 H20 V20 H4 Z M6,6 V18 H18 V6 Z",
            UiIcon.Close => "M5,3 L12,10 L19,3 L21,5 L14,12 L21,19 L19,21 L12,14 L5,21 L3,19 L10,12 L3,5 Z",
            UiIcon.Fullscreen => "M3,3 H10 V5 H5 V10 H3 Z M14,3 H21 V10 H19 V5 H14 Z M3,14 H5 V19 H10 V21 H3 Z M19,14 H21 V21 H14 V19 H19 Z",
            UiIcon.Warning => "M12,2 L23,22 H1 Z M12,6 L4,20 H20 Z M11,10 H13 V15 H11 Z M11,17 H13 V19 H11 Z",
            UiIcon.Check => "M3,12 L5,10 L9,14 L19,4 L21,6 L9,18 Z",
            UiIcon.Edit => "M3,16 L15,4 L20,9 L8,21 H3 Z M5,17 V19 H7 L17,9 L15,7 Z M16,3 L18,1 L23,6 L21,8 Z",
            UiIcon.ChevronLeft => "M14,5 L7,12 L14,19 L16,17 L11,12 L16,7 Z",
            UiIcon.ChevronRight => "M10,5 L8,7 L13,12 L8,17 L10,19 L17,12 Z",
            _ => "M0,0"
        })
    };

    // Keep the native Fluent popup, selection and keyboard handling. Only
    // override its visual resources; use the same palette in detached popups.
    internal static ComboBox StyleComboBox(ComboBox picker, Palette palette, bool compact = false, double? stableWidth = null)
    {
        picker.CornerRadius = new CornerRadius(compact ? 6 : 8);
        picker.BorderThickness = new Thickness(1);
        picker.Background = compact ? palette.Background : palette.Raised;
        picker.BorderBrush = palette.Border;
        picker.Foreground = palette.Text;
        if (!compact)
        {
            picker.MinHeight = 38;
            picker.Padding = new Thickness(12, 8, 2, 8);
            picker.MaxDropDownHeight = 280;
            // Size to the content instead of filling the surrounding panel.
            picker.HorizontalAlignment = HorizontalAlignment.Left;
            picker.HorizontalContentAlignment = HorizontalAlignment.Left;
        }

        var resources = picker.Resources;
        resources["ComboBoxBackgroundPointerOver"] = palette.Surface;
        resources["ComboBoxBorderBrushPointerOver"] = palette.Accent;
        resources["ComboBoxBackgroundPressed"] = palette.Raised;
        resources["ComboBoxBorderBrushPressed"] = palette.Accent;
        resources["ComboBoxBackgroundUnfocused"] = Brushes.Transparent;
        resources["ComboBoxBackgroundBorderBrushFocused"] = palette.Accent;
        resources["ComboBoxForegroundFocused"] = palette.Text;
        resources["ComboBoxForegroundFocusedPressed"] = palette.Text;
        resources["ComboBoxDropDownGlyphForeground"] = palette.Muted;
        resources["ComboBoxDropDownGlyphForegroundFocused"] = palette.Accent;
        resources["ComboBoxDropDownGlyphForegroundFocusedPressed"] = palette.Accent;
        resources["ComboBoxDropDownBackground"] = palette.Surface;
        resources["ComboBoxDropDownBorderBrush"] = palette.Border;
        resources["ComboBoxDropdownBorderThickness"] = new Thickness(1);
        resources["ComboBoxDropdownBorderPadding"] = new Thickness(4);
        resources["ComboBoxDropdownContentMargin"] = new Thickness(0);
        resources["OverlayCornerRadius"] = new CornerRadius(10);
        resources["ComboBoxItemThemePadding"] = compact ? new Thickness(6, 4) : new Thickness(10, 7);
        resources["ComboBoxItemBackground"] = Brushes.Transparent;
        resources["ComboBoxItemForeground"] = palette.Text;
        resources["ComboBoxItemBackgroundPointerOver"] = palette.Raised;
        resources["ComboBoxItemBackgroundPressed"] = palette.Raised;
        resources["ComboBoxItemBackgroundSelected"] = palette.Raised;
        resources["ComboBoxItemBackgroundSelectedPointerOver"] = palette.Raised;
        resources["ComboBoxItemBackgroundSelectedPressed"] = palette.Raised;
        foreach (string state in new[] { "PointerOver", "Pressed" })
        {
            resources["ComboBoxItemForeground" + state] = palette.Text;
            resources["ComboBoxItemBorderBrush" + state] = Brushes.Transparent;
        }
        foreach (string state in new[] { "Selected", "SelectedPointerOver", "SelectedPressed" })
        {
            resources["ComboBoxItemForeground" + state] = palette.Accent;
            resources["ComboBoxItemBorderBrush" + state] = palette.Border;
        }

        picker.Styles.Add(new Style(x => x.OfType<ComboBoxItem>())
        {
            Setters =
            {
                new Setter(ComboBoxItem.CornerRadiusProperty, new CornerRadius(6)),
                new Setter(ComboBoxItem.BorderThicknessProperty, new Thickness(1)),
                new Setter(ComboBoxItem.BorderBrushProperty, Brushes.Transparent),
                new Setter(ComboBoxItem.MarginProperty, new Thickness(1, 1))
            }
        });
        // All application selectors contain strings. Wrap long session names
        // rather than forcing the popup beyond the available desktop width.
        if (!compact)
            picker.ItemTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock
            {
                Text = value, TextAlignment = TextAlignment.Left, TextWrapping = TextWrapping.Wrap, MaxWidth = 420
            });
        if (!compact && stableWidth is double width)
        {
            // The Results selector is rebuilt on selection; keep its closed bounds
            // independent of the selected name. Popup items still wrap in full.
            picker.Width = width;
            picker.Height = 38;
            picker.SelectionBoxItemTemplate = new FuncDataTemplate<string>((value, _) =>
            {
                var label = new TextBlock
                {
                    Text = value, TextAlignment = TextAlignment.Left,
                    TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = Math.Min(420, width - 58)
                };
                ToolTip.SetTip(label, value);
                return label;
            });
        }
        return picker;
    }

    internal static Button CreateButton(string label, Action click, ActionStyle style, UiIcon icon = UiIcon.None, bool? lightTheme = null)
    {
        bool light = lightTheme ?? Application.Current?.RequestedThemeVariant == ThemeVariant.Light;
        var colors = style switch
        {
            ActionStyle.Primary => light ? ("#1957BF", "#FFFFFF", "#1957BF", "#164AA3", "#123D87") : ("#2867CA", "#FFFFFF", "#2867CA", "#3476DC", "#2054A8"),
            ActionStyle.Danger => light ? ("#FDECEF", "#A12032", "#E6ADB6", "#F8D9DF", "#F2C2CB") : ("#38232D", "#FFB0B9", "#70404A", "#4A2C38", "#592F3A"),
            ActionStyle.SelectedNavigation => light ? ("#DCEAFF", "#153F8F", "#BFD6FA", "#D0E2FF", "#BDD4F8") : ("#233E5D", "#B0D5FF", "#34567A", "#2B486A", "#203850"),
            ActionStyle.SelectedSegment => light ? ("#DCEAFF", "#153F8F", "#BFD6FA", "#D0E2FF", "#BDD4F8") : ("#294B72", "#E1EFFF", "#3B6189", "#325B87", "#254367"),
            ActionStyle.Segment or ActionStyle.Navigation or ActionStyle.Quiet => light ? ("#00000000", "#4C6177", "#00000000", "#E9EFF8", "#DCE6F3") : ("#00000000", "#B9C9DB", "#00000000", "#202E40", "#293A50"),
            _ => light ? ("#F1F5FA", "#182839", "#CEDAEA", "#E4ECF6", "#D7E3F2") : ("#202E40", "#F2F6FB", "#364960", "#2A3D55", "#314761")
        };
        bool navigation = style is ActionStyle.Navigation or ActionStyle.SelectedNavigation;
        var button = new Button
        {
            Padding = navigation ? new Thickness(10, 10) : new Thickness(14, 9),
            MinHeight = style is ActionStyle.Segment or ActionStyle.SelectedSegment ? 44 : navigation ? 42 : 40,
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Background = Brush(colors.Item1), Foreground = Brush(colors.Item2), BorderBrush = Brush(colors.Item3),
            FontWeight = style is ActionStyle.Primary or ActionStyle.SelectedNavigation or ActionStyle.SelectedSegment ? FontWeight.SemiBold : FontWeight.Medium,
            HorizontalContentAlignment = navigation ? HorizontalAlignment.Left : HorizontalAlignment.Center
        };

        // Preserve the Fluent Button template (keyboard activation, focus ring,
        // automation and disabled state); supply its interaction-state resources.
        button.Resources["ButtonBackgroundPointerOver"] = Brush(colors.Item4);
        button.Resources["ButtonForegroundPointerOver"] = Brush(colors.Item2);
        button.Resources["ButtonBorderBrushPointerOver"] = Brush(colors.Item3);
        button.Resources["ButtonBackgroundPressed"] = Brush(colors.Item5);
        button.Resources["ButtonForegroundPressed"] = Brush(colors.Item2);
        button.Resources["ButtonBorderBrushPressed"] = Brush(colors.Item3);
        if (style == ActionStyle.Primary)
        {
            button.Resources["ButtonBackgroundDisabled"] = Brush(light ? "#DFE7F5" : "#263951");
            button.Resources["ButtonForegroundDisabled"] = Brush(light ? "#536D94" : "#9CB1CC");
            button.Resources["ButtonBorderBrushDisabled"] = Brush(light ? "#CFDCEE" : "#354A65");
        }
        if (icon == UiIcon.None)
            button.Content = label;
        else
        {
            var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 9, IsHitTestVisible = false };
            if (navigation)
                content.Children.Add(new Border
                {
                    Width = 3, Height = 20, CornerRadius = new CornerRadius(2),
                    Background = style == ActionStyle.SelectedNavigation ? Brush(light ? "#1957BF" : "#7DB6FF") : Brushes.Transparent,
                    VerticalAlignment = VerticalAlignment.Center
                });
            content.Children.Add(Icon(icon));
            content.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
            button.Content = content;
        }
        AutomationProperties.SetName(button, label);
        if (style == ActionStyle.SelectedNavigation)
            AutomationProperties.SetHelpText(button, L.T("Aktuální stránka"));
        else if (style == ActionStyle.SelectedSegment)
            AutomationProperties.SetHelpText(button, L.T("Aktuálně upravovaný typ displeje"));
        button.Click += (_, _) => click();
        return button;
    }
}
