using System.Threading.Channels;
using System.Threading.Tasks;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

public class DataControl
{
    private readonly ChannelReader<IDataControlMessage> _inbox;
    private readonly ChannelWriter<AnalyseFileRequest> _toAnalysis;

    public DataControl(ChannelReader<IDataControlMessage> inbox, ChannelWriter<AnalyseFileRequest> toAnalysis)
    {
        _inbox = inbox;
        _toAnalysis = toAnalysis;
    }


    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await foreach (var message in _inbox.ReadAllAsync(cancellationToken))
        {
            if (message is UpdateSampleRoot update)
            {
                await ScanSampleFolder(update.SampleRootPath, cancellationToken);
            }
        }
    }



    private async Task ScanSampleFolder(string SampleRootPath, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(SampleRootPath))
        {
            Console.WriteLine($"Ordner nicht gefunden: {SampleRootPath}");
            return;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            MatchCasing = MatchCasing.CaseInsensitive
        };

        foreach (var filePath in Directory.EnumerateFiles(SampleRootPath, "*.wav", options))
        {
            var request = new AnalyseFileRequest(filePath);
            await _toAnalysis.WriteAsync(request, cancellationToken);
            Console.WriteLine($"Analyseauftrag erstellt: {request.SampleRootPath}");
        }
    }
}