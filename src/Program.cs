using Avalonia;
using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK;

internal static class Program
{
    internal static readonly Channel<IUI2DataControl> ui2datacontrol = Channel.CreateUnbounded<IUI2DataControl>();
    internal static readonly Channel<IDataControl2UI> datacontrol2ui = Channel.CreateUnbounded<IDataControl2UI>();


    [STAThread]
    public static void Main(string[] args)
    {
        // build and start components

        var dataControl = new DataControl(ui2datacontrol.Reader, datacontrol2ui.Writer);
        var dataControlTask = Task.Run(() => dataControl.Run());

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

        // UI wurde geschlossen: DataControl speichert und beendet sich
        ui2datacontrol.Writer.TryComplete();
        dataControlTask.Wait();
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
