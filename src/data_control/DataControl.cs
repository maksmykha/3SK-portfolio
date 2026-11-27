using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace _3SK.DATA_CONTROL;

public class DataControl
{
    private readonly ChannelReader<IDataControlMessage> _inbox;

    public DataControl(ChannelReader<IDataControlMessage> inbox)
    {
        _inbox = inbox;
    }


    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await foreach (var message in _inbox.ReadAllAsync(cancellationToken))
        {
            if (message is UpdateSampleRoot update)
            {
                Console.WriteLine($"Neuer Sample-Ordner: {update.SampleRootPath}");
            }
        }
    }
}