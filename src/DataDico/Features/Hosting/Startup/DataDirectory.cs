namespace DataDico.Features.Hosting.Startup;

public sealed record AppPaths(string DataDir)
{
    public string SnapshotsDir => Path.Combine(DataDir, "snapshots");
}

public static class DataDirectory
{
    public const string EnvironmentVariable = "DATADICO_DATA_DIR";

    public static string Resolve(string? fromCommandLine, Func<string, string?>? getEnv = null)
    {
        getEnv ??= Environment.GetEnvironmentVariable;
        if (!string.IsNullOrWhiteSpace(fromCommandLine)) return Path.GetFullPath(fromCommandLine);
        var env = getEnv(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(env)) return Path.GetFullPath(env);

        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DataDico");
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsMacOS())
            return Path.Combine(home, "Library", "Application Support", "DataDico");
        var xdg = getEnv("XDG_DATA_HOME");
        return Path.Combine(string.IsNullOrWhiteSpace(xdg) ? Path.Combine(home, ".local", "share") : xdg, "datadico");
    }

    public static AppPaths Ensure(string dataDir)
    {
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(dataDir);
        else
        {
            Directory.CreateDirectory(dataDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.SetUnixFileMode(dataDir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        return new AppPaths(dataDir);
    }
}
