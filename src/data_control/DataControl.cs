using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

public class DataControl(ChannelReader<IUI2DataControl> ui2datacontrol, 
                         ChannelWriter<IDataControl2UI>  datacontrol2ui)
{

    // other variables

    public async Task Run()
    {
        // ...

        var cancellationToken = new CancellationToken();

        // ...

        // start thread that reacts to ui
        var uiReactor = Task.Run(() => ReactToCommunicationFromUI(cancellationToken));
    }

    public async Task ReactToCommunicationFromUI(CancellationToken cancellationToken)
    {
        await foreach (var message in ui2datacontrol.ReadAllAsync(cancellationToken))
        {
            switch (message)
            {
                case UpdateSampleRoot updateSampleRootMsg:

                    Console.WriteLine(updateSampleRootMsg.SampleRootPath); 

                    // do something 

                    break;
                
                case RequestSampleRoot requestSampleRootMsg:

                    var sampleRoot = /* get sample Root from somewhere*/ new FolderPath();

                    if(!datacontrol2ui.TryWrite(new SendSampleRoot(sampleRoot)))
                    {
                        // if writing did not work, trying again or something else can behandled here
                    }

                    break;

                case SaveUIState saveUIStateMsg:

                    break;

                case RequestUIState requestUIStateMsg:

                    break;

                case RequestPlotUpdate requestPlotUpdateMsg:

                    break;

            }
        }
    }
}