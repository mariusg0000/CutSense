// WHAT: Applies the selected UI theme (ui-theme.md): publishes the palette tokens as application
// resources ("<Token>Color" and "<Token>Brush") and sets the toolkit's light or dark base variant.
// HOW: Controls built in code bind to a token with Use, so a theme change recolours every open window
// without rebuilding it. Colours come from Core (Palette); nothing here defines a colour value.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using CutSense.Core.Session;

namespace CutSense.App;

public static class ThemeService
{
    public static void Apply(Application app, Options options)
    {
        foreach (var (token, c) in Palette.For(options.Theme))
        {
            var color = Color.FromRgb(c.R, c.G, c.B);
            app.Resources[token + "Color"] = color;
            app.Resources[token + "Brush"] = new SolidColorBrush(color);
        }
        // The toolkit's own controls read their colours from these keys; point them at the tokens.
        foreach (var (key, token) in ControlKeys)
            app.Resources[key] = app.Resources[token + "Brush"];
        var accent = Palette.For(options.Theme)["Accent"];
        app.Resources["SystemAccentColor"] = Color.FromRgb(accent.R, accent.G, accent.B);
        app.RequestedThemeVariant = Palette.IsLight(options.Theme) ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    private static readonly (string Key, string Token)[] ControlKeys = BuildControlKeys();

    private static (string, string)[] BuildControlKeys()
    {
        var map = new List<(string, string)>();
        void Add(string token, params string[] keys) { foreach (var k in keys) map.Add((k, token)); }
        Add("Text", "ButtonForeground", "ButtonForegroundPointerOver", "ButtonForegroundPressed", "ToggleButtonForeground", "ToggleButtonForegroundPointerOver",
            "ToggleButtonForegroundPressed", "ToggleButtonForegroundChecked", "ToggleButtonForegroundCheckedPointerOver", "ToggleButtonForegroundCheckedPressed",
            "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused", "ComboBoxForeground", "ComboBoxForegroundPointerOver",
            "ComboBoxForegroundPressed", "ComboBoxForegroundFocused", "ComboBoxItemForeground", "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundSelected",
            "ComboBoxItemForegroundSelectedPointerOver", "ListBoxItemForeground", "ListBoxItemForegroundPointerOver", "ListBoxItemForegroundSelected",
            "ListBoxItemForegroundSelectedPointerOver", "TreeViewItemForeground", "TreeViewItemForegroundPointerOver", "TreeViewItemForegroundSelected",
            "TreeViewItemForegroundSelectedPointerOver", "MenuFlyoutItemForeground", "MenuFlyoutItemForegroundPointerOver", "MenuFlyoutItemForegroundPressed",
            "MenuFlyoutItemKeyboardAcceleratorTextForeground", "ToolTipForeground", "TabItemHeaderForegroundSelected", "TabItemHeaderForegroundSelectedPointerOver",
            "CheckBoxForegroundUnchecked", "CheckBoxForegroundUncheckedPointerOver", "CheckBoxForegroundChecked", "CheckBoxForegroundCheckedPointerOver",
            "SystemControlForegroundBaseHigh");
        Add("TextMuted", "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused",
            "TabItemHeaderForegroundUnselected", "TabItemHeaderForegroundUnselectedPointerOver", "SystemControlForegroundBaseMedium");
        Add("TextDisabled", "ButtonForegroundDisabled", "ToggleButtonForegroundDisabled", "TextControlForegroundDisabled", "ComboBoxForegroundDisabled",
            "CheckBoxForegroundUncheckedDisabled", "CheckBoxForegroundCheckedDisabled", "MenuFlyoutItemForegroundDisabled", "SystemControlForegroundBaseLow");
        Add("SurfaceRaised", "ButtonBackground", "ToggleButtonBackground", "ComboBoxBackground", "TabItemHeaderBackgroundUnselected", "ScrollBarTrackFill");
        Add("Surface", "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused", "ComboBoxBackgroundPointerOver",
            "ComboBoxBackgroundFocused", "TabItemHeaderBackgroundSelected", "TreeViewItemBackground", "ListBoxItemBackground", "CheckBoxCheckBackgroundFillUnchecked");
        Add("Overlay", "ComboBoxDropDownBackground", "MenuFlyoutPresenterBackground", "ToolTipBackground", "ContextMenuBackground", "MenuBarBackground");
        Add("Hover", "ButtonBackgroundPointerOver", "ToggleButtonBackgroundPointerOver", "ComboBoxBackgroundPressed", "ListBoxItemBackgroundPointerOver",
            "TreeViewItemBackgroundPointerOver", "ComboBoxItemBackgroundPointerOver", "MenuFlyoutItemBackgroundPointerOver", "MenuFlyoutItemBackgroundPressed",
            "TabItemHeaderBackgroundUnselectedPointerOver", "ScrollBarThumbFillPointerOver");
        Add("Divider", "ButtonBackgroundPressed", "ToggleButtonBackgroundPressed", "ScrollBarThumbFill");
        Add("AccentSubtle", "ToggleButtonBackgroundChecked", "ToggleButtonBackgroundCheckedPointerOver", "ToggleButtonBackgroundCheckedPressed",
            "ListBoxItemBackgroundSelected", "ListBoxItemBackgroundSelectedPointerOver", "ListBoxItemBackgroundSelectedPressed", "TreeViewItemBackgroundSelected",
            "TreeViewItemBackgroundSelectedPointerOver", "TreeViewItemBackgroundSelectedPressed", "TreeViewItemBackgroundPressed", "ComboBoxItemBackgroundSelected",
            "ComboBoxItemBackgroundSelectedPointerOver", "ComboBoxItemBackgroundPressed");
        Add("Border", "ButtonBorderBrush", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed", "ToggleButtonBorderBrush", "ToggleButtonBorderBrushPointerOver",
            "ToggleButtonBorderBrushPressed", "ToggleButtonBorderBrushChecked", "ToggleButtonBorderBrushCheckedPointerOver", "ToggleButtonBorderBrushCheckedPressed",
            "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "ComboBoxBorderBrush", "ComboBoxBorderBrushPointerOver", "ComboBoxBorderBrushPressed",
            "ComboBoxDropDownBorderBrush", "MenuFlyoutPresenterBorderBrush", "ToolTipBorderBrush", "CheckBoxCheckBackgroundStrokeUnchecked",
            "CheckBoxCheckBackgroundStrokeUncheckedPointerOver", "ContextMenuBorderBrush");
        Add("Accent", "TextControlBorderBrushFocused", "ComboBoxBorderBrushFocused", "TabItemHeaderSelectedPipeFill", "CheckBoxCheckBackgroundFillChecked",
            "CheckBoxCheckBackgroundStrokeChecked", "CheckBoxCheckBackgroundFillCheckedPointerOver", "CheckBoxCheckBackgroundStrokeCheckedPointerOver");
        Add("TextOnAccent", "CheckBoxCheckGlyphForegroundChecked", "CheckBoxCheckGlyphForegroundCheckedPointerOver");
        return map.ToArray();
    }

    /// <summary>Keeps a brush property of `target` bound to the brush of a palette token.</summary>
    public static T Use<T>(this T target, AvaloniaProperty property, string token) where T : AvaloniaObject
    {
        target.Bind(property, Application.Current!.GetResourceObservable(token + "Brush"));
        return target;
    }
}
