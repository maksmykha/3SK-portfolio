using Avalonia;
using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK;

internal static class Program
{
    [STAThread]
    public static async Task Main(string[] args)
    {
        var channel = Channel.CreateUnbounded<IDataControlMessage>();
        var dataControl = new DataControl(channel.Reader);

        Task processing = dataControl.RunAsync(CancellationToken.None);

        await channel.Writer.WriteAsync(new UpdateSampleRoot("/Users/maksmykha/Downloads/cbbk - 2 - Witches Drumkit"));
        channel.Writer.Complete();

        await processing;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect();
}
