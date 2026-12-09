using Avalonia;
using Avalonia.Controls;

namespace _3SK.UI;

public abstract class Sidebar : Border
{
    protected Sidebar()
    {
        Background = ThemeResources.Surface;
        BorderBrush = ThemeResources.Border;
        BorderThickness = new Thickness(1);
        SetValue(ThemedCorners.RadiusProperty, 10d);
        ClipToBounds = true;
    }
}
