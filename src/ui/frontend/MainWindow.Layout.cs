using Avalonia.Controls;

namespace _3SK.UI;

public partial class MainWindow
{
    private MainScreen CreateMainScreen()
    {
        Title = "SimpleSampleSeaKing";
        Background = ThemeResources.Water;
        Foreground = ThemeResources.PrimaryText;
        MinWidth = 900;
        MinHeight = 600;
        WindowState = WindowState.Maximized;

        return new MainScreen(state);
    }
}
