using Avalonia.Controls;
using Avalonia.LogicalTree;
using ScottPlot.Avalonia;
using _3SK.DATA_CONTROL;
using _3SK.UI;
using Xunit;

namespace TESTS._3SK.UI.FRONTEND;

[Collection("Avalonia UI")]
public sealed class SampleCategoryTests
{
    private static FileIdentifier Sample(params string[] parts) =>
        new() { FullPath = Path.Combine([Path.GetTempPath(), .. parts]) };

    // Namen wie in echten Drumkits; erkannt wird nur an ganzen Wörtern
    [Theory]
    [InlineData("Kick - Beach leak.wav", SampleCategory.Kick)]
    [InlineData("808 Kick Hard.wav", SampleCategory.Kick)]
    [InlineData("BD_01.wav", SampleCategory.Kick)]
    [InlineData("Snare - A$AP.wav", SampleCategory.SnareAndClap)]
    [InlineData("big_clap_02.wav", SampleCategory.SnareAndClap)]
    [InlineData("Hi Hat - Tommy.wav", SampleCategory.HatsAndCymbals)]
    [InlineData("Open Hat - Leader 1.wav", SampleCategory.HatsAndCymbals)]
    [InlineData("hihat_closed.wav", SampleCategory.HatsAndCymbals)]
    [InlineData("Crash 3.wav", SampleCategory.HatsAndCymbals)]
    [InlineData("TR808 long.wav", SampleCategory.BassAnd808)]
    [InlineData("808s - Glide.wav", SampleCategory.BassAnd808)]
    [InlineData("Reese Bass C.wav", SampleCategory.BassAnd808)]
    [InlineData("Perc - Growing Up.wav", SampleCategory.Percussion)]
    [InlineData("shaker loop.wav", SampleCategory.Percussion)]
    [InlineData("what a subtle tomorrow.wav", SampleCategory.Other)]
    [InlineData("@PRODBY.XERO + OH (25).wav", SampleCategory.Other)]
    [InlineData("icon - where we left off 150 BMIN.wav", SampleCategory.Other)]
    public void FileNameDecidesTheCategory(string fileName, SampleCategory expected) =>
        Assert.Equal(expected, SampleCategories.Classify(Sample("pack", fileName)));

    // Nur nummerierte Dateien: Dann zählt der Ordner, in dem sie liegen
    [Fact]
    public void FolderNameIsUsedWhenTheFileNameSaysNothing()
    {
        Assert.Equal(SampleCategory.SnareAndClap, SampleCategories.Classify(Sample("Pack", "Snares", "07.wav")));
        Assert.Equal(SampleCategory.HatsAndCymbals,
            SampleCategories.Classify(Sample("Pack", "Hi Hats", "Dark", "07.wav")));
        Assert.Equal(SampleCategory.Kick, SampleCategories.Classify(Sample("Snares", "Kick 1.wav")));
        Assert.Equal(SampleCategory.Other, SampleCategories.Classify(Sample("Pack", "Loops", "07.wav")));
    }

    // Standardmäßig aus. Eingeschaltet: eine Punktwolke pro Art in eigener Farbe, dazu eine Legende mit Anzahl;
    // ausgeschaltet: alle Punkte in der Akzentfarbe des Themes und keine Legende
    [Fact]
    public Task MapColorsSamplesByTypeAndShowsALegend() =>
        AvaloniaTestSession.Dispatch(() =>
        {
            var center = new CenterArea2DPlot(5);
            center.UpdatePlot(new()
            {
                [Sample("Kick 1.wav")] = (0, 0),
                [Sample("Kick 2.wav")] = (1, 0),
                [Sample("Snare 1.wav")] = (0, 1),
                [Sample("Pad.wav")] = (1, 1)
            }, new());
            center.SetShowSampleNames(false);
            var content = Assert.IsType<Grid>(center.Child);
            var plot = Assert.IsType<AvaPlot>(content.Children[0]).Plot;
            var legend = Assert.IsType<Border>(content.Children[^1]);
            Assert.Single(plot.GetPlottables().OfType<ScottPlot.Plottables.Scatter>());
            Assert.False(legend.IsVisible);
            Assert.False(new UIState().ColorByCategory);

            center.SetColorByCategory(true);

            var scatters = plot.GetPlottables().OfType<ScottPlot.Plottables.Scatter>().ToArray();
            Assert.Equal(3, scatters.Length);
            Assert.Equal(3, scatters.Select(scatter => scatter.Color.ToHex()).Distinct().Count());
            Assert.True(legend.IsVisible);
            var legendTexts = legend.GetLogicalDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
            Assert.Contains("Kick", legendTexts);
            Assert.Contains("2", legendTexts);
            Assert.Contains("Snare & clap", legendTexts);
            Assert.Contains("Other", legendTexts);
            Assert.DoesNotContain("Percussion", legendTexts);

            center.SetColorByCategory(false);
            Assert.Single(plot.GetPlottables().OfType<ScottPlot.Plottables.Scatter>());
            Assert.False(legend.IsVisible);
        });
}
