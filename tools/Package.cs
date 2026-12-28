// Run through build.ps1 -Package from a Windows checkout with the .NET SDK.
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

Directory.SetCurrentDirectory(args[0]);
string sdk = args[1];
string dotnet = Path.GetFullPath(Path.Combine(sdk, "..", ".."));
var terms = File.ReadAllLines("LICENSE.txt");
string copyright = terms.FirstOrDefault() ?? "";
var version = FileVersionInfo.GetVersionInfo(Path.GetFullPath("dist/Soritgil.exe")).ProductVersion!;
if (!Version.TryParse(version, out _) || !copyright.StartsWith("Copyright © "))
    throw new InvalidDataException("Check product version and LICENSE.txt.");

// Do not package an older executable alongside the new notices and license.
foreach (var (language, title) in new[] { ("ko", "소릿길 개인 사용 허가 계약 1.0"), ("en", "Soritgil Personal Use License 1.0") })
{
    string guide = File.ReadAllText($"packaging/README.{language}.txt");
    if (!terms.Contains(title) || !guide.Contains(title) || !guide.Contains($"Soritgil-{version}-win-x64-*.zip"))
        throw new InvalidDataException($"Check the license and product versions in LICENSE.txt and README.{language}.txt.");
}

using var assets = JsonDocument.Parse(File.ReadAllBytes("obj/publish/obj/Soritgil/project.assets.json"));
string RuntimePack(string component, string runtime) => assets.RootElement.GetProperty("packageFolders")
    .EnumerateObject().Select(p => Path.Combine(p.Name, $"microsoft.{component}.app.runtime.win-x64", runtime))
    .FirstOrDefault(Directory.Exists) ?? throw new DirectoryNotFoundException($"Missing {component} {runtime} runtime pack.");

var lite = Inspect("dist/Soritgil.exe", standalone: false);
var full = Inspect("dist/standalone/Soritgil.exe", standalone: true);
if (lite.App != full.App || lite.Core != full.Core)
    throw new InvalidDataException("Soritgil assemblies differ between editions.");

string runtime = full.Runtime;
string core = RuntimePack("netcore", runtime), desktop = RuntimePack("windowsdesktop", runtime);
string compilerPath = Path.Combine(desktop, "runtimes/win-x64/native/D3DCompiler_47_cor3.dll");
var compiler = FileVersionInfo.GetVersionInfo(compilerPath);
string kits = Environment.GetEnvironmentVariable("WindowsSdkDir") ??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10");
string sdkTerms = Path.Combine(kits, "Licenses", $"{compiler.FileMajorPart}.{compiler.FileMinorPart}.{compiler.FileBuildPart}.0");
string redist = Path.Combine(kits, "Redist/D3D/x64/d3dcompiler_47.dll");
if (!File.Exists(redist) || FileHash(compilerPath) != FileHash(redist))
    throw new InvalidDataException($"D3D compiler missing or different in Windows SDK: {redist}");

static string FileHash(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream));
}

// Use an allowlist. dist also contains the other edition and may contain old builds.
var common = new Dictionary<string, string>
{
    ["LICENSE.txt"] = "LICENSE.txt",
    ["README.ko.txt"] = "packaging/README.ko.txt",
    ["README.en.txt"] = "packaging/README.en.txt",
    ["licenses/dotnet-MIT.txt"] = Path.Combine(core, "LICENSE.TXT"),
    ["licenses/runtime-notices.txt"] = Path.Combine(core, "THIRD-PARTY-NOTICES.TXT")
};
var standalone = new Dictionary<string, string>(common)
{
    ["Soritgil.exe"] = "dist/standalone/Soritgil.exe",
    ["licenses/README.txt"] = "packaging/standalone-notices.txt",
    ["licenses/windowsdesktop-MIT.txt"] = Path.Combine(desktop, "LICENSE"),
    ["licenses/dotnet-library.txt"] = Path.Combine(dotnet, "LICENSE.txt"),
    ["licenses/dotnet-notices.txt"] = Path.Combine(dotnet, "ThirdPartyNotices.txt"),
    ["licenses/wpf-notices.txt"] = Path.Combine(sdk, "Sdks/Microsoft.NET.Sdk.WindowsDesktop/THIRD-PARTY-NOTICES.TXT"),
    ["licenses/windows-sdk.rtf"] = Path.Combine(sdkTerms, "sdk_license.rtf"),
    ["licenses/windows-sdk-notices.rtf"] = Path.Combine(sdkTerms, "sdk_third_party_notices.rtf")
};
var lightweight = new Dictionary<string, string>(common)
{
    ["Soritgil.exe"] = "dist/Soritgil.exe",
    ["licenses/README.txt"] = "packaging/lite-notices.txt"
};
foreach (string file in standalone.Values.Union(lightweight.Values))
    if (!File.Exists(file) || new FileInfo(file).Length == 0)
        throw new FileNotFoundException($"Missing distribution file: {file}");
if (!File.ReadAllText(standalone["licenses/dotnet-notices.txt"]).Contains("Ookii", StringComparison.OrdinalIgnoreCase) ||
    !File.ReadAllText(standalone["licenses/wpf-notices.txt"]).Contains("Json.NET", StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Review the Windows Forms and WPF notices for this SDK before distributing.");

string output = Directory.CreateDirectory(Path.Combine("dist", "packages", version)).FullName;
var staged = new List<(string Temp, string Destination)>();
string Stage(string name)
{
    string destination = Path.Combine(output, name);
    string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
    staged.Add((temp, destination));
    return temp;
}
try
{
    string[] sums = [Pack("lite", lightweight), Pack("standalone", standalone)];
    File.WriteAllLines(Stage("SHA256SUMS.txt"), sums, Encoding.ASCII);
    foreach (var item in staged) File.Move(item.Temp, item.Destination, overwrite: true);
    Console.WriteLine($"Verified both packages for {version} (.NET {runtime}) in {output}");
}
finally
{
    foreach (var item in staged) File.Delete(item.Temp);
}

string Pack(string edition, Dictionary<string, string> files)
{
    string name = $"Soritgil-{version}-win-x64-{edition}.zip";
    string temp = Stage(name);
    using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
        foreach (var (entry, file) in files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var item = zip.CreateEntry(entry, CompressionLevel.Fastest);
            // Use the release date so rebuilding the same inputs does not change ZIP hashes.
            item.LastWriteTime = new DateTimeOffset(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
            using var source = File.OpenRead(file);
            using var destination = item.Open();
            source.CopyTo(destination);
        }
    using (var zip = ZipFile.OpenRead(temp))
    {
        foreach (var (entry, file) in files)
        {
            using var archived = zip.GetEntry(entry)!.Open();
            using var original = File.OpenRead(file);
            if (!SHA256.HashData(archived).SequenceEqual(SHA256.HashData(original)))
                throw new InvalidDataException($"Archive mismatch: {entry}");
        }
    }
    return $"{FileHash(temp)}  {name}";
}

// Read the .NET 10 single-file manifest. Only consume entries declared by the
// app and its two runtime packs, including compressed DLLs and localized resources.
(string Runtime, string App, string Core) Inspect(string path, bool standalone)
{
    var info = FileVersionInfo.GetVersionInfo(Path.GetFullPath(path));
    if (info.ProductVersion != version || info.LegalCopyright != copyright)
        throw new InvalidDataException($"Unexpected version or copyright in {path}.");
    byte[] bytes = File.ReadAllBytes(path);
    using var host = new PEReader(new MemoryStream(bytes));
    if (host.PEHeaders.CoffHeader.Machine != Machine.Amd64)
        throw new InvalidDataException($"Expected an x64 executable: {path}");
    // The SDK host has its own CodeView record. Allow its build path, but not a user profile.
    foreach (var entry in host.ReadDebugDirectory())
        if (entry.Type == DebugDirectoryEntryType.CodeView)
            CheckText(host.ReadCodeViewDebugDirectoryData(entry).Path, path);
    ReadOnlySpan<byte> marker = [0x8b, 0x12, 0x02, 0xb9, 0x6a, 0x61, 0x20, 0x38,
                                 0x72, 0x7b, 0x93, 0x02, 0x14, 0xd7, 0xa0, 0x32];
    int pos = bytes.AsSpan().IndexOf(marker);
    if (pos < 8) throw new InvalidDataException($"Missing .NET bundle in {path}.");
    using var reader = new BinaryReader(new MemoryStream(bytes));
    reader.BaseStream.Position = BitConverter.ToInt64(bytes, pos - 8);
    if (reader.ReadUInt32() != 6 || reader.ReadUInt32() != 0)
        throw new InvalidDataException("Review new .NET bundle format before packaging.");
    int count = reader.ReadInt32();
    reader.ReadString(); // bundle ID
    reader.BaseStream.Position += 40; // deps and runtimeconfig locations, flags
    var entries = new Dictionary<string, (int Offset, int Size, int Compressed, byte Type)>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < count; i++)
    {
        int offset = checked((int)reader.ReadInt64());
        int size = checked((int)reader.ReadInt64());
        int compressed = checked((int)reader.ReadInt64());
        byte type = reader.ReadByte();
        string name = reader.ReadString().Replace('\\', '/');
        if (!entries.TryAdd(name, (offset, size, compressed, type)))
            throw new InvalidDataException($"Duplicate entry in {path}: {name}");
    }

    byte[] ReadEntry(string name, byte type)
    {
        if (!entries.Remove(name, out var item) || item.Type != type)
            throw new InvalidDataException($"Missing or incorrect entry in {path}: {name}");
        if (item.Compressed == 0) return bytes.AsSpan(item.Offset, item.Size).ToArray();
        using var stream = new MemoryStream(bytes, item.Offset, item.Compressed);
        using var decoded = new DeflateStream(stream, CompressionMode.Decompress);
        byte[] data = new byte[item.Size];
        decoded.ReadExactly(data);
        if (decoded.ReadByte() != -1) throw new InvalidDataException($"Wrong bundle entry size: {name}");
        return data;
    }

    string InspectApp(string name)
    {
        var data = ReadEntry(name, 1);
        CheckMetadata(data, name);
        using var pe = new PEReader(new MemoryStream(data));
        if (pe.ReadDebugDirectory().Any(d => d.Type is DebugDirectoryEntryType.EmbeddedPortablePdb or DebugDirectoryEntryType.CodeView))
            throw new InvalidDataException($"Debug records in {name}");
        return Convert.ToHexString(SHA256.HashData(data));
    }

    JsonDocument ReadJson(string name, byte type)
    {
        var data = ReadEntry(name, type);
        CheckMetadata(data, name);
        return JsonDocument.Parse(data, new JsonDocumentOptions { AllowDuplicateProperties = false });
    }

    using var config = ReadJson("Soritgil.runtimeconfig.json", 4);
    var options = config.RootElement.GetProperty("runtimeOptions");
    if (options.GetProperty("tfm").GetString() != "net10.0" ||
        options.TryGetProperty(standalone ? "frameworks" : "includedFrameworks", out _))
        throw new InvalidDataException($"Unexpected framework or edition in {path}.");
    var frameworks = options.GetProperty(standalone ? "includedFrameworks" : "frameworks").EnumerateArray().ToArray();
    if (!frameworks.Select(f => f.GetProperty("name").GetString()).Order(StringComparer.Ordinal)
        .SequenceEqual(["Microsoft.NETCore.App", "Microsoft.WindowsDesktop.App"]))
        throw new InvalidDataException($"Unexpected runtime names in {path}.");
    string runtime = frameworks.Select(f => f.GetProperty("version").GetString()!).Distinct().Single();
    if (!Version.TryParse(runtime, out var target) || target.Major != 10 || target.Minor != 0 || target.Build < 0)
        throw new InvalidDataException($"Unexpected runtime version in {path}: {runtime}");

    using var deps = ReadJson("Soritgil.deps.json", 3);
    VerifyDependencies(deps.RootElement, standalone ? runtime : null, ReadEntry);
    var app = InspectApp("Soritgil.dll");
    var library = InspectApp("Soritgil.Core.dll");
    if (entries.Count != 0) throw new InvalidDataException($"Unexpected entry in {path}: {entries.Keys.First()}");
    return (runtime, app, library);
}

static void CheckMetadata(byte[] data, string name)
{
    CheckText(Encoding.UTF8.GetString(data), name);
    // UTF-16 strings in assembly metadata can begin on either byte boundary.
    CheckText(Encoding.Unicode.GetString(data), name);
    if (data.Length > 1) CheckText(Encoding.Unicode.GetString(data, 1, data.Length - 1), name);
}

static void CheckText(string text, string name)
{
    text = text.Replace('\\', '/').Replace("//", "/");
    foreach (string value in new[] { Environment.CurrentDirectory, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                     "/Users/", "/home/", "github.com/", "github.com:", "raw.githubusercontent.com/",
                                     "RepositoryUrl", "Soritgil.Tests" })
        if (value.Length != 0 && text.Contains(value.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Development metadata in {name}");
}

void VerifyDependencies(JsonElement deps, string? runtime, Func<string, byte, byte[]> readEntry)
{
    const string framework = ".NETCoreApp,Version=v10.0";
    const string targetName = framework + "/win-x64";
    if (deps.GetProperty("runtimeTarget").GetProperty("name").GetString() != targetName)
        throw new InvalidDataException("Unexpected runtime target in Soritgil.deps.json.");
    var targets = deps.GetProperty("targets");
    RequireNames(targets, [framework, targetName]);
    RequireNames(targets.GetProperty(framework), []);
    var target = targets.GetProperty(targetName);
    var dependencies = target.GetProperty($"Soritgil/{version}").GetProperty("dependencies");
    var packages = new Dictionary<string, string> { ["Soritgil.Core"] = version };
    var files = new Dictionary<string, (string Package, string Group, string Source)>();
    if (runtime != null)
    {
        // Desktop overrides shared assemblies in NETCore. Satellite resources are
        // present in the bundle and RuntimeList.xml but absent from deps.json.
        foreach (string component in new[] { "NETCore", "WindowsDesktop" })
        {
            string pack = RuntimePack(component.ToLowerInvariant(), runtime);
            string package = $"runtimepack.Microsoft.{component}.App.Runtime.win-x64";
            packages.Add(package, runtime);
            var manifest = XDocument.Load(Path.Combine(pack, "data/RuntimeList.xml"));
            foreach (var file in manifest.Root!.Elements("File"))
            {
                if ((bool?)file.Attribute("DropFromSingleFile") == true) continue;
                string group = (string?)file.Attribute("Type") switch
                {
                    "Managed" => "runtime", "Native" => "native", "Resources" => "resources",
                    _ => throw new InvalidDataException($"Unknown runtime asset in {package}.")
                };
                string source = file.Attribute("Path")!.Value.Replace('\\', '/');
                string prefix = group == "native" ? "runtimes/win-x64/native/" : "runtimes/win-x64/lib/net10.0/";
                if (!source.StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidDataException($"Unexpected runtime path: {source}");
                files[source[prefix.Length..]] = (package, group, Path.Combine(pack, source));
            }
        }
    }
    RequireNames(dependencies, packages.Keys);
    foreach (var (name, expected) in packages)
        if (dependencies.GetProperty(name).GetString() != expected)
            throw new InvalidDataException($"Unexpected dependency version: {name}");
    packages.Add("Soritgil", version);
    var names = packages.Select(p => $"{p.Key}/{p.Value}");
    RequireNames(deps.GetProperty("libraries"), names);
    RequireNames(target, names);
    foreach (var (name, release) in packages)
    {
        var entry = target.GetProperty($"{name}/{release}");
        if (name is "Soritgil" or "Soritgil.Core")
        {
            RequireNames(entry, name == "Soritgil" ? ["runtime", "dependencies"] : ["runtime"]);
            RequireNames(entry.GetProperty("runtime"), [name + ".dll"]);
            continue;
        }
        var groups = files.Where(f => f.Value.Package == name && f.Value.Group != "resources").GroupBy(f => f.Value.Group);
        RequireNames(entry, groups.Select(g => g.Key));
        foreach (var group in groups) RequireNames(entry.GetProperty(group.Key), group.Select(f => f.Key));
    }
    foreach (var (name, file) in files)
    {
        var data = readEntry(name, file.Group == "native" ? (byte)2 : (byte)1);
        if (Convert.ToHexString(SHA256.HashData(data)) != FileHash(file.Source))
            throw new InvalidDataException($"Runtime file differs from {file.Package}: {name}");
    }
}

static void RequireNames(JsonElement obj, IEnumerable<string> expected)
{
    if (!expected.ToHashSet(StringComparer.Ordinal).SetEquals(obj.EnumerateObject().Select(p => p.Name)))
        throw new InvalidDataException("Unexpected or missing item in Soritgil.deps.json.");
}
