namespace _3SK.DATA_CONTROL;

// Identifiziert eine Sample-Datei über ihren absoluten Pfad.
// Wird z. B. als Schlüssel in UpdatePlotVariables verwendet.
// Unter Windows und macOS wird Groß-/Kleinschreibung ignoriert, unter Linux nicht.
public class FileIdentifier : IComparable<FileIdentifier>, IEquatable<FileIdentifier>
{
    private static readonly StringComparer PathComparer =
        OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

    public string FullPath { get; init; } = "";

    public string FileName => Path.GetFileName(FullPath);

    public string FileNameWithoutExtension => Path.GetFileNameWithoutExtension(FullPath);

    public int CompareTo(FileIdentifier? other) =>
        other is null ? 1 : PathComparer.Compare(FullPath, other.FullPath);

    public bool Equals(FileIdentifier? other) =>
        other is not null && PathComparer.Equals(FullPath, other.FullPath);

    public override bool Equals(object? obj) => Equals(obj as FileIdentifier);

    public override int GetHashCode() => PathComparer.GetHashCode(FullPath);

    public override string ToString() => FullPath;
}
