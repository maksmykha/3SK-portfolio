namespace _3SK.ANALYSIS;

// Gleich breite Mel-Bänder ergeben schmalere Hertz-Intervalle bei tiefen und breitere bei hohen Frequenzen.
// Die STFT nutzt diese Einteilung, um Frequenzabstände näher an der Hörwahrnehmung abzubilden.
// https://de.wikipedia.org/wiki/Mel-Skala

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

        if(mel1 == mel2) return 0;

        var (mel_small, mel_big) = mel1 < mel2 ? (mel1, mel2) : (mel2, mel1);

        var (hz_small, hz_big) = (MelToHz(mel_small), MelToHz(mel_big));

        return hz_big - hz_small;
    }

    public static double StartMelOfMelBin(uint binIdx, uint binCount)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(binIdx, binCount);

        return MinAudibleMel + SizeAudibleMelSpectrum * binIdx / binCount;
    }

    // Die Breite hängt vom Bandindex ab und dient als Normierung für die aufsummierten Frequenzanteile.
    public static double HzSizeOfMelBin(uint binIdx, uint binCount)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(binIdx, binCount);

        var mel_start = StartMelOfMelBin(binIdx, binCount);

        var mel_end   = StartMelOfMelBin(binIdx+1, binCount);

        return HzDifferenceBetweenMel(mel_start, mel_end);
    }

    public static double StartHzOfMelBin(uint binIdx, uint binCount)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(binIdx, binCount);

        var mel_start = StartMelOfMelBin(binIdx, binCount);

        return MelToHz(mel_start);
    }
}