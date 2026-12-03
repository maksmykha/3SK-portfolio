namespace _3SK.ANALYSIS;

// the mel-scale messures frequency so that distances between them appear equal to the human ear
// formulas usede to covert between mel and hz are from
// https://en.wikipedia.org/wiki/Mel_scale

public static class MelScaleHandler
{
    public static readonly double MinAudibleMel = HzToMel(AudioKnowledge.MinAudibleHz);
    public static readonly double MaxAudibleMel = HzToMel(AudioKnowledge.MaxAudibleHz);
    public static readonly double SizeAudibleMelSpectrum = MaxAudibleMel - MinAudibleMel;

    public static double HzToMel(double hz)
    {
        return 1127.0 * Math.Log( 1 + ( hz / 700.0 ) );
    }

    public static double MelToHz(double mel)
    {
        return 700.0 * ( Math.Exp( mel / 1127.0 ) - 1 );
    }

    public static double HzDifferenceBetweenMel(double mel1, double mel2)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mel1);
        ArgumentOutOfRangeException.ThrowIfNegative(mel2);

        // if the difference is 0 in mel, it is also 0 in hz
        if(mel1 == mel2) return 0;

        // sort the input in size
        var (mel_small, mel_big) = mel1 < mel2 ? (mel1, mel2) : (mel2, mel1);

        var (hz_small, hz_big) = (MelToHz(mel_small), MelToHz(mel_big));

        return hz_big - hz_small;
    }

    public static double HzDifferenceOfMelBin(uint binIdx, uint binCount)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(binIdx, binCount);

        var mel_start = MinAudibleMel + SizeAudibleMelSpectrum * binIdx / binCount;
        var mel_end   = MinAudibleMel + SizeAudibleMelSpectrum * (binIdx + 1) / binCount;

        return HzDifferenceBetweenMel(mel_start, mel_end);
    }
}