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

}