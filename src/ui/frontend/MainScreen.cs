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

        AddToColumn(mainGrid, CreateLeftSidebar(), 0);
        AddToColumn(mainGrid, CreateSplitter(), 1);
        AddToColumn(mainGrid, CreateCenterArea(), 2);
        AddToColumn(mainGrid, CreateSplitter(), 3);
        AddToColumn(mainGrid, CreateRightSidebar(), 4);

        return mainGrid;
    }

    private static void AddToColumn(Grid grid, Control control, int column)
    {
        Grid.SetColumn(control, column);
        grid.Children.Add(control);
    }

    private static Border CreateLeftSidebar()
    {
        return new LeftSidebar();
        // var content = new StackPanel
        // {
        //     Children = 
        //     {
        //         new TextBlock{
        //         Margin = new Thickness(10)
        //         },
        //         new PathInputField(),
        //         new FeatureControl("Fourier Analysis"),
        //         new FeatureControl("Length"),
        //     }
        // };
        // return CreateSidebarBorder(content);
    }
    private static Border CreateRightSidebar()
    {
        var content = new StackPanel
        {
            Children = 
            {
                new TextBlock{
                Margin = new Thickness(10)
                },
                new PathInputField(),
                new FeatureControl("Fourier Analysis"),
                new FeatureControl("Length"),
            }
        };
        return CreateSidebarBorder(content);
    }


    private static Border CreateSidebarBorder(StackPanel content)
    {
        return new Border
        {
            Background = ThemeResources.GetBrush("SystemControlBackgroundAltMediumBrush"),
            BorderBrush = ThemeResources.GetBrush("SystemControlForegroundBaseMediumBrush"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Child = content
        };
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

    private static CenterArea2DPlot CreateCenterArea()
    {
        return new CenterArea2DPlot();
    }
}