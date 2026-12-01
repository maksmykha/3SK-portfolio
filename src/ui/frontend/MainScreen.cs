using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia;
using Avalonia.Media;

namespace _3SK.UI;

public class MainScreen : UserControl
{
    public MainScreen()
    {
        Content = CreateLayout();
    }

    private static DockPanel CreateLayout()
    {
        var rootDock = new DockPanel();
        var topBar = new TopBar();
        DockPanel.SetDock(topBar, Dock.Top);
        rootDock.Children.Add(topBar);
        rootDock.Children.Add(CreateMainArea());

        return rootDock;
    }

    private static Grid CreateMainArea()
    {
        var mainGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("250, 4, *, 4, 200")
        };

        AddToColumn(mainGrid, new LeftSidebar(), 0);
        AddToColumn(mainGrid, CreateSplitter(), 1);
        AddToColumn(mainGrid, new CenterArea2DPlot(), 2);
        AddToColumn(mainGrid, CreateSplitter(), 3);
        AddToColumn(mainGrid, new RightSidebar(), 4);

        return mainGrid;
    }

    private static void AddToColumn(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    /*
        zum verschieben der sidebars
        und damit beim drüber hovern der rand hervorgehoben wird
    */
    private static GridSplitter CreateSplitter()
    {
        var splitter = new GridSplitter
        {
            Background = Brushes.Transparent,
            ResizeDirection = GridResizeDirection.Columns
        };

        var normalBackground = splitter.Background;
        var hoverBackground = ThemeResources.GetBrush("SystemControlForegroundAccentBrush");
        splitter.PointerEntered += (_, _) => splitter.Background = hoverBackground;
        splitter.PointerExited += (_, _) => splitter.Background = normalBackground;

        return splitter;
    }
}