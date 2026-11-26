using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;
public class TopBar : Border
{
    public TopBar()
    {
        // Design und Inhalt direkt im Konstruktor setzen
        // Background = Brush.Parse("#333333");
        Height = 40;
        
        Child = createGrid();
    }

    private Grid createGrid()
    {
        var buttonGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*, *")
        };

        var firstButton = new Button
        {
            Content = "Button 1",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Grid.SetColumn(firstButton, 0);
        buttonGrid.Children.Add(firstButton);

        var secondButton = new Button
        {
            Content = "Button 2",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        Grid.SetColumn(secondButton, 1);
        buttonGrid.Children.Add(secondButton);

        return buttonGrid;
    }
}