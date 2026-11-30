using System.Threading.Channels;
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
                    Send(new SendUIState());

                    break;

                case RequestPlotUpdate requestPlotUpdateMsg:

                    await SendPlotUpdate(requestPlotUpdateMsg, cancellationToken);

                    break;
            }
        }
    }

    private Task RescanSampleRoot(CancellationToken cancellationToken)
    {
        // TODO:
        // 1. Alle Sample-Dateien im Sample-Root (rekursiv) auflisten
        // 2. Neue / geänderte Dateien erkennen, Duplikate über einen Inhalts-Hash erkennen
        // 3. Gelöschte Dateien und deren Ergebnisse entfernen
        // 4. Für jede Datei ohne aktuelles Ergebnis einen Analyseauftrag an die Analyse schicken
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
