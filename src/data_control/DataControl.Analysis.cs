using System.Diagnostics;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

public partial class DataControl
{
    // So viele Nachbarn pro Sample gehen immer an die UI, das ist das Standard-Maximum ihres Eingabefelds.
    private const uint PrecomputedNeighbours = 100;

    // Letzte Plot-Anfrage der UI. Ändern sich die Daten, wird der Plot mit ihrer Wichtung neu berechnet.
    private RequestPlotUpdate? lastPlotRequest;

    private bool plotDataChanged;
    private (RequestPlotUpdate Request, UpdatePlotVariables Plot)? cachedPlot;
    private Stopwatch? analysisBatchTimer;

    private void ReportCompletedAnalysisBatch()
    {
        if (analysisBatchTimer is { } timer && !analysisRequests.HasPending)
        {
            Console.WriteLine($"[Laufzeit] Analyseaufträge gesamt: {timer.Elapsed.TotalMilliseconds:F1} ms");
            analysisBatchTimer = null;
        }
    }

    private void HandleMessageFromAnalysis(IAnalysis2DataControl response)
    {
        var requestId = response switch
        {
            AnalyseFileSucceeded succeeded => succeeded.RequestId,
            AnalyseFileFailed failed => failed.RequestId,
            _ => Guid.Empty,
        };

        // Nur Antworten auf noch gebrauchte Aufträge zählen für den Fortschritt
        if (analysisRequests.RegisterResponse(requestId))
        {
            progress.CountResponse();
        }

        switch (response)
        {
            case AnalyseFileSucceeded succeeded:
                StoreAnalysisResult(succeeded.FullPath, succeeded.Result, succeeded.RequestId);
                break;

            case AnalyseFileFailed failed:
                Console.WriteLine($"Analyse fehlgeschlagen: {failed.FullPath} ({failed.Error})");
                // Nur die Antwort auf den aktuellen Auftrag zählt; der Inhalt wird erst nach einer Änderung
                // der Datei (neuer Hash) wieder angefordert, auch nicht beim nächsten Start
                if (analysisRequests.TryAcceptResult(failed.FullPath, failed.RequestId)
                    && persistentData.Samples.TryGetValue(failed.FullPath, out var sample)
                    && sample.ContentHash is { } hash)
                {
                    persistentData.FailedAnalyses.Add(hash);
                    libraryChanged = true;
                }

                break;
        }
    }

    // Ergebnisse werden pro Dateiinhalt gespeichert. Die RequestId verhindert, dass die Antwort
    // auf einen alten Auftrag unter dem Hash der inzwischen geänderten Datei landet. Tests können
    // ein Ergebnis direkt ohne Auftrag hinterlegen.
    public void StoreAnalysisResult(string fullPath, IReadOnlyDictionary<string, double[]> result, Guid? requestId = null)
    {
        if (requestId is { } id)
        {
            if (!analysisRequests.TryAcceptResult(fullPath, id))
            {
                Console.WriteLine($"Veraltetes Analyseergebnis ignoriert: {fullPath}");
                return;
            }
        }

        if (!persistentData.Samples.TryGetValue(fullPath, out var sample) || sample.ContentHash is null)
        {
            Console.WriteLine($"Ergebnis für unbekannte Datei ignoriert: {fullPath}");
            return;
        }

        // Kopie, damit spätere Änderungen beim Absender die gespeicherten Daten nicht verändern
        persistentData.AnalysisResults[sample.ContentHash] =
            result.ToDictionary(feature => feature.Key, feature => feature.Value.ToArray());
        MarkDataChanged();
    }

    // Schickt der UI von sich aus neue Plot-Daten, wenn sich seit dem letzten Plot etwas geändert hat.
    // Verwendet Wichtung und Nachbaranzahl der letzten Plot-Anfrage. Hat die UI noch nie angefragt, passiert nichts.
    // Solange noch Analysen laufen, wird gewartet: Die Karte wird einmal am Ende berechnet, nicht nach jedem Ergebnis.
    private async Task SendPlotUpdateIfDataChanged(CancellationToken cancellationToken)
    {
        if (plotDataChanged && lastPlotRequest is not null && !analysisRequests.HasPending)
        {
            await SendPlotUpdate(lastPlotRequest, cancellationToken);
        }
    }

    private async Task SendPlotUpdate(RequestPlotUpdate request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!plotDataChanged && cachedPlot is { } cached && MatchesPlotRequest(cached.Request, request))
        {
            Console.WriteLine($"[Laufzeit] Karte aus Cache ({cached.Plot.ScatterPlotData.Count} Punkte)");
            Send(cached.Plot);
            return;
        }

        progress.SendIfActive(LoadingPhase.Plotting, 0, 0, force: true);
        var plot = await PlotUpdateBuilder.BuildAsync(persistentData, request, PrecomputedNeighbours, cancellationToken);
        cachedPlot = (request, plot);
        plotDataChanged = false;
        Send(plot);
    }

    private static bool MatchesPlotRequest(RequestPlotUpdate left, RequestPlotUpdate right)
    {
        var leftWeights = left.Weights.FeatureWeights;
        var rightWeights = right.Weights.FeatureWeights;
        return left.MaxSampleLengthSeconds == right.MaxSampleLengthSeconds
            && left.ShowWav == right.ShowWav && left.ShowMp3 == right.ShowMp3
            && Math.Max(left.NearestNeighboursCount, PrecomputedNeighbours) == Math.Max(right.NearestNeighboursCount, PrecomputedNeighbours)
            && leftWeights.All(weight => rightWeights.GetValueOrDefault(weight.Key, 1.0) == weight.Value)
            && rightWeights.All(weight => leftWeights.GetValueOrDefault(weight.Key, 1.0) == weight.Value);
    }
}
