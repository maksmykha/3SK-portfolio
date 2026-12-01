using System.Threading.Channels;
using _3SK.CONTRACTS;
using Avalonia.Controls;
using Avalonia.Threading;

namespace _3SK.UI;

public class MainWindow : Window
{
    private readonly ChannelWriter<IUI2DataControl> ui2datacontrol;
    private readonly ChannelReader<IDataControl2UI> datacontrol2ui;

    public MainWindow(ChannelReader<IDataControl2UI> _datacontrol2ui,
                      ChannelWriter<IUI2DataControl> _ui2datacontrol)
    {
        ui2datacontrol = _ui2datacontrol;
        datacontrol2ui = _datacontrol2ui;

        Title = "SimpleSampleSeaKing";
        MinWidth = 900;
        MinHeight = 600;
        WindowState = WindowState.Maximized;

        var state = new UIState();
        var mainScreen = new MainScreen(state, Send);
        Content = mainScreen;

        Closed += (_, _) =>
        {
            var finalState = mainScreen.CaptureState();
            Send(new SaveUIState(finalState));
        };

        Send(new RequestSampleRoot());
        Send(new RequestUIState());
        _ = Task.Run(() => ReactToCommunicationFromDataControl(CancellationToken.None));

        void Send(IUI2DataControl message)
        {
            if (!ui2datacontrol.TryWrite(message))
            {
                throw new InvalidOperationException(
                    $"Could not send {message.GetType().Name} to DataControl.");
            }
        }
    }

    public async Task ReactToCommunicationFromDataControl(CancellationToken cancellationToken)
    {
        await foreach (var message in datacontrol2ui.ReadAllAsync(cancellationToken))
        {
            Dispatcher.UIThread.Post(() => ApplyMessage(message));
        }
    }

    private void ApplyMessage(IDataControl2UI message)
    {
        if (Content is not MainScreen mainScreen)
        {
            return;
        }

        switch (message)
        {
            case SendSampleRoot root:
                mainScreen.SetSampleRoot(root.SampleRootPath.Path);
                break;
            case SendUIState state:
                mainScreen.ApplyState(state.UIState);
                break;
            case UpdatePlotVariables plot:
                mainScreen.UpdatePlot(plot.ScatterPlotData, plot.SortedDistancesPerSample);
                break;
        }
    }
}
