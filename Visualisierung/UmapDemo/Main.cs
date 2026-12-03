using UmapDemo;


const string csvPfad = "../vektoren_300x25.csv";

// 1. Einlesen
float[][] vektoren = VektorInput.LeseVektoren(csvPfad);

Console.WriteLine($"Vektoren: {vektoren.Length}");
Console.WriteLine($"Dimensionen pro Vektor: {vektoren[0].Length}");
Ausgeben("Erster Vektor:", vektoren[0]);

// 2. UMAP
float[][] embedding = Map.Berechne(vektoren, dimensionen: 2, nachbarn: 20);

Console.WriteLine("UMAP abgeschlossen!");
Console.WriteLine($"Samples: {embedding.Length}");
Console.WriteLine($"Dimensionen: {embedding[0].Length}");
Ausgeben("Erster Eintrag des Embeddings:", embedding[0]);

// 3. Visualisierung
Visualiaze.CreatePlot(embedding);





// Hilfsfunktion für die Konsolenausgabe
static void Ausgeben(string titel, float[] vektor)
{
    Console.WriteLine(titel);
    for (int j = 0; j < vektor.Length; j++)
    {
        Console.WriteLine($"F{j + 1:D2}: {vektor[j]:F5}");
    }
}

static string[] SampleIds(string[] Samples)
{
    string[] sampleIds = new string[Samples.Length];
    for (int i = 0; i < Samples.Length; i++)
    {
        sampleIds[i] = Samples[i];
    }
    return sampleIds;
}