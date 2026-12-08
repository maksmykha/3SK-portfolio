using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace _3SK.UI;

internal static class SampleFileDrag
{
    public static Task<DragDropEffects> StartAsync(PointerPressedEventArgs press, IStorageFile file)
    {
        // A drop target may prefer plain text over a file if both formats are offered.
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateFile(file));
        return DragDrop.DoDragDropAsync(press, transfer, DragDropEffects.Copy);
    }

    public static bool IsFileDragError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException
            or NotSupportedException or InvalidOperationException;
}
