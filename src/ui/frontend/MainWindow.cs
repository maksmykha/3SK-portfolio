using Avalonia.Controls;
using Avalonia.Layout;

namespace _3SK.UI;

public partial class MainWindow
{
    private void InitializeFrontend()
    {
        // Content = new StartScreen();
        var startScreen = new StartScreen();
        startScreen.OpenMainWinRequested += (_, value) => Content = new MainScreen(value);

        Content = startScreen;
    }
}
