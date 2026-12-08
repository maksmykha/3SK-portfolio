using _3SK.DATA_CONTROL;

namespace _3SK.ANALYSIS;

// a file analysis thread can be started using this class

public static class FileAnalysis
{
    public static FeatureTemplate AnalyzeFile(FileIdentifier file)
    {
        // step 1 - create a new empty template

        FeatureTemplate template = new();

        // step 2 - read in raw audio data

        (double[]  rawAudioData, uint sampleRate) = WavFileReader.Read(file.FullPath);

        // Ohne Audiodaten lassen sich keine Features berechnen (z. B. leere oder abgeschnittene Datei)
        if (rawAudioData.Length == 0)
        {
            throw new InvalidDataException($"Die Datei enthält keine Audiodaten: {file.FullPath}");
        }

        // step 3 - create a FeatureResult from the data and add it to the template
        
        FeatureResult rawAudioResult = new()
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            
            CreatedWithParameters = new RawAudioMetaDataParameters()
            {
                SampleRate = sampleRate
            },
            
            ResultValues = rawAudioData
        };

        template.TemporaryResults.Add(IAudioFeature.Enum.RawAudioData, rawAudioResult);

        // step 4 - iterate over the features from the template

        foreach (var (feature_enum, feature_parameter) in FeatureTemplate.AnalysisQueue)
        {
            // step 4.1 - find out which input this feature needs

            IAudioFeature.Enum feature_input_enum = IAudioFeature.GetInputOf(feature_enum);

            // step 4.2 - try get the input values from the dictionary
            if(template.TemporaryResults.TryGetValue(feature_input_enum, out FeatureResult? feature_input))
            {
                // step 4.3 - run the analysis of that feature
                var result = IAudioFeature.GetImplementationOf(feature_enum).Invoke(feature_input, feature_parameter);

                // step 4.4 - add the result to the dictionray to the template
                template.TemporaryResults.Add(feature_enum, result);
            }
            else throw new Exception($"The Feature {feature_enum} requires the result of {feature_input_enum} which could not be found in the template yet");
        }

        // step 5 - let the template build it's result for DataControl from the temporary results

        template.BuildResult();

        return template;
    }
}