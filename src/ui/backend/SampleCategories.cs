using System.Text.RegularExpressions;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

// Art eines Samples, erkannt am Namen. Reihenfolge = feste Farbreihenfolge der Themes (ThemePalette.CategoryColors).
// Nur fünf Arten plus "Other": Auf der Map liegen alle Farben durcheinander, deshalb muss jedes Paar auch bei
// Farbsehschwäche unterscheidbar bleiben; mit mehr Farben ging das in keinem Theme. Clap zählt zur Snare,
// Becken zu den Hats, FX, Vocals, Loops usw. zu "Other".
public enum SampleCategory
{
    Kick,
    SnareAndClap,
    HatsAndCymbals,
    BassAnd808,
    Percussion,
    Other
}

public static class SampleCategories
{
    // Wörter nur als ganze Wörter (auch mit Plural-s), damit z. B. "hat" nicht in "what" und "sub" nicht in
    // "subtle" passt. Zahlen und Trennzeichen wie "_" oder "-" zählen als Wortgrenze.
    private static Regex Words(params string[] words) => new(
        $@"(?<![a-z])(?:{string.Join("|", words)})s?(?![a-z])",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Bei mehreren Treffern gewinnt die erste Art, z. B. ist "808 Kick" ein Kick
    private static readonly (SampleCategory Category, Regex Pattern)[] Patterns =
    [
        (SampleCategory.Kick, Words("kick", "kik", "kck", "bd")),
        (SampleCategory.SnareAndClap, Words("snare", "snr", "sd", "clap", "clp")),
        (SampleCategory.HatsAndCymbals, Words("hi[ -]?hat", "hat", "hh", "cymbal", "cym", "crash", "ride")),
        // 808 darf an Buchstaben hängen ("TR808"), aber nicht an weiteren Ziffern
        (SampleCategory.BassAnd808, new Regex(@"(?<!\d)808(?!\d)|(?<![a-z])(?:bass|sub|reese)s?(?![a-z])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant)),
        (SampleCategory.Percussion, Words("perc", "percussion", "rim", "rimshot", "shaker", "tom", "conga", "bongo",
            "cowbell", "tamb", "tambourine", "clave", "block"))
    ];

    public static string DisplayName(SampleCategory category) => category switch
    {
        SampleCategory.Kick => "Kick",
        SampleCategory.SnareAndClap => "Snare & clap",
        SampleCategory.HatsAndCymbals => "Hats & cymbals",
        SampleCategory.BassAnd808 => "808 & bass",
        SampleCategory.Percussion => "Percussion",
        _ => "Other"
    };

    // Erst der Dateiname; steht dort nichts, die beiden Ordner darüber, weil viele Packs ihre Samples in
    // Ordnern wie "Snares" ablegen und die Dateien nur nummerieren
    public static SampleCategory Classify(FileIdentifier sample)
    {
        if (Match(Path.GetFileNameWithoutExtension(sample.FullPath)) is { } byName)
        {
            return byName;
        }

        var folder = Path.GetDirectoryName(sample.FullPath);
        for (var level = 0; level < 2 && !string.IsNullOrEmpty(folder); level++)
        {
            if (Match(Path.GetFileName(folder)) is { } byFolder)
            {
                return byFolder;
            }

            folder = Path.GetDirectoryName(folder);
        }

        return SampleCategory.Other;
    }

    private static SampleCategory? Match(string name)
    {
        foreach (var (category, pattern) in Patterns)
        {
            if (pattern.IsMatch(name))
            {
                return category;
            }
        }

        return null;
    }
}
