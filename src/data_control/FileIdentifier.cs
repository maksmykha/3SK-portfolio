namespace _3SK.DATA_CONTROL;

public class FileIdentifier : IComparable<FileIdentifier>
{
    public string Path { get; init; } = "";

    public int CompareTo(FileIdentifier? other)
    {
        return other is null ? 1 : StringComparer.Ordinal.Compare(Path, other.Path);
    }

    public override bool Equals(object? obj) =>
        obj is FileIdentifier other && StringComparer.Ordinal.Equals(Path, other.Path);

    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Path);
}