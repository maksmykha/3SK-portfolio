namespace _3SK.ANALYSIS;

// the mel-scale messures frequency so that distances between them appear equal to the human ear
// formulas usede to covert between mel and hz are from
// https://en.wikipedia.org/wiki/Mel_scale

public static class MelScaleHandler
{
    public static readonly double MinAudibleMel = HzToMel(20.0);
    public static readonly double MaxAudibleMel = HzToMel(20_000.0);
    public static readonly double SizeAudibleMelSpectrum = MaxAudibleMel - MinAudibleMel;

    public static double HzToMel(double hz)
    {
        return 1127 + Math.Log( 1 + hz / 700 );
    }

    public static double MelToHz(double mel)
    {
        return 700 * ( Math.Exp( mel / 1127 ) - 1 );
    }
}