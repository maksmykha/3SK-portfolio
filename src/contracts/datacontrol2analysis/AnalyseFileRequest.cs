namespace _3SK.CONTRACTS;

// Länge und Änderungszeit beschreiben den beim Scan bekannten Dateistand.
// Die RequestId ordnet die spätere Antwort genau diesem Auftrag zu.
public sealed record AnalyseFileRequest(
    Guid RequestId,
    string FullPath,
    long Length,
    DateTime LastWriteTimeUtc);
