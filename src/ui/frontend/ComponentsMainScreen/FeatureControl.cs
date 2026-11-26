using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;

namespace _3SK.UI;
public class FeatureControl : UserControl
{
    private string featureName = "";
    // one Feature with Featue Name and slider 
    public FeatureControl(string name)
    {
        featureName = name;
        var featureBorder = new Border
        {
            BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Margin = new Thickness(8),
            Child = createGrid()
        };
        Content = featureBorder;
    }

    private Grid createGrid()
    {
        var featureGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto, *")
        };

        var featureNameBlock = new TextBlock
        {
            Width = 120,
            Text = featureName,
            // Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            // Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(featureNameBlock, 0);
        featureGrid.Children.Add(featureNameBlock);

        var slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = 50,          // Startwert
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };
        Grid.SetColumn(slider, 1);
        featureGrid.Children.Add(slider);

        return featureGrid;
    }
}