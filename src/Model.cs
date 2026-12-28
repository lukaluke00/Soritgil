global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Windows;
global using System.Windows.Input;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Soritgil;

internal enum UiMode { System, Light, Dark }
internal enum Tint { System, Blue, Mint, Violet }
internal enum Notice { BottomCenter, BottomRight, Off }
internal enum NoticeLength { Short, Normal, Long }
internal enum VolumeMode { Keep, Set, Limit }

internal readonly record struct Shortcut(ModifierKeys Mods, Key Key)
{
    public static readonly Key[] Keys = [
        ..Enumerable.Range(0,10).Select(i => Key.D0+i),
        ..Enumerable.Range(0,10).Select(i => Key.NumPad0+i),
        ..Enumerable.Range(0,26).Select(i => Key.A+i),
        ..Enumerable.Range(0,11).Select(i => Key.F1+i),
        Key.Space
    ];
    public static readonly ModifierKeys[] Modifiers = [ModifierKeys.Control, ModifierKeys.Alt, ModifierKeys.Shift, ModifierKeys.Windows];
    public static string ModName(ModifierKeys mod) => mod switch { ModifierKeys.Windows => "Win", ModifierKeys.Control => "Ctrl", _ => mod.ToString() };
    public static string KeyName(Key value) => value switch
    {
        >= Key.D0 and <= Key.D9 => (value - Key.D0).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num " + (value - Key.NumPad0),
        _ => value.ToString()
    };
    public static bool ValidMods(ModifierKeys mods) => (int)mods is > 0 and <= 15;
    public override string ToString()
    {
        var flags = Mods;
        return string.Join(" + ", Modifiers.Where(m => flags.HasFlag(m)).Select(ModName).Append(KeyName(Key)));
    }
}
internal sealed record Slot(Output Device, Shortcut Hotkey);
internal sealed record AudioProfile(string Name, Output Playback, Output? Calls, Shortcut? Hotkey = null,
    VolumeMode VolumeMode = VolumeMode.Keep, int? VolumePercent = null)
{
    public void ValidateVolume()
    {
        if (!Enum.IsDefined(VolumeMode) ||
            (VolumeMode == VolumeMode.Keep ? VolumePercent != null : VolumePercent is not (>= 0 and <= 100)))
            throw new InvalidDataException(T("BadVolume"));
    }

    [JsonIgnore]
    public string? VolumeLabel => VolumeMode switch
    {
        VolumeMode.Set => T("SetPercent", VolumePercent!.Value),
        VolumeMode.Limit => T("LimitPercent", VolumePercent!.Value),
        _ => null
    };

    public bool Available(Snapshot state) => state.Find(Playback.Id) != null && (Calls == null || state.Find(Calls.Id) != null);
    public bool Matches(Snapshot state) => state.Console == Playback.Id && state.Media == Playback.Id &&
        (Calls == null || state.Calls == Calls.Id);
    public bool VolumeMatches(EndpointLevel? current) => VolumeMode == VolumeMode.Keep ||
        (current is { } level && (VolumeMode == VolumeMode.Set
            ? VolumeChange.Percent(level.Scalar) == VolumePercent
            : VolumeChange.Percent(level.Scalar) <= VolumePercent));
}
internal readonly record struct HotkeyTarget(string? DeviceId, AudioProfile? Profile = null, bool Undo = false);
internal sealed record Preferences
{
    public List<Slot> Slots { get; init; } = [];
    public List<AudioProfile> Profiles { get; init; } = [];
    public ModifierKeys Common { get; init; } = ModifierKeys.Control | ModifierKeys.Alt;
    public Shortcut Cycle { get; init; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.D0);
    public Shortcut? UndoShortcut { get; init; }
    public bool LinkCalls { get; init; }
    public bool Compact { get; init; }
    public UiLanguage Language { get; init; }
    public Dictionary<string, string> Aliases { get; init; } = new();

    public string Display(Output device) => device.Display(Aliases);

    public string Summary(AudioProfile profile, Snapshot state)
    {
        string Label(Output device) => Display(state.Find(device.Id) ?? device);
        var outputs = T("ProfileSummary", Label(profile.Playback), profile.Calls == null ? T("Keep") : Label(profile.Calls));
        return profile.VolumeLabel is { } volume ? $"{volume}    {outputs}" : outputs;
    }

    public Preferences WithProfile(int index, AudioProfile profile)
    {
        var profiles = Profiles.ToList();
        profile = profile with { Name = profile.Name.Trim() };
        if (index == -1) profiles.Add(profile);
        else profiles[index] = profile;
        return this with { Profiles = profiles };
    }

    public Preferences WithoutProfile(int index)
    {
        var profiles = Profiles.ToList();
        profiles.RemoveAt(index);
        return this with { Profiles = profiles };
    }

    public Preferences WithAlias(string deviceId, string value)
    {
        var trimmed = value.Trim();
        var updated = new Dictionary<string, string>(Aliases);
        if (trimmed.Length == 0) updated.Remove(deviceId);
        else
        {
            if (!Output.ValidAlias(trimmed)) throw new InvalidDataException(T("AliasError"));
            updated[deviceId] = trimmed;
        }
        return this with { Aliases = updated };
    }

    public UiMode Mode { get; init; }
    public Tint Accent { get; init; }
    public Notice Notification { get; init; }
    public NoticeLength Duration { get; init; } = NoticeLength.Normal;
    [JsonIgnore]
    public int NotificationMs => Duration switch { NoticeLength.Short => 1100, NoticeLength.Long => 5000, _ => 2500 };

    public static Preferences Suggest(Snapshot snapshot) =>
        new Preferences().WithDevices(OutputOrder.Suggest(snapshot.Devices, snapshot.Console));

    public Preferences WithDevices(IEnumerable<Output> selected)
    {
        var items = selected.ToArray();
        var previous = Slots.Where(s => items.Any(o => o.Id == s.Device.Id)).ToDictionary(s => s.Device.Id);
        var used = previous.Values.Select(s => s.Hotkey).Append(Cycle).ToHashSet();
        if (UndoShortcut is { } undo) used.Add(undo);
        foreach (var profile in Profiles)
            if (profile.Hotkey is { } key) used.Add(key);
        var result = new List<Slot>();
        foreach (var item in items)
        {
            if (previous.TryGetValue(item.Id, out var slot)) result.Add(slot with { Device = item });
            else
            {
                var hotkey = Enumerable.Range(1, 9).Select(i => new Shortcut(Common, Key.D0 + i)).FirstOrDefault(k => !used.Contains(k));
                if (hotkey == default) throw new InvalidOperationException(T("NoNumber"));
                result.Add(new(item, hotkey));
                used.Add(hotkey);
            }
        }
        return this with { Slots = result };
    }
    public Preferences ChangeShortcut(int index, Shortcut value)
    {
        // -2 means all modifiers, -1 is the cycle command.
        var list = Slots.Select((s, i) => index == -2 ? s with { Hotkey = s.Hotkey with { Mods = value.Mods } } :
            index == i ? s with { Hotkey = value } : s).ToList();
        return this with
        {
            Slots = list,
            Common = index == -2 ? value.Mods : Common,
            Cycle = index == -2 ? Cycle with { Mods = value.Mods } : index == -1 ? value : Cycle
        };
    }
    public Dictionary<Shortcut, HotkeyTarget> Bindings()
    {
        if (Aliases == null || Aliases.Any(a => string.IsNullOrWhiteSpace(a.Key) || !Output.ValidAlias(a.Value)))
            throw new InvalidDataException(T("AliasError"));
        if (!Enum.IsDefined(Language) || !Enum.IsDefined(Mode) || !Enum.IsDefined(Accent) ||
            !Enum.IsDefined(Notification) || !Enum.IsDefined(Duration) || !Shortcut.ValidMods(Common))
            throw new InvalidDataException(T("BadSettings"));
        if (Slots is null || Slots.Count is < 1 or > 9) throw new InvalidDataException(T("Limit"));
        Dictionary<Shortcut, HotkeyTarget> keys = new();
        void Add(Shortcut k, HotkeyTarget target)
        {
            if (!Shortcut.ValidMods(k.Mods) || !Shortcut.Keys.Contains(k.Key))
                throw new InvalidDataException(T("KeyRequired"));
            if (!keys.TryAdd(k, target)) throw new InvalidDataException(T("Duplicate", k));
        }
        Add(Cycle, new(null));
        if (UndoShortcut is { } undo) Add(undo, new(null, Undo: true));
        var devices = new HashSet<string>();
        static bool Valid(Output? device) => !string.IsNullOrWhiteSpace(device?.Id) && !string.IsNullOrWhiteSpace(device.Name);
        foreach (var s in Slots)
        {
            if (s == null || !Valid(s.Device) || !devices.Add(s.Device.Id))
                throw new InvalidDataException(T("BadDevices"));
            Add(s.Hotkey, new(s.Device.Id));
        }
        if (Profiles == null) throw new InvalidDataException(T("BadSettings"));
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in Profiles)
        {
            if (profile == null || !Output.ValidAlias(profile.Name) || profile.Name != profile.Name.Trim())
                throw new InvalidDataException(T("BadProfileName"));
            if (!names.Add(profile.Name)) throw new InvalidDataException(T("DuplicateProfile"));
            if (!Valid(profile.Playback) || profile.Calls != null && !Valid(profile.Calls))
                throw new InvalidDataException(T("BadDevices"));
            profile.ValidateVolume();
            if (profile.Hotkey is { } key) Add(key, new(null, profile));
        }
        return keys;
    }
    public string? Next(Snapshot state) =>
        OutputOrder.Next(Slots.Select(s => s.Device.Id), state.Console, state.Devices);
}

internal sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    public static readonly string DefaultFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Soritgil", "settings.json");
    public Preferences? Load()
    {
        if (!File.Exists(path)) return null;
        var prefs = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path), Options) ?? throw new InvalidDataException();
        prefs.Bindings();
        return prefs;
    }
    public void Save(Preferences prefs)
    {
        prefs.Bindings();
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(prefs, Options));
            if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
