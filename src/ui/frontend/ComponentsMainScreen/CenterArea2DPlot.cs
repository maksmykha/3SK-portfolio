using Avalonia.Controls;
using ScottPlot.Avalonia;
using _3SK.UI.Backend;

namespace _3SK.UI;
public class CenterArea2DPlot : Border
{
    public CenterArea2DPlot()
    {
        var data = new PlotData().GetSampleData();
        var plot = new AvaPlot();
        plot.Plot.Add.Scatter(data.X, data.Y);
        plot.Refresh();
        Child = plot;
    }
}