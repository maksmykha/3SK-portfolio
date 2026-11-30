namespace _3SK.DATA_CONTROL;

public class FolderPath
{
    public string Path { get; init; } = "";

    public bool Exists => Directory.Exists(Path);

    public override string ToString() => Path;
}
