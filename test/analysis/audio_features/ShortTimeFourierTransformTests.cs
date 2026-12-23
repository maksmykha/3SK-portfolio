using _3SK.ANALYSIS;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

[Collection("Analysis")]
[Trait("UserStory", "SimilarityVisualization")]
public class ShortTimeFourierTransformTests
{
    public static double[] FourierEvaluationHelper(double[] coefficients)
    {
        if (coefficients.Length == 0)
            return [];

        var terms = new List<(int Harmonic, bool IsCosine, double Amplitude)>();
        for (int coefficientIndex = 1; coefficientIndex < coefficients.Length; coefficientIndex++)
        {
            if (coefficients[coefficientIndex] == 0)
                continue;

            terms.Add((
                (coefficientIndex + 1) / 2,
                coefficientIndex % 2 == 1,
                coefficients[coefficientIndex]));
        }

        var result = new double[coefficients.Length];
        for (int sampleIndex = 0; sampleIndex < result.Length; sampleIndex++)
        {
            double angle = 2.0 * Math.PI * sampleIndex / result.Length;
            double value = coefficients[0];

            foreach (var (harmonic, isCosine, amplitude) in terms)
            {
                double termAngle = harmonic * angle;
                value += amplitude * (isCosine ? Math.Cos(termAngle) : Math.Sin(termAngle));
            }

            result[sampleIndex] = value;
        }

        return result;
    }

    [Fact]
    public void EmptyAndZeroSignalsProduceZeroValues()
    {
        AssertAnalyzesTo([], 44100, 1, 1, [0.0]);
        AssertAnalyzesTo([], 44100, 100, 100, new double[100 * 100]);
        AssertAnalyzesTo([0.0], 44100, 1, 1, [0.0]);
        AssertAnalyzesTo([0.0], 44100, 64, 1234, new double[64 * 1234]);
    }

    [Fact]
    public void ConstantComponentIsExcludedAsDc()
    {
        var samples = CreateFourierSamples(4096, (0, 7.0));

        AssertAnalyzesTo(samples, 4096, 1, 1, [0.0]);
    }

    [Fact]
    public void FrequenciesAtAudibleRangeLimitsAreIncludedAndOutsideFrequenciesExcluded()
    {
        const int lowSampleCount = 4096;
        var lowFrequencySamples = CreateFourierSamples(
            lowSampleCount,
            (CosineCoefficientIndex(19), 1.0),
            (CosineCoefficientIndex(20), 1.0),
            (CosineCoefficientIndex(21), 1.0));

        AssertAnalyzesTo(
            lowFrequencySamples,
            lowSampleCount,
            1,
            1,
            [2.0 / MelScaleHandler.HzSizeOfMelBin(0, 1)]);

        const int highSampleCount = 4096;
        var highFrequencySamples = CreateFourierSamples(
            highSampleCount,
            (CosineCoefficientIndex(1000), 1.0),
            (CosineCoefficientIndex(1001), 1.0));

        AssertAnalyzesTo(
            highFrequencySamples,
            81920,
            1,
            1,
            [1.0 / MelScaleHandler.HzSizeOfMelBin(0, 1)]);
    }

    [Fact]
    public void CoefficientsAreGroupedByHarmonicFrequencyAndMagnitude()
    {
        var samples = FourierEvaluationHelper([17.0, 0.0, -3.0, 2.0]);
        var expected = new double[42];
        expected[0] = 3.0 / MelScaleHandler.HzSizeOfMelBin(0, 42);
        expected[1] = 2.0 / MelScaleHandler.HzSizeOfMelBin(1, 42);

        AssertAnalyzesTo(samples, 180, 1, 42, expected);
    }

    [Fact]
    public void SameHarmonicCosineAndSineContributeSeparateMagnitudes()
    {
        var samples = FourierEvaluationHelper([0.0, 3.0, 4.0, 0.0]);
        var expected = 7.0 / MelScaleHandler.HzSizeOfMelBin(0, 1);

        AssertAnalyzesTo(samples, 80, 1, 1, [expected]);
    }

    [Fact]
    public void EvenLengthNyquistCosineIsIncludedOnce()
    {
        var samples = FourierEvaluationHelper([0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 2.0]);
        var expected = 2.0 / MelScaleHandler.HzSizeOfMelBin(0, 1);

        AssertAnalyzesTo(samples, 160, 1, 1, [expected]);
    }

    [Fact]
    public void OddLengthSegmentMapsItsHighestPositiveHarmonic()
    {
        var samples = FourierEvaluationHelper([0.0, 0.0, 0.0, 3.0, 0.0]);
        var expected = 3.0 / MelScaleHandler.HzSizeOfMelBin(0, 1);

        AssertAnalyzesTo(samples, 100, 1, 1, [expected]);
    }

    [Fact]
    public void NegativeCoefficientsContributeByMagnitudeInEachTimeSegment()
    {
        var firstSegment = FourierEvaluationHelper([17.0, 0.0, 3.0, 2.0]);
        var secondSegment = FourierEvaluationHelper([9.0, 0.0, -4.0, 5.0]);
        var thirdSegment = FourierEvaluationHelper([-4.0, 0.0, -7.0, -2.0]);
        var samples = firstSegment
            .Concat(secondSegment)
            .Concat(thirdSegment)
            .ToArray();

        var expected = new double[42 * 3];
        expected[0] = 3.0 / MelScaleHandler.HzSizeOfMelBin(0, 42);
        expected[1] = 2.0 / MelScaleHandler.HzSizeOfMelBin(1, 42);
        expected[42] = 4.0 / MelScaleHandler.HzSizeOfMelBin(0, 42);
        expected[43] = 5.0 / MelScaleHandler.HzSizeOfMelBin(1, 42);
        expected[84] = 7.0 / MelScaleHandler.HzSizeOfMelBin(0, 42);
        expected[85] = 2.0 / MelScaleHandler.HzSizeOfMelBin(1, 42);

        AssertAnalyzesTo(samples, 180, 3, 42, expected);
    }

    [Fact]
    public void FrequenciesImmediatelyAroundMelBinBoundaryGoToAdjacentBins()
    {
        const int sampleCount = 65536;
        const int frequencyResolution = 42;
        double firstBoundaryHz = MelScaleHandler.MelToHz(
            MelScaleHandler.StartMelOfMelBin(1, frequencyResolution));
        Assert.True(79 < firstBoundaryHz && firstBoundaryHz < 80);

        var samples = CreateFourierSamples(
            sampleCount,
            (CosineCoefficientIndex(79), 1.0),
            (CosineCoefficientIndex(80), 1.0));

        var expected = new double[frequencyResolution];
        expected[0] = 1.0 / MelScaleHandler.HzSizeOfMelBin(0, frequencyResolution);
        expected[1] = 1.0 / MelScaleHandler.HzSizeOfMelBin(1, frequencyResolution);

        AssertAnalyzesTo(samples, sampleCount, 1, frequencyResolution, expected);
    }

    [Fact]
    public void UnevenSampleCountGivesRemainderToEarlierTimeSegments()
    {
        var firstSegment = FourierEvaluationHelper([0.0, 1.0, 0.0]);
        var secondSegment = FourierEvaluationHelper([0.0, 2.0, 0.0]);
        var thirdSegment = FourierEvaluationHelper([0.0, 3.0]);
        var samples = firstSegment
            .Concat(secondSegment)
            .Concat(thirdSegment)
            .ToArray();

        var expected = new[]
        {
            1.0 / MelScaleHandler.HzSizeOfMelBin(0, 1),
            2.0 / MelScaleHandler.HzSizeOfMelBin(0, 1),
            3.0 / MelScaleHandler.HzSizeOfMelBin(0, 1)
        };

        AssertAnalyzesTo(samples, 120, 3, 1, expected);
    }

    [Fact]
    public void EmptyTimeSegmentsPreserveOutputShape()
    {
        AssertAnalyzesTo([2.0, -3.0], 120, 3, 1, [0.0, 0.0, 0.0]);
    }

    [Fact]
    public void EightSeparatedTonesPopulateTheirCorrespondingMelBins()
    {
        int[] frequencies = [100, 600, 1500, 2500, 4000, 7000, 11000, 15000];
        var coefficients = frequencies
            .Select(frequency => (CosineCoefficientIndex(frequency), 1.0))
            .ToArray();
        var samples = CreateFourierSamples(30000, coefficients);

        var expected = Enumerable.Range(0, frequencies.Length)
            .Select(bin => 1.0 / MelScaleHandler.HzSizeOfMelBin((uint)bin, 8))
            .ToArray();

        AssertAnalyzesTo(samples, 30000, 1, 8, expected);
    }

    [Fact]
    public void RejectsZeroResolutions()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ShortTimeFourierTransform.Parameter
            {
                TemporalResolution = 0,
                FrequencyResolution = 1
            });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ShortTimeFourierTransform.Parameter
            {
                TemporalResolution = 1,
                FrequencyResolution = 0
            });
    }

    [Fact]
    public void RejectsNonRawAudioInput()
    {
        var input = new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.ShortTimeFourierTransform,
            CreatedWithParameters = new ShortTimeFourierTransform.Parameter
            {
                TemporalResolution = 1,
                FrequencyResolution = 1
            },
            ResultValues = []
        };
        var parameter = new ShortTimeFourierTransform.Parameter
        {
            TemporalResolution = 1,
            FrequencyResolution = 1
        };

        Assert.Throws<ArgumentException>(() => ShortTimeFourierTransform.Analyze(input, parameter));
    }

    [Fact]
    public void RejectsIncompatibleParameterType()
    {
        var input = CreateInput([], 44100);
        var parameter = new RawAudioMetaDataParameters { SampleRate = 44100 };

        Assert.Throws<ArgumentException>(() => ShortTimeFourierTransform.Analyze(input, parameter));
    }

    [Fact]
    public void RejectsZeroSampleRate()
    {
        var input = CreateInput([1.0], 0);
        var parameter = new ShortTimeFourierTransform.Parameter
        {
            TemporalResolution = 1,
            FrequencyResolution = 1
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => ShortTimeFourierTransform.Analyze(input, parameter));
    }

    [Fact]
    public void RejectsResultDimensionsTooLargeForArray()
    {
        var input = CreateInput([], 44100);
        var parameter = new ShortTimeFourierTransform.Parameter
        {
            TemporalResolution = uint.MaxValue,
            FrequencyResolution = 1
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => ShortTimeFourierTransform.Analyze(input, parameter));
    }

    private static double[] CreateFourierSamples(
        int sampleCount,
        params (int CoefficientIndex, double Amplitude)[] coefficients)
    {
        var values = new double[sampleCount];
        foreach (var (coefficientIndex, amplitude) in coefficients)
            values[coefficientIndex] = amplitude;

        return FourierEvaluationHelper(values);
    }

    private static int CosineCoefficientIndex(int harmonic) => 2 * harmonic - 1;

    private static FeatureResult CreateInput(
        double[] samples,
        uint sampleRate)
    {
        return new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            CreatedWithParameters = new RawAudioMetaDataParameters { SampleRate = sampleRate },
            ResultValues = samples
        };
    }

    private static void AssertAnalyzesTo(
        double[] samples,
        uint sampleRate,
        uint temporalResolution,
        uint frequencyResolution,
        double[] expected)
    {
        var parameter = new ShortTimeFourierTransform.Parameter
        {
            TemporalResolution = temporalResolution,
            FrequencyResolution = frequencyResolution
        };

        var result = ShortTimeFourierTransform.Analyze(
            CreateInput(samples, sampleRate),
            parameter);

        Assert.Equal(IAudioFeature.Enum.ShortTimeFourierTransform, result.ResultOfFeature);
        Assert.Same(parameter, result.CreatedWithParameters);
        Assert.Equal(parameter.GetResultDimension(), (uint)result.ResultValues.Length);
        Assert.Equal(expected.Length, result.ResultValues.Length);

        for (int i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], result.ResultValues[i], precision: 8);
    }
}
