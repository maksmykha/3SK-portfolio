using _3SK.CONTRACTS;
using _3SK.DATA_CONTROL;

namespace _3SK.UI;

public partial class MainWindow
{
    // Ordner und gespeicherter Zustand treffen unabhängig ein. Der erste Plot wartet auf beides,
    // damit er mit den gespeicherten Gewichten berechnet wird.
    private bool plotRequested;
    private bool uiStateReceived;
    private bool folderLoaded;

    private void ApplyMessage(IDataControl2UI message)
    {
        switch (message)
        {
            case SendSampleRoot root:
                mainScreen.SetSampleRoot(root.SampleRootPath.Path);
                break;
            case SendUIState savedState:
                ApplyState(savedState.UIState);
                uiStateReceived = true;
                RequestFirstPlotWhenReady();
                break;
            case UpdatePlotVariables plot:
                if (ReferenceEquals(allPoints, plot.ScatterPlotData)
                    && ReferenceEquals(sortedDistancesPerSample, plot.SortedDistancesPerSample))
                {
                    break;
                }

                allPoints = plot.ScatterPlotData;
                sortedDistancesPerSample = plot.SortedDistancesPerSample;
                if (selectedSample is not null && !allPoints.ContainsKey(selectedSample))
                {
                    SelectSample(null, false);
                }

                RefreshPlot();
                break;
            case SendMixedSampleTypes types:
                mainScreen.SetSampleTypeFilterAvailable(types.HasWavAndMp3);
                break;
            case SendDuplicates duplicates:
                duplicatesScreen.SetDuplicates(duplicates.DuplicateGroups, duplicates.ErrorMessage);
                break;
            case SendLoadingProgress progress:
                ShowLoadingProgress(progress);
                break;
            case SampleRootNotFound notFound:
                mainScreen.ShowSampleRootNotFound(notFound.SampleRoot.Path, notFound.CanRebase);
                break;
            case RebaseFolderMismatch mismatch:
                mainScreen.ShowRebaseFolderMismatch(mismatch.OldSampleRoot.Path, mismatch.NewSampleRoot.Path);
                break;
        }
    }

    // Während ein Ordner geladen wird, ist die Bedienung gesperrt. Neue Plot-Daten kommen erst am Ende.
    private void ShowLoadingProgress(SendLoadingProgress progress)
    {
        if (progress.Phase == LoadingPhase.Finished)
        {
            mainScreen.HideLoading();
            folderLoaded = true;
            RequestFirstPlotWhenReady();
            return;
        }

        if (!mainScreen.IsLoading)
        {
            // Beim Start öffnet DataControl den letzten Ordner von sich aus, dann kommt die erste Meldung hier an
            samplePreview.Stop();
        }

        var message = progress.Phase switch
        {
            LoadingPhase.Scanning => "Searching for samples ...",
            LoadingPhase.Hashing => "Reading new samples ...",
            LoadingPhase.Analysing => "Analysing samples ...",
            LoadingPhase.Plotting => "Calculating map ...",
            _ => "Loading ...",
        };
        mainScreen.ShowLoading(message, progress.Completed, progress.Total);
    }

    private void ShowDuplicates()
    {
        samplePreview.Stop();
        deletedDuplicates = false;
        duplicatesScreen.ShowLoading();
        Content = duplicatesScreen;
        Send(new RequestDuplicates());
    }

    // Zurück zum Hauptbildschirm. Wurden Dateien gelöscht, gleicht ein Rescan den Ordner ab,
    // danach schickt DataControl von sich aus einen aktualisierten Plot.
    private void HideDuplicates()
    {
        samplePreview.Stop();
        Content = mainScreen;
        if (deletedDuplicates)
        {
            Send(new RequestSampleRescan());
            deletedDuplicates = false;
        }
    }

    // Die Ladeanzeige erscheint sofort, nicht erst mit der ersten Meldung von DataControl. DataControl
    // antwortet auf jedes UpdateSampleRoot am Ende mit Finished, auch wenn der Ordner nicht existiert.
    private void UpdateSampleRoot(string path)
    {
        samplePreview.Stop();
        mainScreen.ShowLoading("Opening sample folder ...");
        Send(new UpdateSampleRoot(new FolderPath { Path = path }));
    }

    // Der Sample-Ordner wurde verschoben: DataControl schreibt seine Bibliothek auf den neuen Ort um und öffnet ihn.
    // Wie bei UpdateSampleRoot kommt am Ende genau ein Finished, auch wenn der Umzug nicht möglich ist.
    private void RebaseSampleRoot(string oldPath, string newPath)
    {
        samplePreview.Stop();
        mainScreen.SetSampleRoot(newPath);
        mainScreen.ShowLoading("Moving library to the new folder ...");
        Send(new RebaseSampleRoot(new FolderPath { Path = oldPath }, new FolderPath { Path = newPath }));
    }

    private void RequestFirstPlotWhenReady()
    {
        if (!plotRequested && uiStateReceived && folderLoaded)
        {
            RequestPlotUpdate(state.VisualisationWeights, state.NearestNeighboursCount);
        }
    }

    private void RequestPlotUpdate(VisualisationWeights weights, uint nearestNeighboursCount)
    {
        plotRequested = true;
        state.VisualisationWeights = weights;
        state.NearestNeighboursCount = nearestNeighboursCount;
        mainScreen.SetNearestNeighboursCount(nearestNeighboursCount);
        // Die Längengrenze steht im Slider; beim ersten Plot ist das der gespeicherte Wert aus ApplyState
        state.MaxSampleLengthSeconds = mainScreen.MaxSampleLengthSeconds;
        (state.ShowWavSamples, state.ShowMp3Samples) = mainScreen.SampleTypeChoice;
        var (showWav, showMp3) = mainScreen.ShownSampleTypes;
        Send(new RequestPlotUpdate(weights, nearestNeighboursCount, state.MaxSampleLengthSeconds, showWav, showMp3));
        mainScreen.ShowLoading("Calculating map ...");
    }

    // Die Ansicht kann aus vorhandenen Nachbarlisten direkt zeichnen. Erst wenn die Listen für
    // die neue Anzahl zu kurz sind, fordert MainWindow weitere Nachbarn von DataControl an.
    private void ChangeNeighbourCount(uint count)
    {
        state.NearestNeighboursCount = count;
        if (sortedDistancesPerSample.Count == 0)
        {
            return;
        }

        var available = sortedDistancesPerSample.Values.Max(neighbours => neighbours.Length);
        var possible = sortedDistancesPerSample.Count - 1;
        if (count > available && available < possible)
        {
            RequestPlotUpdate(state.VisualisationWeights, count);
        }
    }
}
