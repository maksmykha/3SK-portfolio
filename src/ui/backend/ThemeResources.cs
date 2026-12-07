using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;

internal static class ThemeResources
{
    public static IBrush GetOpaqueSurfaceBrush()
    {
        var isDarkMode = Application.Current?.ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark;
        return new SolidColorBrush(isDarkMode ? Colors.Black : Colors.White);
    }

    public static IBrush GetBrush(string resourceKey)
    {
        var application = Application.Current
            ?? throw new InvalidOperationException("The application has not been initialized.");

        if (!application.TryGetResource(
                resourceKey,
                application.ActualThemeVariant,
                out var resource)
            || resource is not IBrush brush)
        {
            throw new InvalidOperationException(
                $"The Fluent theme brush resource '{resourceKey}' was not found.");
        }

        return brush;
    }
}
