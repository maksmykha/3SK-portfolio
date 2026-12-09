namespace _3SK.ANALYSIS;

// Wie viele Threads die Parallel.For-Schleifen innerhalb eines Features nutzen dürfen.
// Analysiert 3SK schon mehrere Dateien gleichzeitig (ein Worker pro Prozessorkern, siehe Program), sind alle Kerne
// ausgelastet; zusätzliche parallele Schleifen in jedem Worker würden sich dann nur gegenseitig ausbremsen
// (gemessen: 4x langsamer). Program setzt deshalb MaxDegreeOfParallelism = 1, sobald es mehrere Worker gibt.
// Wird nur eine Datei analysiert (z. B. in Tests), laufen die Schleifen wie gewohnt parallel.
public static class AnalysisParallelism
{
    public static ParallelOptions Options { get; set; } = new();
}
