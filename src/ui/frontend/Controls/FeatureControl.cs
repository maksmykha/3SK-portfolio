using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;

namespace _3SK.UI;
public class FeatureControl : UserControl
{
    private Slider slider = new();

    public string FeatureName { get; }
    public double Weight => slider.Value;
    public event EventHandler<double>? WeightChanged;

    public FeatureControl(string name, double weight = 50)
    {
        FeatureName = name;
        var featureBorder = new Border
        {
            BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Margin = new Thickness(8),
            Child = CreateGrid(weight)
        };
        Content = featureBorder;
    }

    private Grid CreateGrid(double weight)
    {
        var featureGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto, Auto")
        };

        var featureNameBlock = new TextBlock
        {
            Text = FeatureName,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetRow(featureNameBlock, 0);
        featureGrid.Children.Add(featureNameBlock);

        slider = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Value = Math.Clamp(weight, 0, 100),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        };
        slider.ValueChanged += (_, _) => WeightChanged?.Invoke(this, slider.Value);
        Grid.SetRow(slider, 1);
        featureGrid.Children.Add(slider);

        return featureGrid;
    }
}