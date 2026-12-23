using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK.ANALYSIS;

// Die Worker teilen sich den Auftragskanal. Jeder Auftrag wird genau einem Worker zugeteilt,
// sodass 3SK Dateien gleichzeitig analysieren kann. Erfolg und Fehler tragen dieselbe RequestId,
// damit DataControl Antworten einem Auftrag zuordnet und veraltete Ergebnisse verwirft.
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

                // Ein einziger NaN-Wert würde beim Standardisieren die ganze Spalte und damit den Plot unbrauchbar machen
                if (result.Values.Any(values => values.Any(value => !double.IsFinite(value))))
                {
                    throw new InvalidDataException("Die Analyse hat ungültige Werte (NaN oder unendlich) geliefert");
                }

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
