using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

// Fortschritt eines vom Nutzer ausgelösten Ladevorgangs oder einer angeforderten Plot-Berechnung.
// Solange er läuft, bekommt die UI Fortschrittsmeldungen und sperrt die Bedienung, bis Finished kommt.
// Nur die Nachrichtenschleife von DataControl greift darauf zu.
internal sealed class LoadingProgress(ChannelWriter<IDataControl2UI> toUI)
{
    public bool IsActive { get; private set; }

    // Während des Ladevorgangs beantwortete Aufträge, für die Anzeige "x von y analysiert"
    private int completed;

    private LoadingPhase lastPhase;
    private long lastSentAt;

    // Beginnt einen Ladevorgang. Beendet wird er in Report, sobald keine Analyse mehr offen ist.
    public void Begin()
    {
        IsActive = true;
        completed = 0;
        Send(LoadingPhase.Scanning, 0, 0, force: true);
    }

    // Wie Begin, aber ohne Meldung, und ein laufender Ladevorgang wird nicht neu gestartet
    public void BeginSilentlyIfInactive()
    {
        if (!IsActive)
        {
            IsActive = true;
            completed = 0;
        }
    }

    public void CountResponse()
    {
        if (IsActive)
        {
            completed++;
        }
    }

    // Meldet der UI den Stand der Analyse. Ist nichts mehr offen, ist der Ladevorgang beendet.
    public void Report(int openRequests)
    {
        if (!IsActive)
        {
            return;
        }

        if (openRequests > 0)
        {
            Send(LoadingPhase.Analysing, completed, completed + openRequests);
            return;
        }

        IsActive = false;
        Send(LoadingPhase.Finished, completed, completed, force: true);
    }

    // Meldet nur, wenn gerade ein Ladevorgang läuft
    public void SendIfActive(LoadingPhase phase, int completedItems, int total, bool force = false)
    {
        if (IsActive)
        {
            Send(phase, completedItems, total, force);
        }
    }

    // Höchstens alle 100 ms eine Meldung pro Phase, damit die UI bei tausenden Dateien nicht mit Nachrichten
    // überschwemmt wird. Phasenwechsel und Abschluss (force) werden immer gemeldet.
    private void Send(LoadingPhase phase, int completedItems, int total, bool force = false)
    {
        var now = Environment.TickCount64;
        if (!force && phase == lastPhase && now - lastSentAt < 100)
        {
            return;
        }

        lastPhase = phase;
        lastSentAt = now;
        toUI.SendToUI(new SendLoadingProgress(phase, completedItems, total));
    }
}

internal static class UIChannelExtensions
{
    public static void SendToUI(this ChannelWriter<IDataControl2UI> toUI, IDataControl2UI message)
    {
        if (!toUI.TryWrite(message))
        {
            // Der Channel ist unbounded (Program.cs), TryWrite scheitert also nur, wenn er geschlossen ist,
            // d. h. die UI beendet sich gerade. Erneut versuchen bringt dann nichts.
            Console.WriteLine($"Nachricht an die UI konnte nicht gesendet werden: {message.GetType().Name}");
        }
    }
}
