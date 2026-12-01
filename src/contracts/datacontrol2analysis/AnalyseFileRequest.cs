namespace _3SK.CONTRACTS;

///     Request to analyse a file.
public sealed record AnalyseFileRequest(
    Guid RequestId,
    string FullPath,
    long Length,
    DateTime LastWriteTimeUtc);