
using System;
using ScottPlot;

namespace UmapDemo;

public static class Visualiaze
{
    public static void CreatePlot(float[][] embedding)
    {
        // 1. Diagramm erstellen
        var plot = new Plot();

        // 2. X- und Y-Koordinaten vorbereiten
        double[] xs = new double[embedding.Length];
        double[] ys = new double[embedding.Length];

        for (int i = 0; i < embedding.Length; i++)
        {
            xs[i] = embedding[i][0];
            ys[i] = embedding[i][1];
        }

        // 3. Punkte zeichnen
        var scatter = plot.Add.ScatterPoints(xs, ys);
        scatter.MarkerSize = 5;

        // 4. Diagramm beschriften
        plot.Title("UMAP: 25D zu 2D");
        plot.XLabel("UMAP 1");
        plot.YLabel("UMAP 2");

        // 5. Diagramm speichern
        plot.SavePng("../umap_plot.png", 1000, 700);

        Console.WriteLine("UMAP-Diagramm gespeichert!");
    }
}
