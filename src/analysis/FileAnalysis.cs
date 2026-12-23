using _3SK.DATA_CONTROL;

namespace _3SK.ANALYSIS;

// Orchestriert die Analyse einer WAV- oder MP3-Datei. Normalisierte Mono-Rohdaten bilden den ersten Eintrag
// im Template. Die konfigurierten Verfahren können Rohdaten oder ein früheres Ergebnis verwenden,
// etwa das Amplitudenprofil für die Transientenanalyse. Nur die Merkmalsvektoren gehen an DataControl.
public static class FileAnalysis
{
    public static FeatureTemplate AnalyzeFile(FileIdentifier file)
    {
        // Der Reader begrenzt schon beim Lesen die Länge, damit lange Aufnahmen weder unnötig
        // Arbeitsspeicher belegen noch die Kosten der nachfolgenden Transformationen erhöhen.
        var (rawAudioData, sampleRate) = FileReader.ReadRawAudioData(file, WavFileReader.MaxDuration);

        // Ohne Audiodaten lassen sich keine Features berechnen (z. B. leere oder abgeschnittene Datei)
        if (rawAudioData.Length == 0)
        {
            throw new InvalidDataException($"Die Datei enthält keine Audiodaten: {file.FullPath}");
        }

        var template = new FeatureTemplate();
        template.AddResult(IAudioFeature.Enum.RawAudioData, new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            CreatedWithParameters = new RawAudioMetaDataParameters { SampleRate = sampleRate },
            ResultValues = rawAudioData
        });

        foreach (var (feature, parameters) in FeatureTemplate.AnalysisQueue)
        {
            var (requiredInput, analyze) = IAudioFeature.GetDefinitionOf(feature);
            var input = template.GetInput(feature, requiredInput);
            template.AddResult(feature, analyze(input, parameters));
        }

        template.BuildResult();
        return template;
    }
}
