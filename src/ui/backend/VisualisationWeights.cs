using System.Collections.ObjectModel;
namespace _3SK.UI;

public class VisualisationWeights
{
    // Enthält die Wichtung pro Analysefeature
    public IReadOnlyDictionary<string, double> FeatureWeights { get; }

    public VisualisationWeights(
        IReadOnlyDictionary<string, double>? featureWeights = null)
    {
        var weights = new Dictionary<string, double>();

        if (featureWeights != null)
        {
            foreach (var (feature, weight) in featureWeights)
            {
                if (!double.IsFinite(weight) || weight < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(featureWeights),
                        "Wichtungen müssen endlich und nicht negativ sein.");
                }

                weights[feature] = weight;
            }
        }

        // Verhindert nachträgliche Änderungen an den Wichtungen
        FeatureWeights = new ReadOnlyDictionary<string, double>(weights);
    }
}