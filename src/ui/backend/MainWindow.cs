using System.Threading.Channels;
using _3SK.CONTRACTS;
using Avalonia.Controls;

namespace _3SK.UI;

public partial class MainWindow : Window
{
    private readonly ChannelWriter<IUI2DataControl> ui2datacontrol;
    private readonly ChannelReader<IDataControl2UI> datacontrol2ui;

    public MainWindow(ChannelReader<IDataControl2UI> _datacontrol2ui,
                      ChannelWriter<IUI2DataControl> _ui2datacontrol)
    {
        ui2datacontrol = _ui2datacontrol;
        datacontrol2ui = _datacontrol2ui;

        var cancellationToken = new CancellationToken();

        // start thread that reacts to ui
        var dataControlReactor = Task.Run(() => ReactToCommunicationFromDataControl(cancellationToken));

        Title = "SimpleSampleSeaKing";
        Width = 900;
        Height = 600;

        var startScreen = CreateStartScreen();
        Content = startScreen;
        startScreen.OpenMainWinRequested += (_, _) 
            => Content = CreateMainScreen();
    }

    public async Task ReactToCommunicationFromDataControl(CancellationToken cancellationToken)
    {
        await foreach (var message in datacontrol2ui.ReadAllAsync(cancellationToken))
        {
            switch (message)
            {
                case SendSampleRoot sendSampleRootMsg:

                    break;

                case SendUIState sendUIStateMsg:

                    break;

                case UpdatePlotVariables updatePlotVariablesMsg:

                    break;

            }
        }
    }
}
