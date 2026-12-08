using System.Threading.Channels;
using _3SK.CONTRACTS;

namespace TESTS._3SK.DATACONTROL;

// DataControl schickt bei jedem UpdateSampleRoot Fortschrittsmeldungen (SendLoadingProgress).
// Tests, die sich nur für die übrigen Nachrichten interessieren, überspringen sie hiermit.
internal static class ProgressFilteringChannelExtensions
{
    public static async Task<IDataControl2UI> ReadIgnoringProgressAsync(
        this ChannelReader<IDataControl2UI> reader, CancellationToken cancellationToken)
    {
        while (true)
        {
            var message = await reader.ReadAsync(cancellationToken);
            if (message is not SendLoadingProgress)
            {
                return message;
            }
        }
    }

    public static bool TryReadIgnoringProgress(this ChannelReader<IDataControl2UI> reader, out IDataControl2UI? message)
    {
        while (reader.TryRead(out message))
        {
            if (message is not SendLoadingProgress)
            {
                return true;
            }
        }

        message = null;
        return false;
    }
}
