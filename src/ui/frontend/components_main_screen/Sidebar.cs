using Avalonia;
using Avalonia.Controls;

namespace _3SK.UI;

public abstract class Sidebar : Border
{
    protected Sidebar()
    {
        Background = ThemeResources.GetBrush("SystemControlBackgroundAltMediumBrush");
        BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush");
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
    }
}
