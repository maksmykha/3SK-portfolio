/*
    Das wäre die zugehörige Klasse zum Testen der Klasse DataControl
*/
using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.DATACONTROL;

public sealed class DataControlTests
{
    [Fact]
    public async Task RescanDoesNotQueueUnchangedSampleTwice()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-samples-");

        try
        {
            var samplePath = Path.Combine(folder.FullName, "kick.wav");
            await File.WriteAllBytesAsync(samplePath, [1, 2, 3], cancellationToken);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
            var dataControl = new DataControl(
                fromUi.Reader, toUi.Writer, toAnalysis.Writer);

            var update = new UpdateSampleRoot(new FolderPath { Path = folder.FullName });
            await fromUi.Writer.WriteAsync(update, cancellationToken);
            await fromUi.Writer.WriteAsync(update, cancellationToken);
            fromUi.Writer.Complete();

            await dataControl.ReactToCommunicationFromUI(cancellationToken);

            Assert.True(toAnalysis.Reader.TryRead(out var request));
            Assert.Equal(samplePath, request!.FullPath);
            Assert.Equal(3L, request.Length);
            Assert.False(toAnalysis.Reader.TryRead(out _));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }



    [Fact]
    public async Task MissingFolderDoesNotReplaceCurrentSampleRoot()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-root-");

        try
        {
            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer);

            var validRoot = new FolderPath { Path = folder.FullName };
            var missingRoot = new FolderPath
            {
                Path = Path.Combine(folder.FullName, "missing")
            };

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(validRoot), token);
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(missingRoot), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            fromUi.Writer.Complete();

            await dataControl.ReactToCommunicationFromUI(token);

            Assert.True(toUi.Reader.TryRead(out var response));
            var sampleRoot = Assert.IsType<SendSampleRoot>(response);
            Assert.Equal(validRoot.Path, sampleRoot.SampleRootPath.Path);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}