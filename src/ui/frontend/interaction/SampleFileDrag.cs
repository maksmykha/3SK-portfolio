using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace _3SK.UI;

internal static class SampleFileDrag
{
    public static Task<DragDropEffects> StartAsync(PointerPressedEventArgs press, IStorageFile file)
    {
        // Nur das Dateiformat anbieten, damit das Ziel die Sample-Datei erhält und nicht ihren Pfad als Text.
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateFile(file));
        return DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Copy);
    }

    public static bool IsFileDragError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or InvalidOperationException;
}
