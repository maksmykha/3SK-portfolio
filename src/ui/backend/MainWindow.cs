using Avalonia.Controls;

namespace _3SK.UI;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        Title = "SimpleSampleSeaKing";
        Width = 900;
        Height = 600;

        var startScreen = CreateStartScreen();
        Content = startScreen;
        startScreen.OpenMainWinRequested += (_, _) 
            => Content = CreateMainScreen();
    }
}
