using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soritgil;

internal enum SettingsStatus { Missing, Ready, Damaged, Unavailable }
internal sealed record SettingsInspection(SettingsStatus Status, Preferences? Current = null, Preferences? Backup = null);

internal sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static readonly string DefaultFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Soritgil", "settings.json");
    private (string? Current, string? Backup)? inspected;
    private bool unavailable;

    private static string? Read(string file)
    {
        // File.Exists also returns false on access errors, which are not a first run.
        try { return File.ReadAllText(file); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static Preferences? Parse(string? text)
    {
        if (text == null) return null;
        var prefs = JsonSerializer.Deserialize<Preferences>(text, Options) ?? throw new InvalidDataException();
        prefs.Bindings();
        return prefs;
    }

    private static Preferences? Validated(string? text)
    {
        try { return Parse(text); }
        catch (Exception ex) when (ex is JsonException or InvalidDataException) { return null; }
    }

    public Preferences? Load() => Parse(Read(path));

    internal SettingsInspection Inspect()
    {
        try
        {
            var text = Read(path);
            var current = Validated(text);
            var backup = current == null ? Read(path + ".bak") : null;
            inspected = (text, backup);
            unavailable = false;
            if (current != null) return new(SettingsStatus.Ready, current);
            if (text == null && backup == null) return new(SettingsStatus.Missing);
            return new(SettingsStatus.Damaged, Backup: Validated(backup));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            unavailable = true;
            return new(SettingsStatus.Unavailable);
        }
    }

    public void Save(Preferences prefs)
    {
        prefs.Bindings();
        if (unavailable) throw new IOException(T("SaveFailed"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var json = JsonSerializer.Serialize(prefs, Options);
            File.WriteAllText(temp, json);
            // Recheck the files behind the user's choice just before replacing anything.
            var current = Read(path);
            bool valid = Validated(current) != null;
            if (inspected is { } opened && (current != opened.Current || (!valid && Read(path + ".bak") != opened.Backup)))
                throw new InvalidOperationException(T("SettingsChanged"));

            if (current == null) File.Move(temp, path);
            else
            {
                // Replace and quarantine in one operation. A damaged file never rotates into .bak.
                var previous = valid ? path + ".bak" : path + ".corrupt-" + Guid.NewGuid().ToString("N");
                File.Replace(temp, path, previous);
            }
            if (inspected != null) inspected = (json, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
