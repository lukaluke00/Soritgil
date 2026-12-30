global using System;
global using System.Collections.Generic;
global using System.IO;
global using System.Linq;
global using System.Windows;
global using System.Windows.Input;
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
internal sealed record AudioProfile(string Name, Output? Playback, Output? Calls, Shortcut? Hotkey = null,
    VolumeMode VolumeMode = VolumeMode.Keep, int? VolumePercent = null,
    Output? Microphone = null, Output? CallsMicrophone = null, bool LinkMicrophone = false, bool LinkPlayback = false)
{
    [JsonIgnore] public bool UsesInputs => Microphone != null || CallsMicrophone != null || LinkMicrophone;
    [JsonIgnore] public bool UsesOutputs => Playback != null || Calls != null || LinkPlayback;

    public void Validate()
    {
        static bool Invalid(Output? d) => d != null && (string.IsNullOrWhiteSpace(d.Id) || string.IsNullOrWhiteSpace(d.Name));
        if (!UsesInputs && !UsesOutputs) throw new InvalidDataException(T("EmptyProfile"));
        if (Invalid(Playback) || Invalid(Calls) || Invalid(Microphone) || Invalid(CallsMicrophone) ||
            LinkMicrophone && CallsMicrophone != null || LinkPlayback && Calls != null)
            throw new InvalidDataException(T("BadDevices"));
        ValidateVolume();
    }

    public void ValidateVolume()
    {
        if (!Enum.IsDefined(VolumeMode) || Playback == null && VolumeMode != VolumeMode.Keep ||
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

    private static OutputRoute Target(OutputRoute route, Output? primary, Output? calls, bool link) =>
        new(primary?.Id ?? route.Console, primary?.Id ?? route.Media,
            link ? primary?.Id ?? route.Console : calls?.Id ?? route.Calls);
    internal OutputRoute OutputTarget(Snapshot state) => Target(state.Route, Playback, Calls, LinkPlayback);
    internal OutputRoute InputTarget(Snapshot state) => Target(state.InputRoute, Microphone, CallsMicrophone, LinkMicrophone);

    internal string? UnavailableReason(Snapshot state)
    {
        if (ReferenceEquals(state, Snapshot.Empty)) return T("RefreshError");
        List<string> missing = [];
        void Require(string key, Output? device, Output? found)
        {
            if (device != null && found == null) missing.Add(T(key) + " · " + device.Name);
        }
        Require("ProfilePlayback", Playback, state.Find(Playback?.Id));
        Require("ProfileCalls", Calls, state.Find(Calls?.Id));
        if (LinkPlayback && Playback == null && state.Find(state.Console) == null) missing.Add(T("ProfilePlayback"));
        if (UsesInputs && !state.InputReadFailed)
        {
            Require("Microphone", Microphone, state.FindInput(Microphone?.Id));
            Require("CallsMicrophone", CallsMicrophone, state.FindInput(CallsMicrophone?.Id));
        }
        if (missing.Count > 0) return T("NotConnected") + " " + string.Join(", ", missing);
        if (UsesInputs)
        {
            if (state.InputReadFailed) return T("InputReadFailed");
            if (!state.InputRoute.Complete || !state.InputRoute.Connected(state.ForInput())) return T("InputUnavailable");
            if (UsesOutputs && (!state.Route.Complete || !state.Route.Connected(state))) return T("OutputUnavailable");
        }
        return null;
    }

    public bool Available(Snapshot state) => UnavailableReason(state) == null;
    public bool Matches(Snapshot state) => Available(state) && state.Route == OutputTarget(state) &&
        (!UsesInputs || state.InputRoute == InputTarget(state));
    public bool VolumeMatches(EndpointLevel? current)
    {
        if (VolumeMode == VolumeMode.Keep) return true;
        if (current is not { } level || VolumePercent is not { } percent) return false;
        float target = percent / 100f;
        return VolumeMode == VolumeMode.Limit && level.Scalar <= target ||
            VolumeChange.WithinStep(level.Scalar, target);
    }
}
internal readonly record struct HotkeyTarget(string? DeviceId, AudioProfile? Profile = null, bool Undo = false, bool CycleProfiles = false);
internal sealed partial record Preferences
{
    public List<Slot> Slots { get; init; } = [];
    public List<AudioProfile> Profiles { get; init; } = [];
    public ModifierKeys Common { get; init; } = ModifierKeys.Control | ModifierKeys.Alt;
    public Shortcut Cycle { get; init; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.D0);
    public Shortcut? UndoShortcut { get; init; }
    public Shortcut? ProfileCycleShortcut { get; init; }
    public bool LinkCalls { get; init; }
    public bool Compact { get; init; }
    public UiLanguage Language { get; init; }
    public Dictionary<string, string> Aliases { get; init; } = new();

    public string Display(Output device) => device.Display(Aliases);

    [JsonIgnore]
    internal bool HasSetup => Slots.Count > 0 || Profiles.Any(p => p is { UsesInputs: true });

    internal string InputName(Snapshot state, string? id, Output? saved = null)
    {
        var connected = state.FindInput(id);
        var mic = connected ?? saved;
        if (mic == null) return T("None");
        string Name(Output d) => Aliases.GetValueOrDefault(d.Id) ?? d.Name;
        var name = Name(mic);
        // Offline choices have their own numbering so they never renumber connected mics.
        var peers = connected != null ? state.Inputs :
            DeviceReplacement.SavedInputs(this).Where(d => state.FindInput(d.Id) == null).DistinctBy(d => d.Id);
        var matches = peers.Where(d => string.Equals(name, Name(d), StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
        int index = Array.FindIndex(matches, d => d.Id == mic.Id);
        return matches.Length > 1 && index >= 0 ? $"{name} ({index + 1})" : name;
    }

    internal string InputChoice(Snapshot state, Output device)
    {
        var label = InputName(state, device.Id, device);
        return Aliases.ContainsKey(device.Id) ? $"{label}  ·  {device.Name}" : label;
    }

    internal IEnumerable<(string Label, string Value)> InputDetails(Snapshot state)
    {
        var route = state.InputRoute;
        if (state.InputReadFailed || ReferenceEquals(state, Snapshot.Empty))
        {
            yield return (T("MicShort"), T("InputReadFailed"));
            yield break;
        }
        if (state.Inputs.Length == 0)
        {
            yield return (T("MicShort"), T("NoInput"));
            yield break;
        }
        bool same = route.Console != null && route.Console == route.Calls;
        yield return (T(same ? "BothMics" : "MicShort"), InputName(state, route.Console));
        if (route.Media != route.Console) yield return (T("MediaMicShort"), InputName(state, route.Media));
        if (!same) yield return (T("CallsMicShort"), InputName(state, route.Calls));
    }

    public string Summary(AudioProfile profile, Snapshot state)
    {
        string Label(Output? device) => device == null ? T("Keep") : Display(state.Find(device.Id) ?? device);
        string Mic(Output? device) => device == null ? T("Keep") : InputName(state, device.Id, device);
        List<string> parts = [];
        if (profile.UsesOutputs)
        {
            var outputs = T("ProfileSummary", Label(profile.Playback), profile.LinkPlayback ? T("SameAsPlayback") : Label(profile.Calls));
            parts.Add(profile.VolumeLabel is { } volume ? $"{volume}    {outputs}" : outputs);
        }
        if (profile.UsesInputs)
            parts.Add(T("InputSummary", Mic(profile.Microphone), profile.LinkMicrophone ? T("SameAsMic") : Mic(profile.CallsMicrophone)));
        return string.Join("\n", parts);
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
        var used = previous.Values.Select(s => s.Hotkey).ToHashSet();
        if (UndoShortcut is { } undo) used.Add(undo);
        if (ProfileCycleShortcut is { } cycle) used.Add(cycle);
        foreach (var profile in Profiles)
            if (profile.Hotkey is { } key) used.Add(key);
        // A microphone-only setup may already use the dormant output shortcut.
        var outputCycle = Cycle;
        if (Slots.Count == 0 && items.Length > 0 && used.Contains(Cycle))
        {
            outputCycle = Shortcut.Keys.Where(k => k < Key.D1 || k > Key.D9)
                .Select(k => new Shortcut(Common, k)).FirstOrDefault(k => !used.Contains(k));
            if (outputCycle == default) throw new InvalidOperationException(T("NoNumber"));
        }
        used.Add(outputCycle);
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
        return this with { Slots = result, Cycle = outputCycle };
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
    public Dictionary<Shortcut, HotkeyTarget> Bindings(bool allowEmpty = false)
    {
        if (Aliases == null || Aliases.Any(a => string.IsNullOrWhiteSpace(a.Key) || !Output.ValidAlias(a.Value)))
            throw new InvalidDataException(T("AliasError"));
        if (!Enum.IsDefined(Language) || !Enum.IsDefined(Mode) || !Enum.IsDefined(Accent) ||
            !Enum.IsDefined(Notification) || !Enum.IsDefined(Duration) || !Shortcut.ValidMods(Common))
            throw new InvalidDataException(T("BadSettings"));
        if (Profiles == null) throw new InvalidDataException(T("BadSettings"));
        if (Slots is null || Slots.Count > 9 || !allowEmpty && !HasSetup) throw new InvalidDataException(T("Limit"));
        Dictionary<Shortcut, HotkeyTarget> keys = new();
        void Add(Shortcut k, HotkeyTarget target)
        {
            if (!Shortcut.ValidMods(k.Mods) || !Shortcut.Keys.Contains(k.Key))
                throw new InvalidDataException(T("KeyRequired"));
            if (!keys.TryAdd(k, target)) throw new InvalidDataException(T("Duplicate", k));
        }
        if (Slots.Count > 0) Add(Cycle, new(null));
        else if (!Shortcut.ValidMods(Cycle.Mods) || !Shortcut.Keys.Contains(Cycle.Key))
            throw new InvalidDataException(T("KeyRequired"));
        if (UndoShortcut is { } undo) Add(undo, new(null, Undo: true));
        if (ProfileCycleShortcut is { } cycle) Add(cycle, new(null, CycleProfiles: true));
        var devices = new HashSet<string>();
        static bool Valid(Output? device) => !string.IsNullOrWhiteSpace(device?.Id) && !string.IsNullOrWhiteSpace(device.Name);
        foreach (var s in Slots)
        {
            if (s == null || !Valid(s.Device) || !devices.Add(s.Device.Id))
                throw new InvalidDataException(T("BadDevices"));
            Add(s.Hotkey, new(s.Device.Id));
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in Profiles)
        {
            if (profile == null || !Output.ValidAlias(profile.Name) || profile.Name != profile.Name.Trim())
                throw new InvalidDataException(T("BadProfileName"));
            if (!names.Add(profile.Name)) throw new InvalidDataException(T("DuplicateProfile"));
            profile.Validate();
            if (profile.Hotkey is { } key) Add(key, new(null, profile));
        }
        // Keep the shortcut reserved in settings, but release it in Windows until a profile exists.
        if (Profiles.Count == 0 && ProfileCycleShortcut is { } dormant) keys.Remove(dormant);
        return keys;
    }
    public string? Next(Snapshot state) =>
        OutputOrder.Next(Slots.Select(s => s.Device.Id), state.Console, state.Devices);
}
