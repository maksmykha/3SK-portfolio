namespace _3SK.CONTRACTS;

// Antworten der Analyse-Worker auf einen AnalyseFileRequest.
// RequestId und FullPath stammen aus dem Auftrag. Über die RequestId erkennt DataControl Antworten
// zu Dateien, die sich während der Analyse geändert haben.
public interface IAnalysis2DataControl;

// Result: Feature-Name → Werte, aus FeatureTemplate.Result mit dem Enum-Wert als String
public sealed record AnalyseFileSucceeded(Guid RequestId,
                                          string FullPath,
                                          IReadOnlyDictionary<string, double[]> Result) : IAnalysis2DataControl;

public sealed record AnalyseFileFailed(Guid RequestId, string FullPath, string Error) : IAnalysis2DataControl;
