namespace _3SK.DATA_CONTROL;

public class FileIdentifier : IComparable<FileIdentifier>
{
    public string FullPath { get; init; } = "";

    public string FileName => System.IO.Path.GetFileName(FullPath);

    public string FileNameWithoutExtension => System.IO.Path.GetFileNameWithoutExtension(FullPath);

    public int CompareTo(FileIdentifier? other)
    {
        throw new NotImplementedException();
    }
}