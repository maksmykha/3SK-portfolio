using System.Globalization;
using System;
using System.IO;
using System.Linq;



namespace UmapDemo;

public static class VektorInput
{
    // ueberspringeSpalten = Spalten am Anfang, die keine Features sind (z. B. ID, Label)
    public static float[][] LeseVektoren(string pfad, int ueberspringeSpalten = 2)
    {
        string[] zeilen = File.ReadAllLines(pfad);
        int dimensionen = zeilen[0].Split(',').Length - ueberspringeSpalten;

        return zeilen
            .Skip(1) // Header überspringen
            .Where(z => !string.IsNullOrWhiteSpace(z))
            .Select(z => LeseZeile(z, ueberspringeSpalten, dimensionen))
            .ToArray();
    }

    private static float[] LeseZeile(string zeile, int ueberspringeSpalten, int dimensionen)
    {
        string[] spalten = zeile.Split(',');
        var vektor = new float[dimensionen];

        for (int j = 0; j < dimensionen; j++)
        {
            vektor[j] = float.Parse(spalten[j + ueberspringeSpalten], CultureInfo.InvariantCulture);
        }

        return vektor;
    }
    
    public static string[] LeseFeatureNamen(
        string csvPfad,
        int ueberspringeSpalten)
    {
        // Nur die erste Zeile lesen
        string header = File.ReadLines(csvPfad).First();

        // Spaltennamen trennen
        string[] columns = header.Split(',');

        // Sample_ID und Gruppe überspringen
        return columns
            .Skip(ueberspringeSpalten)
            .Select(name => name.Trim())
            .ToArray();
    }

}