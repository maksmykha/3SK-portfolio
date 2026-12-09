using Avalonia;
using System.Threading.Channels;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK;

internal static class Program
{
    internal static readonly Channel<IUI2DataControl> ui2datacontrol = Channel.CreateUnbounded<IUI2DataControl>();
    internal static readonly Channel<IDataControl2UI> datacontrol2ui = Channel.CreateUnbounded<IDataControl2UI>();

    private static readonly Channel<AnalyseFileRequest> datacontrol2analysis = Channel.CreateUnbounded<AnalyseFileRequest>();
    private static readonly Channel<IAnalysis2DataControl> analysis2datacontrol = Channel.CreateUnbounded<IAnalysis2DataControl>();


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

        var dataControl = new DataControl(ui2datacontrol.Reader, datacontrol2ui.Writer,
                                          datacontrol2analysis.Writer, fromAnalysis: analysis2datacontrol.Reader);
        var dataControlTask = Task.Run(() => dataControl.Run());

        // Ein Kern bleibt für UI und DataControl frei
        using var analysisCancellation = new CancellationTokenSource();
        var workerCount = Math.Max(1, Environment.ProcessorCount - 1);
        // Die Worker lasten die Kerne schon aus, die Schleifen innerhalb der Features laufen dann nacheinander
        if (workerCount > 1)
        {
            AnalysisParallelism.Options = new ParallelOptions { MaxDegreeOfParallelism = 1 };
        }
        for (var i = 0; i < workerCount; i++)
        {
            _ = Task.Run(() => AnalysisWorker.Run(datacontrol2analysis.Reader, analysis2datacontrol.Writer,
                                                  analysisCancellation.Token));
        }

        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            // UI wurde geschlossen: DataControl speichert und beendet sich
            ui2datacontrol.Writer.TryComplete();
            dataControlTask.GetAwaiter().GetResult();

            // Noch wartende Aufträge nicht mehr abarbeiten, die Ergebnisse würde niemand mehr speichern
            analysisCancellation.Cancel();

            if (isFirstInstance)
            {
                singleInstance.ReleaseMutex();
            }
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
