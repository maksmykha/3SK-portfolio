using Avalonia;
using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK;

internal static class Program
{
    private static Channel<IUI2DataControl> ui2datacontrol = Channel.CreateUnbounded<IUI2DataControl>();
    private static Channel<AnalyseFileRequest> datacontrol2ui = Channel.CreateUnbounded<AnalyseFileRequest>();


    [STAThread]
    public static async Task Main(string[] args)
    {
        BuildAvaloniaApp();

        // build components
        
        var dataControl = new DataControl(ui2datacontrol.Reader, datacontrol2ui.Writer);

        // start components



        // Debug Code:
        
        Task processing = dataControl.RunAsync(CancellationToken.None);

        await ui2datacontrol.Writer.WriteAsync(new UpdateSampleRoot("/Users/maksmykha/Downloads/cbbk - 2 - Witches Drumkit"));
        ui2datacontrol.Writer.Complete();

        await processing;
        datacontrol2ui.Writer.Complete();

        await foreach (var request in datacontrol2ui.Reader.ReadAllAsync())
        {
            Console.WriteLine($"Analyseauftrag empfangen: {request.SampleRootPath}");
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
