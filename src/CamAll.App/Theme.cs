// WHAT: Applies the selected UI theme (ui-theme.md): publishes the palette tokens as application
// resources ("<Token>Color" and "<Token>Brush") and sets the toolkit's light or dark base variant.
// HOW: Controls built in code bind to a token with Use, so a theme change recolours every open window
// without rebuilding it. Colours come from Core (Palette); nothing here defines a colour value.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using CamAll.Core.Session;

namespace CamAll.App;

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
        app.RequestedThemeVariant = Palette.IsLight(options.Theme) ? ThemeVariant.Light : ThemeVariant.Dark;
    }

    /// <summary>Keeps a brush property of `target` bound to the brush of a palette token.</summary>
    public static T Use<T>(this T target, AvaloniaProperty property, string token) where T : AvaloniaObject
    {
        target.Bind(property, Application.Current!.GetResourceObservable(token + "Brush"));
        return target;
    }
}
