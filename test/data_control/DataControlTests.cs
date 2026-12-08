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
                fromUi.Reader, toUi.Writer, toAnalysis.Writer, Path.Combine(folder.FullName, "3sk-data"));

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
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));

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

    [Fact]
    public async Task OnlyNewestOfWaitingPlotRequestsIsCalculated()
    {
        var token = TestContext.Current.CancellationToken;
        var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
        var toUi = Channel.CreateUnbounded<IDataControl2UI>();
        var dataControl = new DataControl(fromUi.Reader, toUi.Writer);

        await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
        await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 2), token);
        await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 3), token);
        fromUi.Writer.Complete();

        await dataControl.ReactToCommunicationFromUI(token);

        Assert.True(toUi.Reader.TryRead(out var response));
        Assert.IsType<UpdatePlotVariables>(response);
        Assert.False(toUi.Reader.TryRead(out _));
    }

    [Fact]
    public async Task PlotRequestIsNotSkippedWhenOtherMessageFollows()
    {
        var token = TestContext.Current.CancellationToken;
        var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
        var toUi = Channel.CreateUnbounded<IDataControl2UI>();
        var dataControl = new DataControl(fromUi.Reader, toUi.Writer);

        await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
        await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
        fromUi.Writer.Complete();

        await dataControl.ReactToCommunicationFromUI(token);

        Assert.True(toUi.Reader.TryRead(out var first));
        Assert.IsType<UpdatePlotVariables>(first);
        Assert.True(toUi.Reader.TryRead(out var second));
        Assert.IsType<SendSampleRoot>(second);
    }

    [Fact]
    public async Task PlotUpdateUsesStoredResultsAndShowsDuplicatesOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-plot-");

        try
        {
            string Sample(string name) => Path.Combine(folder.FullName, name);
            await File.WriteAllBytesAsync(Sample("a.wav"), [1], token);
            await File.WriteAllBytesAsync(Sample("a-copy.wav"), [1], token); // Duplikat von a.wav
            await File.WriteAllBytesAsync(Sample("b.wav"), [2], token);
            await File.WriteAllBytesAsync(Sample("c.wav"), [3], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            // Ordner scannen und warten, bis DataControl fertig ist
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadAsync(token));

            // So, als hätte die Analyse geantwortet: a und b liegen dicht beieinander, c weit weg
            dataControl.StoreAnalysisResult(Sample("a.wav"), new Dictionary<string, double[]> { ["Feature"] = [0, 0] });
            dataControl.StoreAnalysisResult(Sample("b.wav"), new Dictionary<string, double[]> { ["Feature"] = [1, 0] });
            dataControl.StoreAnalysisResult(Sample("c.wav"), new Dictionary<string, double[]> { ["Feature"] = [10, 10] });

            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(["a-copy.wav", "b.wav", "c.wav"], plot.ScatterPlotData.Keys.Select(file => file.FileName).Order());
            var (nearestToB, _) = Assert.Single(plot.SortedDistancesPerSample[new FileIdentifier { FullPath = Sample("b.wav") }]);
            Assert.Equal("a-copy.wav", nearestToB.FileName);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void FileIdentifiersWithSamePathAreEqual()
    {
        var path = Path.Combine(Path.GetTempPath(), "kick.wav");
        var a = new FileIdentifier { FullPath = path };
        var b = new FileIdentifier { FullPath = path };
        var other = new FileIdentifier { FullPath = Path.Combine(Path.GetTempPath(), "snare.wav") };

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Equal(0, a.CompareTo(b));
        Assert.NotEqual(a, other);
        Assert.True(a.CompareTo(other) < 0);
        Assert.Equal("kick.wav", a.FileName);

        // Als Dictionary-Schlüssel (wie in UpdatePlotVariables) wird dieselbe Datei wiedergefunden
        var coordinates = new Dictionary<FileIdentifier, (double x, double y)> { [a] = (1, 2) };
        Assert.Equal((1, 2), coordinates[b]);
    }

    [Fact]
    public async Task PlotIsSentAutomaticallyWhenDataChanges()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-autoplot-");

        try
        {
            var kick = Path.Combine(folder.FullName, "kick.wav");
            var snare = Path.Combine(folder.FullName, "snare.wav");
            await File.WriteAllBytesAsync(kick, [1], token);
            await File.WriteAllBytesAsync(snare, [2], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadAsync(token));

            dataControl.StoreAnalysisResult(kick, new Dictionary<string, double[]> { ["Feature"] = [0] });
            dataControl.StoreAnalysisResult(snare, new Dictionary<string, double[]> { ["Feature"] = [1] });

            // Die UI fragt einmal an ...
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            Assert.Equal(2, Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token)).ScatterPlotData.Count);

            // ... danach wird eine Datei gelöscht: Der nächste Scan schickt von sich aus einen neuen Plot
            File.Delete(snare);
            await fromUi.Writer.WriteAsync(new RequestSampleRescan(), token);
            var updatedPlot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal("kick.wav", Assert.Single(updatedPlot.ScatterPlotData.Keys).FileName);
            Assert.False(toUi.Reader.TryRead(out _));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RebaseKeepsAnalysisResultsWhenFolderWasMoved()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-rebase-");

        try
        {
            var dataDirectory = Path.Combine(folder.FullName, "3sk-data");
            var oldRoot = new FolderPath { Path = Path.Combine(folder.FullName, "old") };
            var newRoot = new FolderPath { Path = Path.Combine(folder.FullName, "new") };
            Directory.CreateDirectory(oldRoot.Path);
            await File.WriteAllBytesAsync(Path.Combine(oldRoot.Path, "kick.wav"), [1], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: dataDirectory);
            var running = dataControl.ReactToCommunicationFromUI(token);

            async Task WaitUntilProcessed()
            {
                await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
                Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadAsync(token));
            }

            // Alten Ordner öffnen und ein Analyseergebnis eintragen
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(oldRoot), token);
            await WaitUntilProcessed();
            dataControl.StoreAnalysisResult(Path.Combine(oldRoot.Path, "kick.wav"), new Dictionary<string, double[]> { ["Feature"] = [1] });

            // Ordner verschieben und Rebase anstoßen
            Directory.Move(oldRoot.Path, newRoot.Path);
            await fromUi.Writer.WriteAsync(new RebaseSampleRoot(oldRoot, newRoot), token);
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token));

            fromUi.Writer.Complete();
            await running;

            // Ergebnis ist unter dem neuen Pfad noch da, die 3SK-Datei liegt nur noch unter dem neuen Ordner
            var file = Assert.Single(plot.ScatterPlotData.Keys);
            Assert.Equal(Path.Combine(newRoot.Path, "kick.wav"), file.FullPath);
            Assert.True(File.Exists(PersistentData.FileFor(dataDirectory, newRoot)));
            Assert.False(File.Exists(PersistentData.FileFor(dataDirectory, oldRoot)));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task DuplicatesAreFoundAndLastCopyCannotBeDeleted()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-duplicates-");

        try
        {
            string Sample(string name) => Path.Combine(folder.FullName, name);
            await File.WriteAllBytesAsync(Sample("kick.wav"), [1], token);
            await File.WriteAllBytesAsync(Sample("kick-copy.wav"), [1], token);
            await File.WriteAllBytesAsync(Sample("snare.wav"), [2], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            // kick.wav und kick-copy.wav haben denselben Inhalt, snare.wav nicht
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestDuplicates(), token);
            var group = Assert.Single(Assert.IsType<SendDuplicates>(await toUi.Reader.ReadAsync(token)).DuplicateGroups);
            Assert.Equal(["kick-copy.wav", "kick.wav"], group.Select(file => file.FileName));

            // Eine Kopie löschen: danach gibt es keine Duplikate mehr
            await fromUi.Writer.WriteAsync(new DeleteDuplicate(new FileIdentifier { FullPath = Sample("kick-copy.wav") }), token);
            var afterDelete = Assert.IsType<SendDuplicates>(await toUi.Reader.ReadAsync(token));
            Assert.Empty(afterDelete.DuplicateGroups);
            Assert.Null(afterDelete.ErrorMessage);

            // Das letzte Exemplar darf nicht gelöscht werden
            await fromUi.Writer.WriteAsync(new DeleteDuplicate(new FileIdentifier { FullPath = Sample("kick.wav") }), token);
            var refused = Assert.IsType<SendDuplicates>(await toUi.Reader.ReadAsync(token));
            Assert.NotNull(refused.ErrorMessage);

            fromUi.Writer.Complete();
            await running;

            Assert.False(File.Exists(Sample("kick-copy.wav")));
            Assert.True(File.Exists(Sample("kick.wav")));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task AnalysisResponseEndsUpInPlot()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-roundtrip-");

        try
        {
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "kick.wav"), [1], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
            var fromAnalysis = Channel.CreateUnbounded<IAnalysis2DataControl>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, toAnalysis.Writer,
                                              Path.Combine(folder.FullName, "3sk-data"), fromAnalysis.Reader);
            var running = dataControl.ReactToCommunicationFromUI(token);

            // Erst ein Plot ohne Ergebnisse, danach weiß DataControl, dass die UI Plots haben möchte
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            Assert.Empty(Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token)).ScatterPlotData);

            // Fake-Worker statt der echten Analyse: beantwortet den Auftrag
            var request = await toAnalysis.Reader.ReadAsync(token);
            await fromAnalysis.Writer.WriteAsync(new AnalyseFileSucceeded(
                request.RequestId, request.FullPath, new Dictionary<string, double[]> { ["Feature"] = [1] }), token);

            // DataControl speichert das Ergebnis und schickt von sich aus einen neuen Plot
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal("kick.wav", Assert.Single(plot.ScatterPlotData.Keys).FileName);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}