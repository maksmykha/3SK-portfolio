namespace _3SK.CONTRACTS;


public sealed record AnalyseFileRequest(string SampleRootPath) : IDataControlMessage;