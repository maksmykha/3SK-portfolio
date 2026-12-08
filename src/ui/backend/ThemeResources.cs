using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;

internal static class ThemeResources
{
    public static IBrush Surface => new SolidColorBrush(GetColor("SukiCardBackground", Color.FromRgb(50, 50, 50)));
    public static IBrush Border => new SolidColorBrush(GetColor("SukiBorderBrush", Color.FromRgb(62, 62, 62)));
    public static IBrush PrimaryText => new SolidColorBrush(GetColor("SukiText", Colors.WhiteSmoke));
    public static IBrush SecondaryText => new SolidColorBrush(GetColor("SukiLowText", Color.FromRgb(196, 196, 196)));
    public static Color AccentColor => GetColor("SukiPrimaryColor", Colors.CornflowerBlue);

    private static Color GetColor(string resourceKey, Color fallback)
    {
        if (Application.Current is not { } application
            || !application.TryGetResource(resourceKey, application.ActualThemeVariant, out var resource))
        {
            return fallback;
        }

        return resource switch
        {
            Color color => color,
            ISolidColorBrush brush => brush.Color,
            _ => fallback
        };
    }
}
