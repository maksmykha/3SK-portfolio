using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK.ANALYSIS;

// Ein Analyse-Worker nimmt Aufträge von DataControl aus dem gemeinsamen Channel, analysiert die Datei
// und schickt das Ergebnis zurück. Program startet mehrere davon, damit mehrere Dateien gleichzeitig
// analysiert werden. Jeder Auftrag wird nur von einem Worker gelesen.
public static class AnalysisWorker
{
    public static async Task Run(ChannelReader<AnalyseFileRequest> requests,
                                 ChannelWriter<IAnalysis2DataControl> responses,
                                 CancellationToken cancellationToken)
    {
        await foreach (var request in requests.ReadAllAsync(cancellationToken))
        {
            IAnalysis2DataControl response;
            try
            {
                var template = FileAnalysis.AnalyzeFile(new FileIdentifier { FullPath = request.FullPath });
                var result = template.Result.ToDictionary(feature => feature.Key.ToString(), feature => feature.Value);
                response = new AnalyseFileSucceeded(request.RequestId, request.FullPath, result);
            }
            catch (Exception exception)
            {
                // Eine kaputte Datei soll den Worker nicht beenden, DataControl erfährt vom Fehler
                response = new AnalyseFileFailed(request.RequestId, request.FullPath, exception.Message);
            }

            await responses.WriteAsync(response, cancellationToken);
        }
    }
}
