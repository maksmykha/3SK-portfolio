using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

// Nur die Nachrichtenschleife von DataControl greift auf die Aufträge zu.
internal sealed class AnalysisRequestQueue(ChannelWriter<AnalyseFileRequest>? output)
{
    private const int MaxRequestsInFlight = 64;
    // Aufträge bleiben registriert, bis ihre Antwort kommt oder die Datei sich ändert. Fehlgeschlagene Inhalte
    // merkt sich danach die Bibliothek (PersistentData.FailedAnalyses).
    private readonly Dictionary<string, AnalyseFileRequest> requestsByPath = new();
    // Nur Ergebnisse dieser Aufträge fehlen noch für den nächsten Plot.
    private readonly HashSet<Guid> openRequestIds = new();
    private readonly Queue<AnalyseFileRequest> waitingRequests = new();
    private int requestsInFlight;

    public int OpenCount => openRequestIds.Count;
    public bool HasPending => OpenCount > 0;

    public bool RegisterResponse(Guid requestId)
    {
        // Auch die Antwort auf einen veralteten Auftrag gibt einen Platz frei.
        requestsInFlight = Math.Max(0, requestsInFlight - 1);
        return openRequestIds.Remove(requestId);
    }

    public bool TryAcceptResult(string path, Guid requestId)
    {
        if (!requestsByPath.TryGetValue(path, out var request) || request.RequestId != requestId)
        {
            return false;
        }

        Forget(path);
        return true;
    }

    // Vergisst den Auftrag für eine Datei, z. B. weil sie gelöscht oder geändert wurde. Eine spätere Antwort
    // darauf wird ignoriert, und auf das Ergebnis wird nicht mehr gewartet.
    public void Forget(string path)
    {
        if (requestsByPath.Remove(path, out var request))
        {
            openRequestIds.Remove(request.RequestId);
        }
    }

    // Bereits verschickte Aufträge belegen auch beim Bibliothekswechsel einen Platz bis zu ihrer Antwort.
    public void Clear()
    {
        requestsByPath.Clear();
        openRequestIds.Clear();
        waitingRequests.Clear();
    }

    // Verschickt wartende Aufträge, bis MaxRequestsInFlight unterwegs sind
    public void Dispatch()
    {
        while (output is not null
               && requestsInFlight < MaxRequestsInFlight
               && waitingRequests.TryPeek(out var request))
        {
            // Inzwischen verworfen (Datei gelöscht, geändert oder Ordner gewechselt): nicht mehr verschicken
            if (!openRequestIds.Contains(request.RequestId))
            {
                waitingRequests.Dequeue();
                continue;
            }

            // Der Channel ist unbounded (Program.cs), TryWrite scheitert also nur, wenn er geschlossen ist
            if (!output.TryWrite(request))
            {
                break;
            }

            waitingRequests.Dequeue();
            requestsInFlight++;
            Console.WriteLine($"Analyseauftrag versendet: {request.FullPath}");
        }
    }

    // Erstellt Analyseaufträge nur für Inhalte, zu denen noch kein Ergebnis vorliegt, deren Analyse nicht schon
    // fehlgeschlagen ist (failedHashes) und für die noch kein gültiger Auftrag existiert. Verschickt werden sie
    // über Dispatch.
    public void ScheduleMissing(
        IReadOnlyDictionary<string, SampleRecord> samples,
        IReadOnlyDictionary<string, Dictionary<string, double[]>> analysisResults,
        CancellationToken cancellationToken,
        IReadOnlySet<string>? failedHashes = null)
    {
        if (output is null)
        {
            return;
        }

        var pendingHashes = new HashSet<string>();

        // Aufträge zu gelöschten oder seitdem geänderten Dateien vergessen, die Antwort wäre veraltet.
        // Die übrigen sind noch unterwegs, für ihre Inhalte wird nichts neu angefordert.
        foreach (var (path, request) in requestsByPath.ToArray())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!samples.TryGetValue(path, out var sample)
                || sample.ContentHash is null
                || sample.Length != request.Length
                || sample.LastWriteTimeUtc != request.LastWriteTimeUtc)
            {
                Forget(path);
                continue;
            }

            pendingHashes.Add(sample.ContentHash);
        }

        foreach (var (path, sample) in samples)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (sample.ContentHash is not { } hash)
            {
                continue;
            }

            // Schon analysiert, oder derselbe Inhalt (Duplikat) ist bereits in Arbeit
            if (analysisResults.ContainsKey(hash) || failedHashes?.Contains(hash) == true)
            {
                continue;
            }

            if (pendingHashes.Contains(hash))
            {
                continue;
            }

            var request = new AnalyseFileRequest(
                Guid.NewGuid(),
                path,
                sample.Length,
                sample.LastWriteTimeUtc);

            waitingRequests.Enqueue(request);
            openRequestIds.Add(request.RequestId);
            requestsByPath[path] = request;
            pendingHashes.Add(hash);
        }

        Dispatch();
    }
}
