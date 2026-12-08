using _3SK.UI;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using SukiUI;
using SukiUI.Models;

namespace _3SK;

public sealed class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Dark;
        var theme = new SukiTheme();
        Styles.Add(theme);

        // Buttons, Slider und Eingabefelder von SukiUI in den Farben der Tiefsee-Palette statt im Standard-Grau/Blau
        var deepSea = new SukiColorTheme("Deep sea", ThemeResources.PrimaryColor, ThemeResources.BeaconColor);
        theme.AddColorTheme(deepSea);
        theme.ChangeColorTheme(deepSea);
        ThemeResources.ApplySukiOverrides(Resources);
        Styles.Add(ThemeResources.CreateInputStyles());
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
