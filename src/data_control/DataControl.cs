using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

// DataControl koordiniert Bibliothek, Analyse-Worker und Karte. Die Nachrichtenschleife verarbeitet
// UI-Aufträge und Analyseantworten nacheinander. Nach await kann der Thread wechseln, der Zugriff
// auf den Bibliothekszustand bleibt jedoch sequenziell. Mehrere Dateianalysen laufen außerhalb
// dieser Schleife parallel. Ein Kartenstand bündelt die Ergebnisse eines abgeschlossenen Analyselaufs.
// Zur Bibliothek gehören alle WAVs des Sample-Ordners und die MP3s bis Mp3AudioReader.MaxDuration; längere MP3s
// sind meist ganze Songs oder Loops und werden übersprungen (LongMp3Filter).
public partial class DataControl(ChannelReader<IUI2DataControl> ui2datacontrol,
                         ChannelWriter<IDataControl2UI>  datacontrol2ui,
                         ChannelWriter<AnalyseFileRequest>? toAnalysis = null,
                         string? dataDirectory = null, // Ordner für settings.json und die 3SK-Dateien, ohne Angabe %APPDATA%/3SK
                         ChannelReader<IAnalysis2DataControl>? fromAnalysis = null)
{
    // Create: Unter Linux liefert GetFolderPath sonst "", wenn ~/.config noch fehlt,
    // und 3SK würde seine Daten in den aktuellen Ordner schreiben
    public static readonly string DefaultDataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "3SK");

    private readonly string dataFolder = dataDirectory ?? DefaultDataDirectory;

    // Bei inkompatiblen Änderungen an Verfahren oder FeatureTemplate erhöhen, damit die Bibliothek neu analysiert wird.
    public const string CurrentAnalysisVersion = "6";

    private Settings settings = new() { SettingsFile = Settings.FileIn(dataDirectory ?? DefaultDataDirectory) };

    // 3SK-Datei des aktuell gewählten Sample-Ordners. Solange keiner gewählt ist, wird nichts gespeichert.
    private PersistentData persistentData = new();

    private readonly AnalysisRequestQueue analysisRequests = new(toAnalysis);

    private readonly LoadingProgress progress = new(datacontrol2ui);

    private bool libraryChanged;

    // Zuletzt an die UI gemeldet (SendMixedSampleTypes): Bibliothek hat WAVs und MP3s
    private bool hasWavAndMp3;

    private void MarkDataChanged()
    {
        plotDataChanged = true;
        libraryChanged = true;
    }

    // Das Serialisieren einer großen 3SK-Datei blockiert die Nachrichtenschleife. Deshalb werden
    // während der Analyse mehrere Ergebnisse pro Schreibvorgang gebündelt. Die verbleibenden
    // Ergebnisse werden nach Abschluss der Aufträge oder beim Beenden gespeichert.
    private static readonly TimeSpan LibrarySaveInterval = TimeSpan.FromSeconds(15);
    private long _lastLibrarySaveAt = Environment.TickCount64;

    private void SaveLibraryIfChanged()
    {
        if (!libraryChanged)
        {
            return;
        }

        if (analysisRequests.HasPending && Environment.TickCount64 - _lastLibrarySaveAt < (long)LibrarySaveInterval.TotalMilliseconds)
        {
            return;
        }

        persistentData.Save();
        libraryChanged = false;
        _lastLibrarySaveAt = Environment.TickCount64;
    }

    // Berechnet einen noch ausstehenden Plot und meldet anschließend den Stand des Ladevorgangs.
    // Am Ende jedes Durchlaufs, wenn alle wartenden Nachrichten abgearbeitet sind. Der Stand wird erst
    // nach dem Plot gemeldet, damit die UI erst danach wieder freigegeben wird.
    private async Task FinishPendingWork(CancellationToken cancellationToken)
    {
        await KeepRunningOnError("Plot-Update", () => SendPlotUpdateIfDataChanged(cancellationToken), cancellationToken);
        progress.Report(analysisRequests.OpenCount);
    }

    // Läuft, bis die UI ihren Sender mit Complete() schließt oder abgebrochen wird.
    // Speichert beim Beenden und schließt danach den Sender zur UI.
    public async Task Run(CancellationToken cancellationToken = default)
    {
        settings = Settings.LoadOrCreate(dataFolder);

        try
        {
            // "x is { } wert" ist ein Eigenschaftsmuster ohne Eigenschaften: Es trifft zu, wenn x nicht null ist,
            // und legt x dann als nicht-nullbare Variable "wert" ab (bei int? z. B. als int). Kurz für
            // "x != null" plus Zuweisung; "is not { } wert" ist entsprechend die Prüfung auf null.
            // Im ganzen Code verwendet. https://learn.microsoft.com/de-de/dotnet/csharp/language-reference/operators/patterns#property-pattern
            if (settings.LastSampleRoot is { } lastSampleRoot)
            {
                progress.Begin();
                await KeepRunningOnError("Öffnen des letzten Sample-Ordners", () => OpenSampleRoot(lastSampleRoot, cancellationToken), cancellationToken);
                await FinishPendingWork(cancellationToken);
            }

            await ReactToCommunicationFromUI(cancellationToken);
        }
        finally
        {
            persistentData.Save();
            settings.Save();
            datacontrol2ui.TryComplete();
            toAnalysis?.TryComplete();
        }
    }

    // Findet Änderungen, über die die UI nichts weiß, z. B. im Explorer kopierte oder gelöschte Samples.
    // Ein Scan vergleicht nur Größe und Änderungszeit und hasht nur geänderte Dateien, ist also auch
    // bei großen Ordnern billig. Deshalb darf das Intervall kurz sein.
    private static readonly TimeSpan RescanInterval = TimeSpan.FromMinutes(5);

    public async Task ReactToCommunicationFromUI(CancellationToken cancellationToken)
    {
        var nextRescan = DateTime.UtcNow + RescanInterval;
        var analysisIsOpen = fromAnalysis is not null;

        while (true)
        {
            // Auf die nächste Nachricht von UI oder Analyse warten, aber höchstens bis der nächste Rescan fällig ist
            using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var timeUntilRescan = nextRescan - DateTime.UtcNow;
            // CancelAfter wirft bei negativer Zeit, war der Rescan schon fällig, also sofort abbrechen
            waitCancellation.CancelAfter(timeUntilRescan > TimeSpan.Zero ? timeUntilRescan : TimeSpan.Zero);

            var uiWait = ui2datacontrol.WaitToReadAsync(waitCancellation.Token).AsTask();
            // Ohne (offene) Analyse ein Task, der nie fertig wird, damit nur auf die UI gewartet wird
            var analysisWait = analysisIsOpen
                ? fromAnalysis!.WaitToReadAsync(waitCancellation.Token).AsTask()
                : new TaskCompletionSource<bool>().Task;

            await Task.WhenAny(uiWait, analysisWait);

            // Das andere, noch laufende Warten beenden, sonst bliebe es bis zum nächsten Timeout hängen
            waitCancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();

            if (uiWait.IsCompletedSuccessfully && !uiWait.Result)
            {
                // Die UI hat ihren Sender mit Complete() geschlossen
                return;
            }

            if (analysisIsOpen && analysisWait.IsCompletedSuccessfully && !analysisWait.Result)
            {
                // Alle Worker sind beendet, ab jetzt nur noch auf die UI warten
                analysisIsOpen = false;
            }

            if (!uiWait.IsCompletedSuccessfully && !analysisWait.IsCompletedSuccessfully)
            {
                // Keine Nachricht, nur unser Timeout: Rescan ist fällig
                if (persistentData.SampleRoot is { } sampleRoot)
                {
                    await KeepRunningOnError("Rescan", () => RescanSampleRoot(sampleRoot, cancellationToken), cancellationToken);
                }

                nextRescan = DateTime.UtcNow + RescanInterval;
            }

            while (fromAnalysis is not null && fromAnalysis.TryRead(out var response))
            {
                HandleMessageFromAnalysis(response);
            }

            ReportCompletedAnalysisBatch();

            // Für jede Antwort ist im Channel wieder Platz für einen wartenden Auftrag
            analysisRequests.Dispatch();

            SaveLibraryIfChanged();

            while (ui2datacontrol.TryRead(out var message))
            {
                await KeepRunningOnError(message.GetType().Name, () => HandleMessageFromUI(message, cancellationToken), cancellationToken);
            }

            await FinishPendingWork(cancellationToken);
        }
    }

    // Ein fehlgeschlagener Auftrag darf die Verbindung zur UI nicht unterbrechen. Ein angeforderter
    // Abbruch bleibt davon ausgenommen, damit die Schleife geordnet beendet wird.
    private static async Task KeepRunningOnError(string what, Func<Task> action, CancellationToken cancellationToken)
    {
        try
        {
            await action();
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine($"Fehler bei {what}, DataControl läuft weiter: {exception}");
        }
    }

    private void Send(IDataControl2UI message) => datacontrol2ui.SendToUI(message);
}
