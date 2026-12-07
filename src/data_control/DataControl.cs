using System.Threading.Channels;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;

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
                         ChannelWriter<IDataControl2UI>  datacontrol2ui)
{
    private PersistentData persistentData = new();

    /// <summary>
    /// Läuft, bis die UI ihren Sender mit Complete() schließt oder abgebrochen wird.
    /// Speichert beim Beenden und schließt danach den Sender zur UI.
    /// </summary>
    public async Task Run(CancellationToken cancellationToken = default)
    {
        // analysis usage ...

        var exampleFile = new FileIdentifier();

        // start the analysis in a seperate thread
        Task<FeatureTemplate> exampleEnalysisThread = Task.Run(() => FileAnalysis.AnalyzeFile(exampleFile));

        // do something while the analysis runs

        // wait for the analysis thread to finish
        FeatureTemplate exampleResult = await exampleEnalysisThread;

        // get the numbers per feature dictionary
        var numbersDict = exampleResult.Result;

        // get the numbers for one feature
        if(numbersDict.TryGetValue(IAudioFeature.Enum.ShortTimeFourierTransform, out var numbersSTFT))
        {
            Console.WriteLine(numbersSTFT[0]);
        }


        // ... analysis usage


        persistentData = PersistentData.LoadOrCreate();

        try
        {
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

                    persistentData.SampleRoot = updateSampleRootMsg.SampleRootPath;
                    await RescanSampleRoot(cancellationToken);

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
                    Send(new SendUIState(persistentData.UIState!));

                    break;

                case RequestPlotUpdate requestPlotUpdateMsg:

                    await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);

                    break;
            }
        }
    }

    /// <summary>
    /// Gleicht den Sample-Root mit den bekannten Samples ab: neue und geänderte Dateien werden eingetragen,
    /// gelöschte entfernt.
    /// </summary>
    private Task RescanSampleRoot(CancellationToken cancellationToken)
    {
        var sampleRoot = persistentData.SampleRoot;
        if (sampleRoot is null || !sampleRoot.Exists)
        {
            Console.WriteLine($"Sample-Ordner nicht gefunden: {sampleRoot}");
            return Task.CompletedTask;
        }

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

            var isUnchanged = persistentData.Samples.TryGetValue(file.FullName, out var known)
                              && known.Length == file.Length
                              && known.LastWriteTimeUtc == file.LastWriteTimeUtc;
            if (isUnchanged)
            {
                continue;
            }

            persistentData.Samples[file.FullName] = new SampleRecord
            {
                Length = file.Length,
                LastWriteTimeUtc = file.LastWriteTimeUtc,
            };

            // TODO: Analyseauftrag für diese Datei an die Analyse schicken, sobald der Channel dafür existiert
            Console.WriteLine($"Neues oder geändertes Sample: {file.FullName}");
        }

        // Gelöschte Dateien entfernen (auch alle, die nicht mehr im gewählten Sample-Root liegen)
        foreach (var path in persistentData.Samples.Keys.Where(path => !existingFiles.Contains(path)).ToList())
        {
            persistentData.Samples.Remove(path);
            Console.WriteLine($"Sample entfernt: {path}");
        }

        // TODO: Duplikate erkennen (Feature 3), z. B. über einen Inhalts-Hash
        // TODO: Regelmäßig wiederholen, nicht nur bei UpdateSampleRoot
        return Task.CompletedTask;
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
}
