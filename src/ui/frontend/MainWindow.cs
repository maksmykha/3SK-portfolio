using Avalonia.Controls;
using Avalonia.Layout;

namespace _3SK.UI;

public partial class MainWindow
{
    private static StartScreen CreateStartScreen()
    {
        return new StartScreen();
    }

    private static MainScreen CreateMainScreen()
    {
        return new MainScreen();
    }
}
