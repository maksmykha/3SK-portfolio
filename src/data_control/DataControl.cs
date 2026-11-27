using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

public class DataControl
{
    private readonly ChannelReader<IDataControlMessage> _inbox;

    public DataControl(ChannelReader<IDataControlMessage> inbox)
    {
        _inbox = inbox;
    }


    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await foreach (var message in _inbox.ReadAllAsync(cancellationToken))
        {
            if (message is UpdateSampleRoot update)
            {
                ScanSampleFolder(update.SampleRootPath);
            }
        }
    }



    private static void ScanSampleFolder(string SampleRootPath)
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
            Console.WriteLine($"Analyseauftrag erstellt: {request.SampleRootPath}");
        }
    }
}