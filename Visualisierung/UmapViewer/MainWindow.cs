using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using LibVLCSharp.Shared;
using ScottPlot;
using ScottPlot.Plottables;
using UmapDemo;

namespace UmapViewer;

public partial class MainWindow : Window
{
    private static readonly HashSet<string> AudioExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".wav", ".mp3", ".flac", ".aiff", ".aif" };

    private readonly ObservableCollection<ImportedSample> _importedSamples = new();
    private readonly HashSet<string> _importedPaths =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private float[][] _embedding = [];
    private float[][] _vectors = [];
    private string[] _sampleIds = [];
    private string[] _sampleFeatures = [];



    private Text? _label;
    private (PointerPressedEventArgs Press, Point Origin, string Details)? _plotDrag;

    private readonly DispatcherTimer _playbackTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private VlcAudioPlayer? _audioPlayer;
    private ImportedSample? _playingSample;

    public MainWindow()
    {
        BuildLayout();
        ImportedSamplesList.ItemsSource = _importedSamples;
        OpenSamplesButton.IsEnabled = StorageProvider.CanOpen;

        UmapPlot.AddHandler(InputElement.PointerPressedEvent, OnPlotClick, RoutingStrategies.Tunnel);
        UmapPlot.AddHandler(InputElement.PointerMovedEvent, OnPlotPointerMoved, RoutingStrategies.Tunnel);
        UmapPlot.AddHandler(InputElement.PointerReleasedEvent, OnPlotPointerReleased, RoutingStrategies.Tunnel);
        UmapPlot.PointerCaptureLost += (_, _) => _plotDrag = null;

        _playbackTimer.Tick += OnPlaybackTick;
    }

    protected override void OnClosed(EventArgs e)
    {
        StopPlayback();
        base.OnClosed(e);
    }

    private void ResetZoom_Click(object? sender, RoutedEventArgs e)
    {
        UmapPlot.Plot.Axes.AutoScale();
        UmapPlot.Refresh();
    }
    public void SetData(
        float[][] embedding,
        float[][] vectors,
        string[] sampleIds,
        string[] sampleFeatures)
    {
        if (embedding.Length != vectors.Length ||
            vectors.Length != sampleIds.Length ||
            embedding.Any(p => p.Length != 2))
        {
            throw new ArgumentException(
                "Die Daten passen nicht zusammen.");
        }

        _embedding = embedding;
        _vectors = vectors;
        _sampleIds = sampleIds;
        _sampleFeatures = sampleFeatures;
        

        double[] xs = embedding
            .Select(p => (double)p[0])
            .ToArray();

        double[] ys = embedding
            .Select(p => (double)p[1])
            .ToArray();

        UmapPlot.Plot.Clear();
        _label = null;

        var scatter = UmapPlot.Plot.Add.ScatterPoints(xs, ys);
        scatter.MarkerSize = 7;
        scatter.Color = Colors.DodgerBlue;

        UmapPlot.Plot.Title("UMAP – 25D zu 2D");
        UmapPlot.Plot.XLabel("UMAP 1");
        UmapPlot.Plot.YLabel("UMAP 2");

        UmapPlot.Plot.Axes.AutoScale();
        UmapPlot.Refresh();
    }

     private int[] GetSelectedFeatureIndices()
    {
        return SampleList.SelectedItems!
            .OfType<string>()
            .Select(name => Array.IndexOf(_sampleFeatures, name))
            .Where(index => index >= 0)
            .OrderBy(index => index)
            .ToArray();
    }
    private void OnPlotClick(
        object? sender,
        PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(UmapPlot).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed)
            return;

        if (_embedding.Length == 0)
            return;

        var mouse = e.GetPosition(UmapPlot);

        // Avalonia-Koordinaten in Plot-Pixel umrechnen
        double mouseX = mouse.X * UmapPlot.DisplayScale;
        double mouseY = mouse.Y * UmapPlot.DisplayScale;

        int nearestIndex = -1;
        double nearestDistance = 12 * 12;

        for (int i = 0; i < _embedding.Length; i++)
        {
            var pixel = UmapPlot.Plot.GetPixel(
                new Coordinates(
                    _embedding[i][0],
                    _embedding[i][1]));

            double dx = pixel.X - mouseX;
            double dy = pixel.Y - mouseY;

            double distance = dx * dx + dy * dy;

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = i;
            }
        }

        if (nearestIndex < 0)
            return;

        string details = GetSampleDetails(nearestIndex);
        ShowSampleLabel(nearestIndex, details);
        // A press on a point is reserved for its label and drag. The rest of the plot still pans.
        _plotDrag = (e, mouse, details);
        e.Pointer.Capture(UmapPlot);
        e.Handled = true;
    }

    private async void OnPlotPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_plotDrag is not { } drag || e.Pointer != drag.Press.Pointer)
            return;

        e.Handled = true;
        var movement = e.GetPosition(UmapPlot) - drag.Origin;
        if (movement.X * movement.X + movement.Y * movement.Y < 25)
            return;

        _plotDrag = null;
        var data = new DataTransfer();
        data.Add(DataTransferItem.CreateText(drag.Details));

        try
        {
            await DragDrop.DoDragDropAsync(drag.Press, data, DragDropEffects.Copy);
        }
        catch (Exception ex)
        {
            StatusText.Text = "Der Plotpunkt konnte nicht übertragen werden.";
            Console.Error.WriteLine(ex);
        }
        finally
        {
            if (_plotDrag is null && e.Pointer.Captured == UmapPlot)
                e.Pointer.Capture(null);
        }
    }

    private void OnPlotPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_plotDrag is not { } drag || e.Pointer != drag.Press.Pointer ||
            e.InitialPressMouseButton != MouseButton.Left)
            return;

        _plotDrag = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void OnPlotDetailsDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Formats.Contains(DataFormat.Text)
            ? e.DragEffects & DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnPlotDetailsDrop(object? sender, DragEventArgs e)
    {
        OnPlotDetailsDragOver(sender, e);
        if (e.DragEffects == DragDropEffects.Copy && e.DataTransfer.TryGetText() is { } details)
            DroppedPlotDetails.Text = details;
        else
            e.DragEffects = DragDropEffects.None;
    }

    public void SetFeatures(string[] featureNames)
    {
        SampleList.ItemsSource = featureNames;
    }

    private string GetSampleDetails(int index)
    {
        float[] vector = _vectors[index];
        double mean = vector.Average();
        double min = vector.Min();
        double max = vector.Max();
        double std = Math.Sqrt(
            vector.Average(v => Math.Pow(v - mean, 2)));

        return
            $"{_sampleIds[index]}\n" +
            $"Dimensionen: {vector.Length}\n" +
            $"Mittelwert: {mean:F3}\n" +
            $"Min: {min:F3} | Max: {max:F3}\n" +
            $"Std: {std:F3}";
    }

    private void ShowSampleLabel(int index, string details)
    {
        if (_label is not null)
            UmapPlot.Plot.Remove(_label);

        double x = _embedding[index][0];
        double y = _embedding[index][1];

        // Label direkt an den Datenpunkt setzen
        _label = UmapPlot.Plot.Add.Text(details, x, y);

        _label.OffsetX = 15;
        _label.OffsetY = -15;
        _label.LabelFontSize = 13;
        _label.LabelBackgroundColor = Colors.White;
        _label.LabelFontColor = Colors.Black;
        _label.LabelBorderColor = Colors.DodgerBlue;
        _label.LabelBorderWidth = 1;
        _label.LabelPadding = 8;

        UmapPlot.Refresh();
    }


    private void Recalculate_Click(
        object? sender,
        RoutedEventArgs e)
    {
        int[] selectedIndices = GetSelectedFeatureIndices();

        if (selectedIndices.Length == 0)
        {
            StatusText.Text = "Keine Features ausgewählt. Wähle mindestens eines aus.";
            return;
        }

        float[][] selectedVectors = _vectors
            .Select(v => selectedIndices.Select(i => v[i]).ToArray())
            .ToArray();

        float[][] newEmbedding = Map.Berechne(selectedVectors);

        SetData(
            newEmbedding,
            selectedVectors,
            _sampleIds,
            selectedIndices.Select(i => _sampleFeatures[i]).ToArray());

        UmapPlot.Refresh();
        StatusText.Text = "UMAP neu berechnet.";

    }

    private async void OpenSamples_Click(object? sender, RoutedEventArgs e)
    {
        OpenSamplesButton.IsEnabled = false;

        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = "Audio-Samples auswählen",
                    AllowMultiple = true,
                    FileTypeFilter =
                    [
                        new FilePickerFileType("WAV, MP3, FLAC, AIFF")
                        {
                            Patterns = AudioExtensions.Select(extension => $"*{extension}").ToArray(),
                            AppleUniformTypeIdentifiers =
                                ["com.microsoft.waveform-audio", "public.mp3", "org.xiph.flac", "public.aiff-audio"]
                        }
                    ]
                });

            if (files.Count == 0)
                return;

            int added = 0;
            int duplicates = 0;
            int skipped = 0;

            foreach (var file in files)
            {
                using (file)
                {
                    string? localPath = file.TryGetLocalPath();
                    if (localPath is null || !AudioExtensions.Contains(Path.GetExtension(localPath)))
                    {
                        skipped++;
                        continue;
                    }

                    if (!_importedPaths.Add(localPath))
                    {
                        duplicates++;
                        continue;
                    }

                    _importedSamples.Add(new ImportedSample(file.Name, localPath));
                    added++;
                }
            }

            ImportStatusText.Text = $"Samples: {_importedSamples.Count} gesamt, {added} neu";
            if (duplicates > 0)
                ImportStatusText.Text += $", {duplicates} bereits vorhanden";
            if (skipped > 0)
                ImportStatusText.Text += $", {skipped} ohne lokalen Pfad oder mit unbekanntem Format";
        }
        catch (Exception ex)
        {
            ImportStatusText.Text = "Audio-Samples konnten nicht vollständig importiert werden.";
            Console.Error.WriteLine(ex);
        }
        finally
        {
            OpenSamplesButton.IsEnabled = true;
        }
    }

    private async void OpenFolder_Click(
        object? sender,
        RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
                Title = "Sample-Ordner auswählen",
                AllowMultiple = false
            });

        foreach (var folder in folders)
        {
            Console.WriteLine($"Ordner: {folder.Name}");

            // Später die Audio-Dateien im Ordner einlesen
        }
    }

    private void OnSampleSelected(object? sender, SelectionChangedEventArgs e)
    {
        PlayPauseButton.IsEnabled = ImportedSamplesList.SelectedItem is ImportedSample;
        if (ImportedSamplesList.SelectedItem is ImportedSample sample)
            StartPlayback(sample);
    }

    private void PlayPause_Click(object? sender, RoutedEventArgs e)
    {
        if (ImportedSamplesList.SelectedItem is not ImportedSample sample)
            return;

        if (_audioPlayer is not null && _playingSample == sample &&
            _audioPlayer.State is VLCState.Playing or VLCState.Buffering)
        {
            _audioPlayer.Pause();
            _playbackTimer.Stop();
            PlayPauseButton.Content = "Fortsetzen";
            PlaybackStatus.Text = $"Pausiert: {sample.Name}";
            return;
        }

        StartPlayback(sample);
    }

    private void StartPlayback(ImportedSample sample)
    {
        try
        {
            if (_playingSample != sample)
            {
                StopPlayback();
                _audioPlayer = new VlcAudioPlayer(sample.LocalPath);
                _playingSample = sample;
            }

            _audioPlayer!.Play();
            PlayPauseButton.Content = "Pause";
            StopButton.IsEnabled = true;
            PlaybackStatus.Text = $"Spielt: {sample.Name}";
            _playbackTimer.Start();
        }
        catch (Exception ex)
        {
            StopPlayback();
            PlaybackStatus.Text = $"{sample.Name}: {ex.Message}";
            Console.Error.WriteLine(ex);
        }
    }

    private void Stop_Click(object? sender, RoutedEventArgs e)
    {
        StopPlayback();
        PlaybackStatus.Text = "Wiedergabe gestoppt.";
    }

    private void OnPlaybackTick(object? sender, EventArgs e)
    {
        VLCState? state = _audioPlayer?.State;
        if (state is not (VLCState.Ended or VLCState.Error))
            return;

        StopPlayback();
        PlaybackStatus.Text = state == VLCState.Ended
            ? "Wiedergabe beendet."
            : "Die Audiodatei konnte nicht wiedergegeben werden.";
    }

    private void StopPlayback()
    {
        _playbackTimer.Stop();
        _audioPlayer?.Dispose();
        _audioPlayer = null;
        _playingSample = null;
        PlayPauseButton.Content = "Abspielen";
        StopButton.IsEnabled = false;
    }
}
