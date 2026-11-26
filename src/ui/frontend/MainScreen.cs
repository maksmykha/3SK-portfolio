using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;

public class MainScreen : UserControl
{
    private const string TopBarColor = "#333333";
    private const string SidebarColor = "#252526";
    private const string ContentColor = "#1e1e1e";

    public MainScreen(int val)
    {
        Content = CreateLayout();
    }

    private static DockPanel CreateLayout()
    {
        var rootDock = new DockPanel();
        var topBar = CreateTopBar();
        DockPanel.SetDock(topBar, Dock.Top);
        rootDock.Children.Add(topBar);
        rootDock.Children.Add(CreateMainArea());

        return rootDock;
    }

    private static Border CreateTopBar()
    {
        return new Border
        {
            Background = Brush.Parse(TopBarColor),
            Height = 40,
            Child = new TextBlock
            {
                Text = "  Top toolbar / menu",
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    private static Grid CreateMainArea()
    {
        var mainGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("250, 4, *, 4, 200")
        };

        AddToColumn(mainGrid, CreateSidebar("Left"), 0);
        AddToColumn(mainGrid, CreateSplitter(), 1);
        AddToColumn(mainGrid, CreateCenterArea(), 2);
        AddToColumn(mainGrid, CreateSplitter(), 3);
        AddToColumn(mainGrid, CreateSidebar("Right"), 4);

        return mainGrid;
    }

    private static void AddToColumn(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static Border CreateSidebar(string label)
    {
        return new Border
        {
            Background = Brush.Parse(SidebarColor),
            Child = new TextBlock
            {
                Text = label,
                Foreground = Brushes.White,
                Margin = new Thickness(10)
            }
        };
    }

    private static GridSplitter CreateSplitter()
    {
        return new GridSplitter
        {
            Background = Brush.Parse(ContentColor),
            ResizeDirection = GridResizeDirection.Columns
        };
    }

    private static Border CreateCenterArea()
    {
        return new Border
        {
            Background = Brush.Parse(ContentColor),
            Child = new TextBlock
            {
                Text = "Main window (Editor)",
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }
}