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
        using var singleInstance = new Mutex(
            initiallyOwned: true,
            name: "3SK.SimpleSampleSeaKing",
            createdNew: out var isFirstInstance);

        if (!isFirstInstance)
        {
            return;
        }

        var dataControl = new DataControl(ui2datacontrol.Reader, datacontrol2ui.Writer);
        var dataControlTask = Task.Run(() => dataControl.Run());

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            ui2datacontrol.Writer.TryComplete();
            dataControlTask.GetAwaiter().GetResult();

            if (isFirstInstance)
            {
                singleInstance.ReleaseMutex();
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
