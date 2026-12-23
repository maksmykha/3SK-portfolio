namespace _3SK.ANALYSIS;

public class DiscreteWaveletTransform : IAudioFeature
{
    public static FeatureResult Analyze(FeatureResult input, IFeatureParameter parameter)
    {
        if(input.ResultOfFeature != GetInput())
        {
            throw new ArgumentException($"The provided input is from {input.ResultOfFeature} and not from {GetInput()} as required");
        }

        if(parameter.GetType() != typeof(Parameter))
        {
            throw new ArgumentException($"The provided parameter are of type {parameter.GetType()} and not {typeof(Parameter)} as required");
        }

        if(input.CreatedWithParameters is not RawAudioMetaDataParameters audioMetadata)
        {
            throw new ArgumentException($"The provided input metadata are of type {input.CreatedWithParameters.GetType()} and not {typeof(RawAudioMetaDataParameters)} as required");
        }

        ArgumentOutOfRangeException.ThrowIfZero(audioMetadata.SampleRate);

        var dwtParameter = (Parameter)parameter;
        uint resultDimension = dwtParameter.GetResultDimension();
        if(resultDimension > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), "The requested result is too large to represent as an array.");
        }

        var inputSamples = input.ResultValues;
        ulong snippetCount = GetSnippetCount(inputSamples.Length, audioMetadata.SampleRate);
        if(snippetCount > (ulong)Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(input), "The input would produce too many snippets to process.");
        }

        int segmentResolution = (int)dwtParameter.SegmentResolution;
        int cellsPerSnippet = (int)(((1UL << segmentResolution) - 1));
        int averagedSegmentsCount = (int)dwtParameter.AveragedSegmentsCount;
        var resultValues = new double[(int)resultDimension];
        ulong snippetsPerGroup = snippetCount / dwtParameter.AveragedSegmentsCount;
        ulong groupsWithExtraSnippet = snippetCount % dwtParameter.AveragedSegmentsCount;

        // Die Abschnitte werden in chronologischen Gruppen gemittelt. Jede Gruppe addiert ihre Energien
        // direkt in einen eigenen Ergebnisbereich, ohne Zwischenergebnis je Abschnitt oder gemeinsamen Lock.
        Parallel.For(0, averagedSegmentsCount, AnalysisParallelism.Options, groupIndex =>
        {
            ulong snippetsInGroup = snippetsPerGroup + ((ulong)groupIndex < groupsWithExtraSnippet ? 1UL : 0UL);
            if(snippetsInGroup == 0)
            {
                return;
            }

            var groupCells = resultValues.AsSpan(groupIndex * cellsPerSnippet, cellsPerSnippet);
            ulong firstSnippetIndex = (ulong)groupIndex * snippetsPerGroup +
                Math.Min((ulong)groupIndex, groupsWithExtraSnippet);
            ulong endSnippetIndex = firstSnippetIndex + snippetsInGroup;

            for(ulong snippetIndex = firstSnippetIndex; snippetIndex < endSnippetIndex; snippetIndex++)
            {
                AccumulateSnippetCellEnergies(
                    inputSamples,
                    snippetIndex,
                    audioMetadata.SampleRate,
                    segmentResolution,
                    groupCells);
            }

            for(int cellIndex = 0; cellIndex < groupCells.Length; cellIndex++)
            {
                groupCells[cellIndex] /= snippetsInGroup;
            }
        });

        return new FeatureResult()
        {
            ResultOfFeature = IAudioFeature.Enum.DiscreteWaveletTransform,

            CreatedWithParameters = parameter,

            ResultValues = resultValues,
        };
    }

    public static IAudioFeature.Enum GetIdentity() => IAudioFeature.Enum.DiscreteWaveletTransform;

    public static IAudioFeature.Enum GetInput() => IAudioFeature.Enum.RawAudioData;

    private static ulong GetSnippetCount(int sampleCount, uint sampleRate)
    {
        if(sampleCount == 0)
        {
            return 0;
        }

        ulong snippetRate = (ulong)AudioKnowledge.MinAudibleHz;
        // Aufrunden schließt einen letzten unvollständigen Abschnitt ein. Seine fehlenden Werte bleiben beim Kopieren null.
        ulong scaledSampleCount = (ulong)sampleCount * snippetRate;
        return (scaledSampleCount + sampleRate - 1) / sampleRate;
    }

    private static long GetSnippetBoundary(ulong snippetIndex, uint sampleRate)
    {
        double boundary = (double)snippetIndex * sampleRate / AudioKnowledge.MinAudibleHz;
        double roundedBoundary = Math.Round(boundary, MidpointRounding.ToEven);
        if(roundedBoundary > long.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(snippetIndex), "The snippet boundary is too large to represent.");
        }

        return (long)roundedBoundary;
    }

    private static void AccumulateSnippetCellEnergies(
        double[] inputSamples,
        ulong snippetIndex,
        uint sampleRate,
        int segmentResolution,
        Span<double> cellEnergies)
    {
        long snippetStart = GetSnippetBoundary(snippetIndex, sampleRate);
        long snippetEnd = GetSnippetBoundary(snippetIndex + 1, sampleRate);
        long snippetLength = snippetEnd - snippetStart;
        if(snippetLength < 0 || snippetLength > Array.MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(snippetIndex), "The snippet is too large to represent as an array.");
        }

        var approximation = new double[(int)snippetLength];
        int availableStart = (int)Math.Min(snippetStart, inputSamples.Length);
        int availableEnd = (int)Math.Min(snippetEnd, inputSamples.Length);
        int availableSampleCount = Math.Max(0, availableEnd - availableStart);
        if(availableSampleCount > 0)
        {
            Array.Copy(inputSamples, availableStart, approximation, 0, availableSampleCount);
        }

        // Die Haar-Zerlegung bildet je Paar Summe (grobe Form) und Differenz (Detail), geteilt durch √2.
        // Nur die Summen werden erneut zerlegt. Quadrierte Koeffizienten ergeben die Energie beim Einsortieren.
        int stageCount = segmentResolution - 1;
        var detailCoefficients = new double[stageCount][];
        var assignedDetailCounts = new int[stageCount];

        for(int stageIndex = 0; stageIndex < stageCount; stageIndex++)
        {
            int coefficientCount = approximation.Length / 2 + approximation.Length % 2;
            var nextApproximation = new double[coefficientCount];
            var details = new double[coefficientCount];
            double scale = 1.0 / Math.Sqrt(2.0);

            for(int coefficientIndex = 0; coefficientIndex < coefficientCount; coefficientIndex++)
            {
                int firstSampleIndex = coefficientIndex * 2;
                double firstSample = approximation[firstSampleIndex];
                bool hasSecondSample = firstSampleIndex + 1 < approximation.Length;
                double secondSample = hasSecondSample ? approximation[firstSampleIndex + 1] : 0.0;

                nextApproximation[coefficientIndex] = (firstSample + secondSample) * scale;
                details[coefficientIndex] = (firstSample - secondSample) * scale;
            }

            detailCoefficients[stageIndex] = details;
            assignedDetailCounts[stageIndex] = details.Length - (approximation.Length % 2);
            approximation = nextApproximation;
        }

        cellEnergies[0] += SumSquared(approximation);
        int outputCellOffset = 1;

        for(int stageIndex = stageCount - 1; stageIndex >= 0; stageIndex--)
        {
            int cellCount = (int)(1UL << (segmentResolution - stageIndex - 1));
            AddDetailEnergiesToCells(
                detailCoefficients[stageIndex],
                assignedDetailCounts[stageIndex],
                cellEnergies.Slice(outputCellOffset, cellCount));
            outputCellOffset += cellCount;
        }
    }

    private static void AddDetailEnergiesToCells(
        double[] coefficients,
        int assignedCoefficientCount,
        Span<double> cells)
    {
        int coefficientsPerCell = assignedCoefficientCount / cells.Length;
        int cellsWithExtraCoefficient = assignedCoefficientCount % cells.Length;
        int coefficientOffset = 0;

        for(int cellIndex = 0; cellIndex < cells.Length; cellIndex++)
        {
            int coefficientCount = coefficientsPerCell + (cellIndex < cellsWithExtraCoefficient ? 1 : 0);
            for(int coefficientIndex = coefficientOffset; coefficientIndex < coefficientOffset + coefficientCount; coefficientIndex++)
            {
                double coefficient = coefficients[coefficientIndex];
                cells[cellIndex] += coefficient * coefficient;
            }

            coefficientOffset += coefficientCount;
        }
    }

    private static double SumSquared(double[] values)
    {
        double sum = 0;
        foreach(double value in values)
        {
            sum += value * value;
        }

        return sum;
    }

    public class Parameter : IFeatureParameter
    {

        // Bestimmt die Anzahl der Zeit-Frequenz-Zellen je 50-ms-Abschnitt (2^Auflösung − 1).
        public required uint SegmentResolution
        {
            get;
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                ArgumentOutOfRangeException.ThrowIfGreaterThan(value, (uint)32);
                field = value;
            }
        }

        // Anzahl aufeinanderfolgender Gruppen, deren Zellenergien getrennt gemittelt werden.
        public required uint AveragedSegmentsCount
        {
            get;
            init
            {
                ArgumentOutOfRangeException.ThrowIfZero(value);
                field = value;
            }
        }

        public IAudioFeature.Enum GetFeature() => GetIdentity();

        public uint GetResultDimension()
        {
            ulong cellsPerSnippet = (1UL << (int)SegmentResolution) - 1;
            ulong resultDimension = checked(cellsPerSnippet * AveragedSegmentsCount);
            if(resultDimension > uint.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(AveragedSegmentsCount), "The requested result dimension exceeds the supported range.");
            }

            return (uint)resultDimension;
        }
    }
}