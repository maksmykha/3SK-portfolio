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
}