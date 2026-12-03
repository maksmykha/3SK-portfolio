using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using UmapDemo;
using System;
using System.IO;
using System.Linq;

namespace UmapViewer;

public class App : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = ThemeVariant.Default;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow();
            desktop.MainWindow = window;

            string csvPath = Path.Combine(AppContext.BaseDirectory, "vektoren_300x25.csv");
            float[][] vectors = VektorInput.LeseVektoren(csvPath);
            string[][] metadata = File.ReadLines(csvPath)
                .Skip(1)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Split(',', 3))
                .ToArray();

            float[][] embedding = Map.Berechne(vectors, dimensionen: 2, nachbarn: 20);

            string[] featureNames = VektorInput.LeseFeatureNamen(csvPath, ueberspringeSpalten: 2);

            // Set the data in the UI
            window.SetData(
                embedding,
                vectors,
                metadata.Select(row => row[0]).ToArray(),
                featureNames);

            // Set the feature names in the UI    
            window.SetFeatures(featureNames);
            
        }

        base.OnFrameworkInitializationCompleted();
    }
}
