/*
    Das wäre die zugehörige Klasse zum Testen der Klasse DataControl
*/
using System.Threading.Channels;
using _3SK.ANALYSIS;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using _3SK.UI;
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

            // Die UI erfährt, dass der Ordner fehlt. Eine Bibliothek gibt es dafür nicht, also kein Rebase
            Assert.True(toUi.Reader.TryReadIgnoringProgress(out var response));
            var notFound = Assert.IsType<SampleRootNotFound>(response);
            Assert.False(notFound.CanRebase);

            Assert.True(toUi.Reader.TryReadIgnoringProgress(out response));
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

        Assert.True(toUi.Reader.TryRead(out var started));
        Assert.Equal(new SendLoadingProgress(LoadingPhase.Plotting, 0, 0), started);
        Assert.True(toUi.Reader.TryRead(out var response));
        Assert.IsType<UpdatePlotVariables>(response);
        Assert.True(toUi.Reader.TryRead(out var finished));
        Assert.Equal(new SendLoadingProgress(LoadingPhase.Finished, 0, 0), finished);
        Assert.False(toUi.Reader.TryRead(out _));
    }

    [Fact]
    public async Task RepeatedPlotRequestReusesResultAndCompletesLoading()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var token = timeout.Token;
        var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
        var toUi = Channel.CreateUnbounded<IDataControl2UI>();
        var dataControl = new DataControl(fromUi.Reader, toUi.Writer);
        var running = dataControl.ReactToCommunicationFromUI(token);

        try
        {
            var first = await RequestPlot(new RequestPlotUpdate(new(), 1), expectCalculation: true);
            var defaultWeight = new VisualisationWeights(new Dictionary<string, double> { ["Feature"] = 1 });
            var repeated = await RequestPlot(new RequestPlotUpdate(defaultWeight, 5), expectCalculation: false);
            Assert.Same(first, repeated);

            var customWeight = new VisualisationWeights(new Dictionary<string, double> { ["Feature"] = 2 });
            var changedWeights = await RequestPlot(new RequestPlotUpdate(customWeight, 5), expectCalculation: true);
            Assert.NotSame(repeated, changedWeights);

            var changedLength = await RequestPlot(new RequestPlotUpdate(customWeight, 5, MaxSampleLengthSeconds: 2),
                expectCalculation: true);
            Assert.NotSame(changedWeights, changedLength);

            var moreNeighbours = await RequestPlot(new RequestPlotUpdate(customWeight, 101, MaxSampleLengthSeconds: 2),
                expectCalculation: true);
            Assert.NotSame(changedLength, moreNeighbours);
        }
        finally
        {
            fromUi.Writer.TryComplete();
            await running;
        }

        async Task<UpdatePlotVariables> RequestPlot(RequestPlotUpdate request, bool expectCalculation)
        {
            await fromUi.Writer.WriteAsync(request, token);
            if (expectCalculation)
            {
                Assert.Equal(new SendLoadingProgress(LoadingPhase.Plotting, 0, 0), await toUi.Reader.ReadAsync(token));
            }

            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token));
            Assert.Equal(new SendLoadingProgress(LoadingPhase.Finished, 0, 0), await toUi.Reader.ReadAsync(token));
            return plot;
        }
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

        Assert.True(toUi.Reader.TryReadIgnoringProgress(out var first));
        Assert.IsType<UpdatePlotVariables>(first);
        Assert.True(toUi.Reader.TryReadIgnoringProgress(out var second));
        Assert.IsType<SendSampleRoot>(second);
    }

    // Minimale WAV-Datei: 8 kHz, mono, 16 Bit, Stille der angegebenen Länge
    private static byte[] SilentWav(double seconds)
    {
        const int sampleRate = 8000;
        var dataSize = (int)(seconds * sampleRate) * 2;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataSize);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((ushort)1); // PCM
        writer.Write((ushort)1); // mono
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((ushort)2);
        writer.Write((ushort)16);
        writer.Write("data"u8);
        writer.Write(dataSize);
        writer.Write(new byte[dataSize]);
        return stream.ToArray();
    }

    [Fact]
    public async Task PlotHidesSamplesLongerThanTheLimit()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-length-");

        try
        {
            string Sample(string name) => Path.Combine(folder.FullName, name);
            await File.WriteAllBytesAsync(Sample("short.wav"), SilentWav(0.5), token);
            await File.WriteAllBytesAsync(Sample("medium.wav"), SilentWav(2), token);
            await File.WriteAllBytesAsync(Sample("long.wav"), SilentWav(10), token);
            // Kein gültiger Header: Länge unbekannt, bleibt deshalb auf der Map
            await File.WriteAllBytesAsync(Sample("unknown.wav"), [1, 2, 3], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            var position = 0.0;
            foreach (var name in new[] { "short.wav", "medium.wav", "long.wav", "unknown.wav" })
            {
                dataControl.StoreAnalysisResult(Sample(name), new Dictionary<string, double[]> { ["Feature"] = [position++] });
            }

            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1, MaxSampleLengthSeconds: 2), token);
            var limited = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            var unlimited = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(["medium.wav", "short.wav", "unknown.wav"], limited.ScatterPlotData.Keys.Select(file => file.FileName).Order());
            Assert.Equal(4, unlimited.ScatterPlotData.Count);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Bei WAVs und MP3s im Ordner meldet DataControl das der UI, und die Karte kann einen Typ ausblenden
    [Fact]
    public async Task PlotCanHideWavsOrMp3s()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-types-");

        try
        {
            string Sample(string name) => Path.Combine(folder.FullName, name);
            await File.WriteAllBytesAsync(Sample("kick.wav"), SilentWav(0.5), token);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "assets", "sine-440-880.mp3"), Sample("clip.mp3"));

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            Assert.Equal(new SendMixedSampleTypes(true), await toUi.Reader.ReadIgnoringProgressAsync(token));

            dataControl.StoreAnalysisResult(Sample("kick.wav"), new Dictionary<string, double[]> { ["Feature"] = [0] });
            dataControl.StoreAnalysisResult(Sample("clip.mp3"), new Dictionary<string, double[]> { ["Feature"] = [1] });

            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1, ShowMp3: false), token);
            var wavOnly = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1, ShowWav: false), token);
            var mp3Only = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            var both = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(["kick.wav"], wavOnly.ScatterPlotData.Keys.Select(file => file.FileName));
            Assert.Equal(["clip.mp3"], mp3Only.ScatterPlotData.Keys.Select(file => file.FileName));
            Assert.Equal(2, both.ScatterPlotData.Count);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Ein Ordner nur mit WAVs bleibt sichtbar, auch wenn in einem anderen Ordner WAV ausgeblendet wurde
    [Fact]
    public async Task FileTypeFilterIsIgnoredWithoutMp3s()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-wavonly-");

        try
        {
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "kick.wav"), SilentWav(0.5), token);
            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            dataControl.StoreAnalysisResult(Path.Combine(folder.FullName, "kick.wav"), new Dictionary<string, double[]> { ["Feature"] = [0] });
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1, ShowWav: false), token);
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(["kick.wav"], plot.ScatterPlotData.Keys.Select(file => file.FileName));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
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
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            // So, als hätte die Analyse geantwortet: a und b liegen dicht beieinander, c weit weg
            dataControl.StoreAnalysisResult(Sample("a.wav"), new Dictionary<string, double[]> { ["Feature"] = [0, 0] });
            dataControl.StoreAnalysisResult(Sample("b.wav"), new Dictionary<string, double[]> { ["Feature"] = [1, 0] });
            dataControl.StoreAnalysisResult(Sample("c.wav"), new Dictionary<string, double[]> { ["Feature"] = [10, 10] });

            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(["a-copy.wav", "b.wav", "c.wav"], plot.ScatterPlotData.Keys.Select(file => file.FileName).Order());
            // Auch bei Anzahl 1 kommen alle Nachbarn (bis 100), damit die UI die Anzahl ohne neue Karte ändern kann
            var neighboursOfB = plot.SortedDistancesPerSample[new FileIdentifier { FullPath = Sample("b.wav") }];
            Assert.Equal(["a-copy.wav", "c.wav"], neighboursOfB.Select(neighbour => neighbour.Item1.FileName));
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
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            dataControl.StoreAnalysisResult(kick, new Dictionary<string, double[]> { ["Feature"] = [0] });
            dataControl.StoreAnalysisResult(snare, new Dictionary<string, double[]> { ["Feature"] = [1] });

            // Die UI fragt einmal an ...
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            Assert.Equal(2, Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token)).ScatterPlotData.Count);

            // ... danach wird eine Datei gelöscht: Der nächste Scan schickt von sich aus einen neuen Plot
            File.Delete(snare);
            await fromUi.Writer.WriteAsync(new RequestSampleRescan(), token);
            var updatedPlot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal("kick.wav", Assert.Single(updatedPlot.ScatterPlotData.Keys).FileName);
            Assert.False(toUi.Reader.TryReadIgnoringProgress(out _));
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
                Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            }

            // Alten Ordner öffnen und ein Analyseergebnis eintragen
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(oldRoot), token);
            await WaitUntilProcessed();
            dataControl.StoreAnalysisResult(Path.Combine(oldRoot.Path, "kick.wav"), new Dictionary<string, double[]> { ["Feature"] = [1] });

            // Ordner verschieben und Rebase anstoßen
            Directory.Move(oldRoot.Path, newRoot.Path);
            await fromUi.Writer.WriteAsync(new RebaseSampleRoot(oldRoot, newRoot), token);
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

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
    public async Task RebaseIntoWrongFolderKeepsOldLibrary()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-rebase-");

        try
        {
            var dataDirectory = Path.Combine(folder.FullName, "3sk-data");
            var oldRoot = new FolderPath { Path = Path.Combine(folder.FullName, "old") };
            var otherRoot = new FolderPath { Path = Path.Combine(folder.FullName, "other") };
            Directory.CreateDirectory(oldRoot.Path);
            Directory.CreateDirectory(otherRoot.Path);
            await File.WriteAllBytesAsync(Path.Combine(oldRoot.Path, "kick.wav"), [1], token);
            await File.WriteAllBytesAsync(Path.Combine(otherRoot.Path, "snare.wav"), [2], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: dataDirectory);
            var running = dataControl.ReactToCommunicationFromUI(token);

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(oldRoot), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            // Im anderen Ordner liegt kick.wav nicht: nicht umziehen, sondern nachfragen
            await fromUi.Writer.WriteAsync(new RebaseSampleRoot(oldRoot, otherRoot), token);
            var mismatch = Assert.IsType<RebaseFolderMismatch>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(otherRoot.Path, mismatch.NewSampleRoot.Path);
            Assert.True(File.Exists(PersistentData.FileFor(dataDirectory, oldRoot)));
            Assert.False(File.Exists(PersistentData.FileFor(dataDirectory, otherRoot)));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RebaseWithoutOldLibraryOpensNewFolder()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-rebase-");

        try
        {
            var dataDirectory = Path.Combine(folder.FullName, "3sk-data");
            var oldRoot = new FolderPath { Path = Path.Combine(folder.FullName, "old") };
            var newRoot = new FolderPath { Path = Path.Combine(folder.FullName, "new") };
            Directory.CreateDirectory(newRoot.Path);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: dataDirectory);
            var running = dataControl.ReactToCommunicationFromUI(token);

            // Für den alten Ordner gab es nie eine 3SK-Datei: der neue wird trotzdem geöffnet
            await fromUi.Writer.WriteAsync(new RebaseSampleRoot(oldRoot, newRoot), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            var root = Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(newRoot.Path, root.SampleRootPath.Path);
            Assert.True(File.Exists(PersistentData.FileFor(dataDirectory, newRoot)));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task MissingSampleRootWithLibraryOffersRebase()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-missing-");

        try
        {
            var root = new FolderPath { Path = Path.Combine(folder.FullName, "samples") };
            Directory.CreateDirectory(root.Path);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));
            var running = dataControl.ReactToCommunicationFromUI(token);

            // Einmal öffnen, damit es eine Bibliothek gibt, dann ist der Ordner weg
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(root), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            Directory.Delete(root.Path);

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(root), token);
            var notFound = Assert.IsType<SampleRootNotFound>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(root.Path, notFound.SampleRoot.Path);
            Assert.True(notFound.CanRebase);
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
            var group = Assert.Single(Assert.IsType<SendDuplicates>(await toUi.Reader.ReadIgnoringProgressAsync(token)).DuplicateGroups);
            Assert.Equal(["kick-copy.wav", "kick.wav"], group.Select(file => file.FileName));

            // Eine Kopie löschen: danach gibt es keine Duplikate mehr
            await fromUi.Writer.WriteAsync(new DeleteDuplicate(new FileIdentifier { FullPath = Sample("kick-copy.wav") }), token);
            var afterDelete = Assert.IsType<SendDuplicates>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            Assert.Empty(afterDelete.DuplicateGroups);
            Assert.Null(afterDelete.ErrorMessage);

            // Das letzte Exemplar darf nicht gelöscht werden
            await fromUi.Writer.WriteAsync(new DeleteDuplicate(new FileIdentifier { FullPath = Sample("kick.wav") }), token);
            var refused = Assert.IsType<SendDuplicates>(await toUi.Reader.ReadIgnoringProgressAsync(token));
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
    public async Task TeamAnalysisIsPersistedAndReachesThePlot()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        var folder = Directory.CreateTempSubdirectory("3sk-team-analysis-");
        var root = new FolderPath { Path = folder.FullName };
        var dataDirectory = Path.Combine(folder.FullName, "3sk-data");
        var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
        var toUi = Channel.CreateUnbounded<IDataControl2UI>();
        var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
        var fromAnalysis = Channel.CreateUnbounded<IAnalysis2DataControl>();
        var dataControl = new DataControl(fromUi.Reader, toUi.Writer, toAnalysis.Writer, dataDirectory, fromAnalysis.Reader);
        var dataControlTask = dataControl.Run(token);
        var workerTask = AnalysisWorker.Run(toAnalysis.Reader, fromAnalysis.Writer, token);

        try
        {
            await File.WriteAllBytesAsync(Path.Combine(root.Path, "sample.wav"), SilentWav(0.5), token);
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(root), token);
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);

            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            Assert.Equal("sample.wav", Assert.Single(plot.ScatterPlotData.Keys).FileName);

            fromUi.Writer.Complete();
            await Task.WhenAll(dataControlTask, workerTask);

            var library = PersistentData.LoadOrCreate(PersistentData.FileFor(dataDirectory, root));
            Assert.Equal(DataControl.CurrentAnalysisVersion, library.AnalysisVersion);
            var features = Assert.Single(library.AnalysisResults).Value;
            Assert.Equal(FeatureTemplate.AnalysisQueue.Count, features.Count);
            foreach (var (feature, parameter) in FeatureTemplate.AnalysisQueue)
            {
                Assert.Equal(parameter.GetResultDimension(), (uint)features[feature.ToString()].Length);
            }
        }
        finally
        {
            fromUi.Writer.TryComplete();
            try
            {
                await Task.WhenAll(dataControlTask, workerTask);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }
    }

    [Fact]
    [Trait("UserStory", "SimilarityVisualization")]
    public async Task MultipleAnalysisResultsProduceCoordinatesForEverySample()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var token = timeout.Token;
        var folder = Directory.CreateTempSubdirectory("3sk-roundtrip-");

        try
        {
            var sampleContents = new Dictionary<string, byte[]>
            {
                ["kick.wav"] = [1],
                ["snare.wav"] = [2]
            };
            var analysisResults = new Dictionary<string, Dictionary<string, double[]>>
            {
                ["kick.wav"] = new()
                {
                    [nameof(ShortTimeFourierTransform)] = [1, 0],
                    [nameof(DominantPitchDetection)] = [80]
                },
                ["snare.wav"] = new()
                {
                    [nameof(ShortTimeFourierTransform)] = [0, 1],
                    [nameof(DominantPitchDetection)] = [160]
                }
            };
            foreach (var sampleName in analysisResults.Keys)
            {
                await File.WriteAllBytesAsync(
                    Path.Combine(folder.FullName, sampleName), sampleContents[sampleName], token);
            }

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
            var fromAnalysis = Channel.CreateUnbounded<IAnalysis2DataControl>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, toAnalysis.Writer,
                                              Path.Combine(folder.FullName, "3sk-data"), fromAnalysis.Reader);
            var running = dataControl.ReactToCommunicationFromUI(token);

            // Die UI fragt einen Plot an, während die Analyse noch läuft
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);

            // Noch kein Plot: Die Karte wird erst berechnet, wenn alle Analysen fertig sind
            Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            Assert.False(toUi.Reader.TryReadIgnoringProgress(out _));

            // Fake-Worker statt der echten Analyse: liefert unterschiedliche Merkmale für beide Samples
            for (var i = 0; i < analysisResults.Count; i++)
            {
                var request = await toAnalysis.Reader.ReadAsync(token);
                var sampleName = Path.GetFileName(request.FullPath);
                Assert.Contains(sampleName, analysisResults.Keys);
                var features = analysisResults[sampleName];
                await fromAnalysis.Writer.WriteAsync(
                    new AnalyseFileSucceeded(request.RequestId, request.FullPath, features), token);
            }

            // DataControl speichert das Ergebnis und schickt von sich aus einen Plot
            var plot = Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadIgnoringProgressAsync(token));

            fromUi.Writer.Complete();
            await running;

            Assert.Equal(
                analysisResults.Keys.Order(),
                plot.ScatterPlotData.Keys.Select(sample => sample.FileName).Order());
            Assert.Equal(analysisResults.Count, plot.ScatterPlotData.Count);
            Assert.All(plot.ScatterPlotData.Values, coordinate =>
            {
                Assert.True(double.IsFinite(coordinate.x));
                Assert.True(double.IsFinite(coordinate.y));
            });
            Assert.NotEqual(
                plot.ScatterPlotData.Single(entry => entry.Key.FileName == "kick.wav").Value,
                plot.ScatterPlotData.Single(entry => entry.Key.FileName == "snare.wav").Value);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Ladebalken beim Ordnerwechsel: Fortschritt der Analyse, die Karte genau einmal am Ende, danach Finished
    [Fact]
    public async Task FolderChangeReportsProgressAndSendsPlotOnceAtTheEnd()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-loading-");

        try
        {
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "kick.wav"), [1], token);
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "snare.wav"), [2], token);

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
            var fromAnalysis = Channel.CreateUnbounded<IAnalysis2DataControl>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, toAnalysis.Writer,
                                              Path.Combine(folder.FullName, "3sk-data"), fromAnalysis.Reader);
            var running = dataControl.ReactToCommunicationFromUI(token);

            // Die erste Plot-Berechnung abschließen, bevor die UI den Ordner wechselt.
            await fromUi.Writer.WriteAsync(new RequestPlotUpdate(new(), 1), token);
            Assert.Equal(new SendLoadingProgress(LoadingPhase.Plotting, 0, 0), await toUi.Reader.ReadAsync(token));
            Assert.IsType<UpdatePlotVariables>(await toUi.Reader.ReadAsync(token));
            Assert.Equal(new SendLoadingProgress(LoadingPhase.Finished, 0, 0), await toUi.Reader.ReadAsync(token));
            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);

            // Fake-Worker: beantwortet beide Aufträge nacheinander
            var messages = new List<IDataControl2UI>();
            for (var i = 0; i < 2; i++)
            {
                var request = await toAnalysis.Reader.ReadAsync(token);
                await fromAnalysis.Writer.WriteAsync(new AnalyseFileSucceeded(
                    request.RequestId, request.FullPath, new Dictionary<string, double[]> { ["Feature"] = [i] }), token);
            }

            // Bis Finished mitlesen
            while (messages.LastOrDefault() is not SendLoadingProgress { Phase: LoadingPhase.Finished })
            {
                messages.Add(await toUi.Reader.ReadAsync(token));
            }

            fromUi.Writer.Complete();
            await running;

            var progress = messages.OfType<SendLoadingProgress>().ToList();
            Assert.Equal(LoadingPhase.Scanning, progress[0].Phase);
            Assert.Contains(progress, p => p is { Phase: LoadingPhase.Analysing, Total: 2 });

            // Genau ein Plot, mit beiden Samples, und erst danach wird die UI wieder freigegeben
            var plot = Assert.IsType<UpdatePlotVariables>(Assert.Single(messages, m => m is UpdatePlotVariables));
            Assert.Equal(2, plot.ScatterPlotData.Count);
            Assert.True(messages.IndexOf(plot) < messages.Count - 1);
            Assert.Equal(new SendLoadingProgress(LoadingPhase.Finished, 2, 2), messages[^1]);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Die UI sperrt sich beim Ordnerwechsel und wartet auf Finished, auch wenn der Ordner gar nicht existiert
    [Fact]
    public async Task MissingFolderStillEndsLoading()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-missing-");

        try
        {
            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, dataDirectory: Path.Combine(folder.FullName, "3sk-data"));

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = Path.Combine(folder.FullName, "missing") }), token);
            fromUi.Writer.Complete();
            await dataControl.ReactToCommunicationFromUI(token);

            var messages = new List<IDataControl2UI>();
            while (toUi.Reader.TryRead(out var message))
            {
                messages.Add(message);
            }

            Assert.Equal(LoadingPhase.Finished, Assert.IsType<SendLoadingProgress>(messages[^1]).Phase);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Höchstens 64 Aufträge liegen gleichzeitig bei der Analyse. Nach einem Ordnerwechsel müssen die Worker
    // so nicht erst den ganzen alten Ordner abarbeiten.
    [Fact]
    public async Task OnlyLimitedNumberOfRequestsIsSentAtOnce()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-window-");

        try
        {
            for (var i = 0; i < 100; i++)
            {
                await File.WriteAllBytesAsync(Path.Combine(folder.FullName, $"sample{i:D3}.wav"), BitConverter.GetBytes(i), token);
            }

            var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
            var toUi = Channel.CreateUnbounded<IDataControl2UI>();
            var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
            var fromAnalysis = Channel.CreateUnbounded<IAnalysis2DataControl>();
            var dataControl = new DataControl(fromUi.Reader, toUi.Writer, toAnalysis.Writer,
                                              Path.Combine(folder.FullName, "3sk-data"), fromAnalysis.Reader);
            var running = dataControl.ReactToCommunicationFromUI(token);

            async Task WaitUntilProcessed()
            {
                await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
                Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
            }

            await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
            await WaitUntilProcessed();
            Assert.Equal(64, toAnalysis.Reader.Count);

            // Eine Antwort macht Platz für genau einen weiteren Auftrag
            var first = await toAnalysis.Reader.ReadAsync(token);
            await fromAnalysis.Writer.WriteAsync(new AnalyseFileFailed(first.RequestId, first.FullPath, "test"), token);
            await WaitUntilProcessed();
            Assert.Equal(64, toAnalysis.Reader.Count);

            fromUi.Writer.Complete();
            await running;
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // Eine kaputte Datei wird nicht bei jedem Start neu analysiert (sonst blitzt jedes Mal "Analyzing 0/1" auf)
    [Fact]
    public async Task FailedAnalysisIsNotRequestedAgainAfterRestart()
    {
        var token = TestContext.Current.CancellationToken;
        var folder = Directory.CreateTempSubdirectory("3sk-failed-");
        try
        {
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "broken.wav"), [1, 2, 3], token);
            var dataDirectory = Path.Combine(folder.FullName, "3sk-data");

            async Task<int> OpenFolder(Func<AnalyseFileRequest, IAnalysis2DataControl>? answer)
            {
                var fromUi = Channel.CreateUnbounded<IUI2DataControl>();
                var toUi = Channel.CreateUnbounded<IDataControl2UI>();
                var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();
                var fromAnalysis = Channel.CreateUnbounded<IAnalysis2DataControl>();
                var dataControl = new DataControl(fromUi.Reader, toUi.Writer, toAnalysis.Writer, dataDirectory, fromAnalysis.Reader);
                var running = dataControl.ReactToCommunicationFromUI(token);

                await fromUi.Writer.WriteAsync(new UpdateSampleRoot(new FolderPath { Path = folder.FullName }), token);
                await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
                Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
                var requested = toAnalysis.Reader.Count;
                if (answer is not null && toAnalysis.Reader.TryRead(out var request))
                {
                    await fromAnalysis.Writer.WriteAsync(answer(request), token);
                    await fromUi.Writer.WriteAsync(new RequestSampleRoot(), token);
                    Assert.IsType<SendSampleRoot>(await toUi.Reader.ReadIgnoringProgressAsync(token));
                }

                fromUi.Writer.Complete();
                await running;
                return requested;
            }

            Assert.Equal(1, await OpenFolder(request => new AnalyseFileFailed(request.RequestId, request.FullPath, "kaputt")));
            Assert.Equal(0, await OpenFolder(null));

            // Ändert sich die Datei, wird sie wieder versucht
            await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "broken.wav"), [4, 5, 6, 7], token);
            Assert.Equal(1, await OpenFolder(null));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
