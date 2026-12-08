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
        CornerRadius = new CornerRadius(10);
        ClipToBounds = true;
    }
}
