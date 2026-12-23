namespace _3SK.ANALYSIS;

// 3SK parallelisiert vorrangig über Dateien. Bei mehreren Analyse-Workern begrenzt Program
// die Schleifen in jedem Verfahren auf einen Ausführungspfad, damit sie nicht um dieselben Kerne konkurrieren.
// Bei Einzelanalysen, etwa in Tests, darf das Verfahren seine Arbeit selbst parallelisieren.
public static class AnalysisParallelism
{
    public static ParallelOptions Options { get; set; } = new();
}
