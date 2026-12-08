using Avalonia.Automation;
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

    public FeatureControl(string name, double weight = 1, string? displayName = null)
    {
        FeatureName = name;
        var featureBorder = new Border
        {
            BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8),
            Margin = new Thickness(8),
            Child = CreateGrid(weight, displayName ?? name)
        };
        Content = featureBorder;
    }

    private Grid CreateGrid(double weight, string displayName)
    {
        var featureGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto, Auto"),
            ColumnDefinitions = new ColumnDefinitions("*, Auto")
        };

        var featureNameBlock = new TextBlock
        {
            Text = displayName,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };
        featureGrid.Children.Add(featureNameBlock);

        var weightLabel = new TextBlock
        {
            Text = $"{weight:0.##}×",
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(weightLabel, 1);
        featureGrid.Children.Add(weightLabel);

        slider = new Slider
        {
            Minimum = 0,
            Maximum = Math.Max(2, weight),
            Value = weight,
            SmallChange = 0.1,
            LargeChange = 0.5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        };
        AutomationProperties.SetName(slider, displayName);
        slider.ValueChanged += (_, _) =>
        {
            weightLabel.Text = $"{slider.Value:0.##}×";
            WeightChanged?.Invoke(this, slider.Value);
        };
        Grid.SetRow(slider, 1);
        Grid.SetColumnSpan(slider, 2);
        featureGrid.Children.Add(slider);

        return featureGrid;
    }
}
