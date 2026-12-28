namespace Soritgil;

// Only a copy extracted by the package check may use its disposable settings.
// No file paths, registry paths or device IDs are accepted from the command line.
internal static class PackageCheck
{
    internal static string Folder(Guid id) => Path.Combine(Path.GetTempPath(), $"소릿길 package {id:N}");
    internal static string Subkey(Guid id) => $@"Software\SoritgilTest-{id:N}";

    internal static Controller? Open(string[] args)
    {
        if (!args.Contains("--package-check")) return null;
        if (args is not ["--startup", "--package-check", var token] ||
            !Guid.TryParseExact(token, "N", out var id) || id == Guid.Empty || token != id.ToString("N"))
            throw new ArgumentException();

        string folder = Path.Combine(Folder(id), "standalone");
        string exe = Path.Combine(folder, "Soritgil.exe");
        if (!exe.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase) ||
            new DirectoryInfo(folder).LinkTarget != null || new DirectoryInfo(Folder(id)).LinkTarget != null)
            throw new InvalidOperationException();
        return new Controller(new NoOutputs(), new SettingsStore(Path.Combine(folder, "settings.json")),
            new LoginStart(exe, Subkey(id)));
    }

    private sealed class NoOutputs : IAudio
    {
        public Snapshot Read() => Snapshot.Empty;
        public void Set(Role role, string id) => throw new InvalidOperationException();
    }
}
