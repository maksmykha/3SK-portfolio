/*
    Das wäre die zugehörige Klasse zum Testen der Klasse Analysis
*/
using _3SK.ANALYSIS;
using _3SK.DATA_CONTROL;
using NAudio.Wave;
using Xunit;

namespace TESTS._3SK.ANALYSIS;

public sealed class AnalysisTests
{
    [Fact]
    public void FileAnalysisReturnsTheConfiguredFeaturesInOrder()
    {
        const int sampleRate = 44100;
        var path = Path.Combine(Path.GetTempPath(), $"3sk-analysis-{Guid.NewGuid():N}.wav");
        try
        {
            var samples = Sine(440, 2, sampleRate).ResultValues.Select(value => (float)value).ToArray();
            using (var writer = new WaveFileWriter(path, WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, 1)))
            {
                writer.WriteSamples(samples, 0, samples.Length);
            }

            var result = FileAnalysis.AnalyzeFile(new FileIdentifier { FullPath = path }).Result;

            Assert.Equal(FeatureTemplate.AnalysisQueue.Select(step => step.Feature), result.Keys);
            // Auf einen Frequenz-Bin genau (lange Signale werden in Blöcken von DominantPitchDetection.MaxFrameLength analysiert)
            var binWidth = (double)sampleRate / DominantPitchDetection.MaxFrameLength;
            Assert.InRange(result[IAudioFeature.Enum.DominantPitchDetection][0], 440 - binWidth, 440 + binWidth);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static FeatureResult Sine(double hz, double seconds, uint sampleRate)
    {
        var samples = new double[(int)(seconds * sampleRate)];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = Math.Sin(2 * Math.PI * hz * i / sampleRate);
        }

        return new FeatureResult
        {
            ResultOfFeature = IAudioFeature.Enum.RawAudioData,
            CreatedWithParameters = new RawAudioMetaDataParameters { SampleRate = sampleRate },
            ResultValues = samples
        };
    }

    // 2 Sekunden bei 44,1 kHz sind länger als ein Block, die Spektren der Blöcke werden gemittelt
    [Fact]
    public void DominantPitchDetectionFindsFrequencyOfSine()
    {
        var parameter = new DominantPitchDetection.Parameter { NumberOfDominantPitches = 3 };

        var pitches = DominantPitchDetection.Analyze(Sine(440, 2, 44100), parameter).ResultValues;

        Assert.Equal(3, pitches.Length);
        // Die stärkste Frequenz liegt höchstens einen Bin neben 440 Hz (Abstand der Bins: 44100 / MaxFrameLength Hz)
        var binWidth = 44100.0 / DominantPitchDetection.MaxFrameLength;
        Assert.InRange(pitches[0], 440 - binWidth, 440 + binWidth);
        // Keine gespiegelten Frequenzen aus der zweiten Hälfte des Spektrums
        Assert.All(pitches, pitch => Assert.InRange(pitch, 0, 44100 / 2.0));
    }

    [Fact]
    public void ShortTimeFourierTransformPutsSineIntoMatchingMelBand()
    {
        var parameter = new ShortTimeFourierTransform.Parameter { TemporalResolution = 5, FrequencyResolution = 30 };

        var bands = ShortTimeFourierTransform.Analyze(Sine(1000, 2, 44100), parameter).ResultValues;

        Assert.Equal((int)parameter.GetResultDimension(), bands.Length);
        Assert.All(bands, value => Assert.True(double.IsFinite(value)));

        // In jedem Zeitabschnitt ist das Band mit 1 kHz das stärkste
        var expectedBand = (int)((MelScaleHandler.HzToMel(1000) - MelScaleHandler.MinAudibleMel)
                                 / MelScaleHandler.SizeAudibleMelSpectrum * 30);
        for (var segment = 0; segment < 5; segment++)
        {
            var segmentBands = bands.AsSpan(segment * 30, 30).ToArray();
            Assert.Equal(expectedBand, Array.IndexOf(segmentBands, segmentBands.Max()));
        }
    }
}
