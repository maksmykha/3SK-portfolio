using _3SK.UI;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using SukiUI;
using SukiUI.Enums;

namespace _3SK;

public sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        Styles.Add(new SukiTheme { ThemeColor = SukiColor.Blue });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow(Program.datacontrol2ui.Reader, Program.ui2datacontrol.Writer);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
