using System;
using UMAP;
namespace UmapDemo;

public static class Map
{
    public static float[][] Berechne(float[][] vektoren, int dimensionen = 2, int nachbarn = 13)
    {
        var umap = new Umap(
            dimensions: dimensionen,
            numberOfNeighbors: nachbarn);

        int epochen = umap.InitializeFit(vektoren);
        Console.WriteLine($"Anzahl der Epochen: {epochen}");

        for (int i = 0; i < epochen; i++)
        {
            umap.Step();
        }

        return umap.GetEmbedding();
    }
}