using System.Threading.Channels;
using _3SK.CONTRACTS;
using System.Security.Cryptography;

namespace _3SK.DATA_CONTROL;

/*
    Grober Grundriss der Speicherverwaltung (siehe KomponentenKommunikation.md).

    Alle Nachrichten werden nacheinander von genau einem Thread verarbeitet.
    Dadurch braucht der Zustand dieser Klasse keine Locks.

    Noch offen:
    - Channels zur Analyse (Aufträge hin, Ergebnisse zurück), sobald die Contracts dafür feststehen
    - Rescan des Sample-Ordners (inkl. Duplikaterkennung)
    - Plot-Berechnung (standardisieren, wichten, UMAP, nächste Nachbarn)
*/
public class DataControl(ChannelReader<IUI2DataControl> ui2datacontrol,
                         ChannelWriter<IDataControl2UI>  datacontrol2ui,
                         ChannelWriter<AnalyseFileRequest>? toAnalysis = null)
{
    private PersistentData persistentData = new();
    private readonly Dictionary<string, AnalyseFileRequest> _sentRequests = new();


    /// <summary>
    /// Läuft, bis die UI ihren Sender mit Complete() schließt oder abgebrochen wird.
    /// Speichert beim Beenden und schließt danach den Sender zur UI.
    /// </summary>
    public async Task Run(CancellationToken cancellationToken = default)
    {
        persistentData = PersistentData.LoadOrCreate();

        try
        {
            if (persistentData.SampleRoot is { } sampleRoot)
            {
                await RescanSampleRoot(sampleRoot, cancellationToken);
            }

            await ReactToCommunicationFromUI(cancellationToken);
        }
        finally
        {
            persistentData.Save();
            datacontrol2ui.TryComplete();
        }
    }

    public async Task ReactToCommunicationFromUI(CancellationToken cancellationToken)
    {
        await foreach (var message in ui2datacontrol.ReadAllAsync(cancellationToken))
        {
            switch (message)
            {
                case UpdateSampleRoot updateSampleRootMsg:
                    await RescanSampleRoot(
                        updateSampleRootMsg.SampleRootPath, cancellationToken);
                    break;

                case RequestSampleRescan:
                    await RescanSampleRoot(
                        persistentData.SampleRoot, cancellationToken);
                    break;

                case RequestSampleRoot:

                    Send(new SendSampleRoot(persistentData.SampleRoot ?? new FolderPath()));

                    break;

                case SaveUIState saveUIStateMsg:

                    persistentData.UIState = saveUIStateMsg.UIState;
                    persistentData.Save();

                    break;

                case RequestUIState:

                    // TODO: persistentData.UIState mitschicken, sobald SendUIState einen UIState enthält
                    Send(new SendUIState());

                    break;

                case RequestPlotUpdate requestPlotUpdateMsg:

                    // Wartet schon die nächste Plot-Anfrage (z. B. beim Ziehen eines Wichtungsreglers),
                    // wird nur die neueste berechnet, damit UMAP nicht für veraltete Wichtungen läuft.
                    if (ui2datacontrol.TryPeek(out var nextMessage) && nextMessage is RequestPlotUpdate)
                    {
                        break;
                    }

                    await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);

                    break;
            }
        }
    }

    /// <summary>
    /// Gleicht den Sample-Root mit den bekannten Samples ab: neue und geänderte Dateien werden eingetragen,
    /// gelöschte entfernt.
    /// </summary>
    private async Task RescanSampleRoot(
    FolderPath? sampleRoot, CancellationToken cancellationToken)
    {
        if (sampleRoot is null || !sampleRoot.Exists)
        {
            Console.WriteLine($"Sample-Ordner nicht gefunden: {sampleRoot}");
            return;
        }

        persistentData.SampleRoot = sampleRoot;

        var enumerationOptions = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MatchCasing = MatchCasing.CaseInsensitive,
        };

        var existingFiles = new HashSet<string>();
        foreach (var path in Directory.EnumerateFiles(sampleRoot.Path, "*.wav", enumerationOptions))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var file = new FileInfo(path);
            existingFiles.Add(file.FullName);

            // TODO: Analyseauftrag an die Analyse schicken, sobald der Channel dafür existiert
            if (toAnalysis is not null)
            {
                var alreadySent = _sentRequests.TryGetValue(file.FullName, out var previous)
                    && previous.Length == file.Length
                    && previous.LastWriteTimeUtc == file.LastWriteTimeUtc;

                if (!alreadySent)
                {
                    var request = new AnalyseFileRequest(
                        Guid.NewGuid(),
                        file.FullName,
                        file.Length,
                        file.LastWriteTimeUtc);

                    await toAnalysis.WriteAsync(request, cancellationToken);
                    _sentRequests[file.FullName] = request;
                }
            }

            if (!persistentData.Samples.TryGetValue(file.FullName, out var known)
                || known.Length != file.Length
                || known.LastWriteTimeUtc != file.LastWriteTimeUtc)
            {
                known = new SampleRecord
                {
                    Length = file.Length,
                    LastWriteTimeUtc = file.LastWriteTimeUtc,
                };

                persistentData.Samples[file.FullName] = known;
                Console.WriteLine($"Neues oder geändertes Sample: {file.FullName}");
            }

            known.ContentHash ??= await TryComputeContentHashAsync(
                file.FullName, cancellationToken);
        }

        // Gelöschte Dateien entfernen (auch alle, die nicht mehr im gewählten Sample-Root liegen)
        foreach (var path in persistentData.Samples.Keys.Where(path => !existingFiles.Contains(path)).ToList())
        {
            persistentData.Samples.Remove(path);
            _sentRequests.Remove(path);
            Console.WriteLine($"Sample entfernt: {path}");
        }

        var duplicates = persistentData.Samples
            .Where(sample => sample.Value.ContentHash is not null)
            .GroupBy(sample => sample.Value.ContentHash)
            .Where(group => group.Count() > 1);

        foreach (var group in duplicates)
        {
            var paths = group.Select(sample => sample.Key);
            Console.WriteLine($"Identische Samples: {string.Join(", ", paths)}");
        }
        // TODO: Regelmäßig wiederholen, nicht nur bei UpdateSampleRoot
        // return Task.CompletedTask;
    }

    private Task SendPlotUpdate(RequestPlotUpdate request, CancellationToken cancellationToken)
    {
        // TODO:
        // 1. Kopie der Analyseergebnisse standardisieren (Mittelwert 0, Varianz 1 pro Feature)
        // 2. Mit request.Weights wichten
        // 3. Parallel: UMAP → 2D-Koordinaten und die request.NearestNeighboursCount nächsten Nachbarn je Sample
        Send(new UpdatePlotVariables(new Dictionary<FileIdentifier, (double x, double y)>(),
                                     new Dictionary<FileIdentifier, (FileIdentifier, double)[]>()));
        return Task.CompletedTask;
    }

    private void Send(IDataControl2UI message)
    {
        if (!datacontrol2ui.TryWrite(message))
        {
            // if writing did not work, trying again or something else can be handled here
            Console.WriteLine($"Nachricht an die UI konnte nicht gesendet werden: {message.GetType().Name}");
        }
    }


    private static async Task<string?> TryComputeContentHashAsync(
        string path, CancellationToken cancellationToken)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var hash = await SHA256.HashDataAsync(stream, cancellationToken);
            return Convert.ToHexString(hash);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Datei konnte nicht gelesen werden: {path} ({exception.Message})");
            return null;
        }
    }
}
