namespace _3SK.CONTRACTS;

// Worker übernehmen RequestId und Dateipfad aus dem Auftrag. So kann DataControl
// Antworten auf inzwischen ersetzte Aufträge verwerfen.
public interface IAnalysis2DataControl;

// Die Schlüssel sind die Enum-Namen der Verfahren und entsprechen den Namen in Bibliothek und Gewichtung.
public sealed record AnalyseFileSucceeded(Guid RequestId,
                                          string FullPath,
                                          IReadOnlyDictionary<string, double[]> Result) : IAnalysis2DataControl;

// Ein Dateifehler beendet nur den zugehörigen Auftrag. Error enthält den Grund für die Diagnose.
public sealed record AnalyseFileFailed(Guid RequestId, string FullPath, string Error) : IAnalysis2DataControl;
