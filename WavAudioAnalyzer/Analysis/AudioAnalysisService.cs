using WavAudioAnalyzer.Audio;
using System.Numerics;

namespace WavAudioAnalyzer.Analysis;

public sealed class AudioAnalysisService
{
    private const int MaximumTimeResolution = 200;
    private const int MaximumFrequencyResolution = 256;
    private const int MaximumPitchCount = 64;
    private const double MinimumStftFrequencyHz = 20;
    private const double MaximumStftFrequencyHz = 20_000;

    public VolumeProfileResult AnalyzeVolumeProfile(AudioFile audioFile, VolumeProfileParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(audioFile);
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.SamplingRate <= 0 || parameters.SamplingRate > 2_000)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), "Das Intervall muss zwischen 1 und 2.000 ms liegen.");
        }

        var intervalCount = (int)Math.Ceiling(
            AudioSettings.MaximumDurationSeconds * 1_000 / parameters.SamplingRate);
        var decibels = new float[intervalCount];
        for (var interval = 0; interval < intervalCount; interval++)
        {
            var start = (int)Math.Round(
                interval * (double)AudioSettings.AnalysisSampleRate * parameters.SamplingRate / 1_000);
            var end = Math.Min(
                (int)Math.Round((interval + 1) * (double)AudioSettings.AnalysisSampleRate *
                                parameters.SamplingRate / 1_000),
                audioFile.Samples.Length);
            var sumSquares = 0.0;
            for (var index = start; index < end; index++)
            {
                sumSquares += audioFile.Samples[index] * audioFile.Samples[index];
            }

            var sampleCount = end - start;
            var rms = sampleCount == 0 ? 0 : Math.Sqrt(sumSquares / sampleCount);
            decibels[interval] = rms <= 0 ? -120f : (float)Math.Max(-120, 20 * Math.Log10(rms));
        }

        var values = parameters.Normalize
            ? NormalizeDecibels(decibels)
            : decibels;
        if (parameters.Derivative)
        {
            var derivative = new float[values.Length];
            for (var index = 1; index < values.Length; index++)
            {
                derivative[index] = values[index] - values[index - 1];
            }

            values = derivative;
        }

        return new VolumeProfileResult(values, parameters.Normalize, parameters.Derivative);
    }

    public StftResult AnalyzeStft(AudioFile audioFile, StftParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(audioFile);
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.TimeResolution is < 1 or > MaximumTimeResolution ||
            parameters.FrequencyResolution is < 1 or > MaximumFrequencyResolution)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), "Die Auflösung muss zwischen 1 und 200 Zeit- sowie 1 und 256 Frequenzbereichen liegen.");
        }

        var values = new float[parameters.TimeResolution * parameters.FrequencyResolution];
        var frequencyRangesHz = new (double LowerHz, double UpperHz)[
            parameters.TimeResolution, parameters.FrequencyResolution];
        var sampleCount = audioFile.Samples.Length;
        for (var time = 0; time < parameters.TimeResolution; time++)
        {
            var start = time * sampleCount / parameters.TimeResolution;
            var end = (time + 1) * sampleCount / parameters.TimeResolution;
            var segment = audioFile.Samples.AsSpan(start, end - start);
            var fftSize = NextPowerOfTwo(Math.Max(2, segment.Length));
            var magnitudes = FourierTransform.GetMagnitudes(segment, fftSize);
            var binWidth = AudioSettings.AnalysisSampleRate / (double)fftSize;
            var minimumMel = HertzToMel(MinimumStftFrequencyHz);
            var maximumMel = HertzToMel(MaximumStftFrequencyHz);

            for (var frequency = 0; frequency < parameters.FrequencyResolution; frequency++)
            {
                var lowerMel = minimumMel + (maximumMel - minimumMel) *
                    frequency / parameters.FrequencyResolution;
                var upperMel = minimumMel + (maximumMel - minimumMel) *
                    (frequency + 1) / parameters.FrequencyResolution;
                var lowerHz = MelToHertz(lowerMel);
                var upperHz = MelToHertz(upperMel);
                frequencyRangesHz[time, frequency] = (lowerHz, upperHz);

                var binStart = Math.Max(1, (int)Math.Ceiling(lowerHz / binWidth));
                var binEnd = Math.Min(magnitudes.Length, (int)Math.Ceiling(upperHz / binWidth));
                var sum = 0.0;
                for (var bin = binStart; bin < binEnd; bin++)
                {
                    sum += magnitudes[bin];
                }

                var count = binEnd - binStart;
                values[time * parameters.FrequencyResolution + frequency] =
                    count == 0 ? 0 : (float)(sum / count);
            }
        }

        return new StftResult(
            parameters.TimeResolution,
            parameters.FrequencyResolution,
            values,
            frequencyRangesHz);
    }

    private static double HertzToMel(double frequencyHz) =>
        2_595 * Math.Log10(1 + frequencyHz / 700);

    private static double MelToHertz(double mel) =>
        700 * (Math.Pow(10, mel / 2_595) - 1);

    public WaveletResult AnalyzeWavelet(AudioFile audioFile, WaveletParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(audioFile);
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.FrequencyLowerBound <= 0 ||
            parameters.FrequencyUpperBound < parameters.FrequencyLowerBound ||
            parameters.FrequencyUpperBound > AudioSettings.AnalysisSampleRate / 2)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), "Die Frequenzgrenzen müssen gültig sein und unterhalb der Nyquist-Frequenz liegen.");
        }

        var frameLength = Math.Max(2,
            (int)Math.Round((double)AudioSettings.AnalysisSampleRate / parameters.FrequencyLowerBound));
        var frameCount = (int)Math.Ceiling(audioFile.Samples.Length / (double)frameLength);
        var fftSize = NextPowerOfTwo(frameLength);
        var bandFrequencies = new List<float>();
        for (var level = 1; level <= BitOperations.Log2((uint)fftSize); level++)
        {
            var centerFrequency = (float)(AudioSettings.AnalysisSampleRate / Math.Pow(2, level + 1));
            if (centerFrequency >= parameters.FrequencyLowerBound &&
                centerFrequency <= parameters.FrequencyUpperBound)
            {
                bandFrequencies.Add(centerFrequency);
            }
        }

        bandFrequencies.Sort();
        var values = new float[frameCount * bandFrequencies.Count];
        var levelFrequencies = Enumerable.Range(1, BitOperations.Log2((uint)fftSize))
            .ToDictionary(level => level,
                level => (float)(AudioSettings.AnalysisSampleRate / Math.Pow(2, level + 1)));

        for (var frame = 0; frame < frameCount; frame++)
        {
            var frameSamples = new float[fftSize];
            var start = frame * frameLength;
            var available = Math.Min(frameLength, audioFile.Samples.Length - start);
            audioFile.Samples.AsSpan(start, available).CopyTo(frameSamples);

            var approximation = frameSamples;
            var level = 1;
            while (approximation.Length > 1)
            {
                var halfLength = approximation.Length / 2;
                var nextApproximation = new float[halfLength];
                var details = new float[halfLength];
                var detailSquares = 0.0;
                for (var index = 0; index < halfLength; index++)
                {
                    var first = approximation[index * 2];
                    var second = approximation[index * 2 + 1];
                    nextApproximation[index] = (first + second) * 0.70710678f;
                    details[index] = (first - second) * 0.70710678f;
                    detailSquares += details[index] * details[index];
                }

                var centerFrequency = levelFrequencies[level];
                if (centerFrequency >= parameters.FrequencyLowerBound &&
                    centerFrequency <= parameters.FrequencyUpperBound)
                {
                    var bandIndex = bandFrequencies.BinarySearch(centerFrequency);
                    values[frame * bandFrequencies.Count + bandIndex] =
                        (float)Math.Sqrt(detailSquares / details.Length);
                }

                approximation = nextApproximation;
                level++;
            }
        }

        return new WaveletResult(frameCount, bandFrequencies.ToArray(), values);
    }

    public PitchResult AnalyzeDominantPitch(AudioFile audioFile, PitchParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(audioFile);
        ArgumentNullException.ThrowIfNull(parameters);
        if (parameters.PitchCount is < 1 or > MaximumPitchCount)
        {
            throw new ArgumentOutOfRangeException(nameof(parameters), "Die Anzahl der Tonhöhen muss zwischen 1 und 64 liegen.");
        }

        const int timeResolution = 32;
        var segmentLength = (audioFile.Samples.Length + timeResolution - 1) / timeResolution;
        var pitchFftSize = NextPowerOfTwo(segmentLength);
        var pitchScores = new double[pitchFftSize / 2 + 1];
        for (var time = 0; time < timeResolution; time++)
        {
            var start = time * audioFile.Samples.Length / timeResolution;
            var end = (time + 1) * audioFile.Samples.Length / timeResolution;
            var segment = audioFile.Samples.AsSpan(start, end - start);
            var magnitudes = FourierTransform.GetMagnitudes(segment, pitchFftSize);
            var firstBin = Math.Max(1, (int)Math.Ceiling(20.0 * pitchFftSize / AudioSettings.AnalysisSampleRate));
            var lastBin = Math.Min(magnitudes.Length - 2,
                (int)(20_000.0 * pitchFftSize / AudioSettings.AnalysisSampleRate));

            for (var bin = firstBin; bin <= lastBin; bin++)
            {
                if (magnitudes[bin] >= magnitudes[bin - 1] && magnitudes[bin] > magnitudes[bin + 1])
                {
                    pitchScores[bin] += magnitudes[bin];
                }
            }
        }

        var frequencies = pitchScores
            .Select((score, bin) => (score, bin))
            .Where(item => item.score > 0)
            .OrderByDescending(item => item.score)
            .Take(parameters.PitchCount)
            .Select(item => (float)item.bin * AudioSettings.AnalysisSampleRate / pitchFftSize)
            .OrderByDescending(frequency => frequency)
            .ToList();

        while (frequencies.Count < parameters.PitchCount)
        {
            frequencies.Add(0);
        }

        return new PitchResult(frequencies.ToArray());
    }

    public IAnalysisResult Analyze(AudioFile audioFile, AnalysisMethod method, object parameters) =>
        method switch
        {
            AnalysisMethod.VolumeProfile when parameters is VolumeProfileParameters volume =>
                AnalyzeVolumeProfile(audioFile, volume),
            AnalysisMethod.ShortTimeFourierTransform when parameters is StftParameters stft =>
                AnalyzeStft(audioFile, stft),
            AnalysisMethod.DiscreteWaveletTransform when parameters is WaveletParameters wavelet =>
                AnalyzeWavelet(audioFile, wavelet),
            AnalysisMethod.DominantPitchDetection when parameters is PitchParameters pitch =>
                AnalyzeDominantPitch(audioFile, pitch),
            _ => throw new ArgumentException("Die Parameter passen nicht zum gewählten Analyseverfahren.", nameof(parameters))
        };

    private static float[] NormalizeDecibels(float[] values)
    {
        var maximum = values.Max();
        var range = maximum + 120f;
        return values.Select(value => range <= 0 ? 0 : Math.Clamp((value + 120f) / range, 0, 1)).ToArray();
    }

    private static int NextPowerOfTwo(int value)
    {
        var result = 1;
        while (result < value)
        {
            result <<= 1;
        }

        return result;
    }
}
