namespace QualiTrack.Infrastructure.Configuration;

public sealed class SupabaseOptions
{
    public string Url            { get; set; } = string.Empty;
    public string PublishableKey { get; set; } = string.Empty;
    public Guid   FactoryId      { get; set; }
}

public sealed class CacheOptions
{
    public string Path { get; set; } = "%LOCALAPPDATA%/QualiTrack/local.db";

    public string ExpandedPath =>
        Environment.ExpandEnvironmentVariables(Path).Replace('/', System.IO.Path.DirectorySeparatorChar);
}

public sealed class ReportsOptions
{
    public string OutputFolder { get; set; } = "%USERPROFILE%/Desktop/QualiTrack";

    public string ExpandedOutputFolder =>
        Environment.ExpandEnvironmentVariables(OutputFolder).Replace('/', System.IO.Path.DirectorySeparatorChar);
}
