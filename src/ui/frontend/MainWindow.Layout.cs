using Avalonia.Controls;
using Avalonia.Platform;

namespace _3SK.UI;

public partial class MainWindow
{
    private MainScreen CreateMainScreen()
    {
        Title = "SimpleSampleSeaKing";
        // App-Icon in Titelleiste und Taskleiste (.ico enthält eigene, dickere Varianten für kleine Größen)
        using (var iconStream = AssetLoader.Open(new Uri("avares://3SK/assets/logo/app-icon.ico")))
        {
            Icon = new WindowIcon(iconStream);
        }
        Background = ThemeResources.Water;
        Foreground = ThemeResources.PrimaryText;
        MinWidth = 900;
        MinHeight = 600;
        WindowState = WindowState.Maximized;

        return new MainScreen(state);
    }
}
