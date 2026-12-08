using System.Security.Cryptography;
using System.Threading.Channels;
using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;
using Xunit;

namespace TESTS._3SK.DATACONTROL;

public sealed class AnalysisRequestTests : IDisposable
{
    private readonly string testDirectory = Path.Combine(
    Path.GetTempPath(), Guid.NewGuid().ToString());

    private readonly FolderPath sampleRoot;
    private readonly string dataDirectory;

    // Erstellt temporäre Testdaten für jeden Test
    public AnalysisRequestTests()
    {
        sampleRoot = new FolderPath
        {
            Path = Path.Combine(testDirectory, "samples")
        };

        dataDirectory = Path.Combine(testDirectory, "data");

        Directory.CreateDirectory(sampleRoot.Path);
        Directory.CreateDirectory(dataDirectory);
    }

    // Entfernt die temporären Testdaten nach jedem Test
    public void Dispose()
    {
        if (Directory.Exists(testDirectory))
        {
            Directory.Delete(testDirectory, recursive: true);
        }
    }


    // Erstellt eine Testdatei mit vorgegebenem Inhalt
    private string CreateSample(string fileName, byte[] content)
    {
        var path = Path.Combine(sampleRoot.Path, fileName);

        File.WriteAllBytes(path, content);

        return path;
    }



    // Führt DataControl aus und sammelt die versendeten Analyseaufträge
    private async Task<List<AnalyseFileRequest>> RunScan(
        int scanCount = 1)
    {
        var ui2datacontrol = Channel.CreateUnbounded<IUI2DataControl>();

        var datacontrol2ui = Channel.CreateUnbounded<IDataControl2UI>();

        var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();

        var dataControl = new DataControl(
            ui2datacontrol.Reader,
            datacontrol2ui.Writer,
            toAnalysis.Writer,
            dataDirectory);

        for (var i = 0; i < scanCount; i++)
        {
            await ui2datacontrol.Writer.WriteAsync(
                new UpdateSampleRoot(sampleRoot));
        }

        // Beendet DataControl nach der Verarbeitung aller Nachrichten
        ui2datacontrol.Writer.Complete();

        await dataControl.Run().WaitAsync(TimeSpan.FromSeconds(10));

        var requests = new List<AnalyseFileRequest>();

        while (toAnalysis.Reader.TryRead(out var request))
        {
            requests.Add(request);
        }

        return requests;
    }


    // Führt mehrere Scans innerhalb derselben DataControl-Instanz aus
    private async Task<List<List<AnalyseFileRequest>>> RunScanSequence(
        params (FolderPath Root, Action? BeforeScan)[] scans)
    {
        var ui2datacontrol = Channel.CreateUnbounded<IUI2DataControl>();
        var datacontrol2ui = Channel.CreateUnbounded<IDataControl2UI>();
        var toAnalysis = Channel.CreateUnbounded<AnalyseFileRequest>();

        var dataControl = new DataControl(
            ui2datacontrol.Reader,
            datacontrol2ui.Writer,
            toAnalysis.Writer,
            dataDirectory);

        using var cancellationSource =
            new CancellationTokenSource(TimeSpan.FromSeconds(10));

        var cancellationToken = cancellationSource.Token;
        var runTask = dataControl.Run(cancellationToken);

        var results = new List<List<AnalyseFileRequest>>();

        try
        {
            foreach (var (root, beforeScan) in scans)
            {
                // Führt Änderungen vor dem nächsten Scan durch
                beforeScan?.Invoke();

                await ui2datacontrol.Writer.WriteAsync(
                    new UpdateSampleRoot(root), cancellationToken);

                // Wartet auf eine Antwort nach Abschluss des Scans
                await ui2datacontrol.Writer.WriteAsync(
                    new RequestSampleRoot(), cancellationToken);

                var response = await datacontrol2ui.Reader.ReadIgnoringProgressAsync(
                    cancellationToken);

                Assert.IsType<SendSampleRoot>(response);

                var requests = new List<AnalyseFileRequest>();

                while (toAnalysis.Reader.TryRead(out var request))
                {
                    requests.Add(request);
                }

                results.Add(requests);
            }
        }
        finally
        {
            ui2datacontrol.Writer.TryComplete();
            await runTask;
        }

        return results;
    }

    // Speichert ein vorhandenes Analyseergebnis für den Inhalt einer Datei
    private void SaveExistingAnalysisResult(string path)
    {
        var hash = Convert.ToHexString(
            SHA256.HashData(File.ReadAllBytes(path)));

        var file3SK = PersistentData.FileFor(
            dataDirectory, sampleRoot);

        var library = PersistentData.LoadOrCreate(file3SK);

        library.SampleRoot = sampleRoot;
        library.AnalysisVersion = DataControl.CurrentAnalysisVersion;

        library.AnalysisResults[hash] =
            new Dictionary<string, double[]>
            {
                ["RMS"] = [0.5]
            };

        library.Save();
    }

    [Fact]
    public async Task NewSampleCreatesAnalysisRequest()
    {
        CreateSample("Kick.wav", [1, 2, 3]);

        var requests = await RunScan();

        Assert.Single(requests);
    }

    [Fact]
    public async Task ExistingAnalysisResultPreventsNewRequest()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        SaveExistingAnalysisResult(path);

        var requests = await RunScan();

        Assert.Empty(requests);
    }

    [Fact]
    public async Task IdenticalSamplesCreateOnlyOneAnalysisRequest()
    {
        CreateSample("Kick.wav", [1, 2, 3]);
        CreateSample("Kick_Copy.wav", [1, 2, 3]);
        CreateSample("Kick_Copy2.wav", [1, 2, 3]);

        var requests = await RunScan();

        Assert.Single(requests);
    }

    [Fact]
    public async Task RepeatedScanDoesNotCreateDuplicateRequests()
    {
        CreateSample("Kick.wav", [1, 2, 3]);

        var requests = await RunScan(scanCount: 3);

        Assert.Single(requests);
    }

    [Fact]
    public async Task ModifiedSampleCreatesNewAnalysisRequest()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        SaveExistingAnalysisResult(path);

        var initialRequests = await RunScan();

        Assert.Empty(initialRequests);

        // Verändert den Inhalt und die Größe der Datei
        File.WriteAllBytes(path, [4, 5, 6, 7]);

        var newRequests = await RunScan();

        Assert.Single(newRequests);
        Assert.Equal(4L, newRequests[0].Length);
    }

    [Fact]
    public async Task ModifiedSampleWithSameLengthCreatesNewRequest()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        SaveExistingAnalysisResult(path);

        Assert.Empty(await RunScan());

        var previousWriteTime = File.GetLastWriteTimeUtc(path);

        // Verändert den Inhalt, aber nicht die Dateigröße
        File.WriteAllBytes(path, [4, 5, 6]);

        File.SetLastWriteTimeUtc(
            path, previousWriteTime.AddMinutes(1));

        var requests = await RunScan();

        Assert.Single(requests);
        Assert.Equal(3L, requests[0].Length);
    }

    [Fact]
    public async Task RenamedSampleReusesExistingAnalysisResult()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        SaveExistingAnalysisResult(path);

        Assert.Empty(await RunScan());

        var newPath = Path.Combine(
            sampleRoot.Path, "TechnoKick.wav");

        // Ändert nur den Dateinamen, nicht den Inhalt
        File.Move(path, newPath);

        var requests = await RunScan();

        Assert.Empty(requests);
    }

    [Fact]
    public async Task CopyOfAnalysedSampleReusesExistingResult()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        SaveExistingAnalysisResult(path);

        Assert.Empty(await RunScan());

        var copyPath = Path.Combine(
            sampleRoot.Path, "Kick_Copy.wav");

        // Erstellt eine Datei mit identischem Inhalt
        File.Copy(path, copyPath);

        var requests = await RunScan();

        Assert.Empty(requests);
    }

    [Fact]
    public async Task OnlyUnknownSampleContentsCreateRequests()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        SaveExistingAnalysisResult(path);

        Assert.Empty(await RunScan());

        CreateSample("Kick_Copy.wav", [1, 2, 3]);
        CreateSample("Snare.wav", [4, 5, 6]);
        CreateSample("Snare_Copy.wav", [4, 5, 6]);
        CreateSample("HiHat.wav", [7, 8, 9]);

        var requests = await RunScan();

        // Nur Snare und HiHat benötigen eine Analyse
        Assert.Equal(2, requests.Count);
    }

    [Fact]
    // Ändert man eine Sample-Datei, während sie gerade analysiert wird, wird die neue Version anschließend erneut analysiert
    public async Task ModifiedSampleWithPendingRequestCreatesNewRequest()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        var results = await RunScanSequence(
            (sampleRoot, null),
            (sampleRoot, () =>
            {
                File.WriteAllBytes(path, [4, 5, 6, 7]);
            }),
            (sampleRoot, null));

        Assert.Single(results[0]);
        Assert.Single(results[1]);
        Assert.Empty(results[2]);

        Assert.Equal(3L, results[0][0].Length);
        Assert.Equal(4L, results[1][0].Length);
    }

    [Fact]
    // Löscht man eine Sample-Datei, die gerade analysiert wird, kann man anschließend eine neue Datei mit demselben Inhalt anlegen
    public async Task DeletingPendingSampleAllowsRequestForItsDuplicate()
    {
        var path = CreateSample("Kick.wav", [1, 2, 3]);

        var results = await RunScanSequence(
            (sampleRoot, null),
            (sampleRoot, () =>
            {
                CreateSample("Kick_Copy.wav", [1, 2, 3]);
            }),
            (sampleRoot, () =>
            {
                File.Delete(path);
            }),
            (sampleRoot, null));

        Assert.Single(results[0]);
        Assert.Empty(results[1]);
        Assert.Single(results[2]);
        Assert.Empty(results[3]);
    }

    // Wechselt man die Sample-Bibliothek, werden alle noch nicht abgeschlossenen Analyseaufträge verworfen
    [Fact]
    public async Task SwitchingLibraryClearsPendingAnalysisRequests()
    {
        CreateSample("Kick.wav", [1, 2, 3]);

        var secondRoot = new FolderPath
        {
            Path = Path.Combine(testDirectory, "secondLibrary")
        };

        Directory.CreateDirectory(secondRoot.Path);

        File.WriteAllBytes(
            Path.Combine(secondRoot.Path, "Kick.wav"),
            [1, 2, 3]);

        var results = await RunScanSequence(
            (sampleRoot, null),
            (secondRoot, null),
            (sampleRoot, null));

        Assert.Single(results[0]);
        Assert.Single(results[1]);
        Assert.Single(results[2]);
    }
}