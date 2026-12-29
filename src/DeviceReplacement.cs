namespace Soritgil;

// One disconnected endpoint can occur in several profiles, and in multiple roles in one profile.
internal sealed record DeviceReplacement(Output Source, bool Input)
{
    internal static IEnumerable<Output> SavedInputs(Preferences prefs) =>
        prefs.Profiles.SelectMany(p => new[] { p.Microphone, p.CallsMicrophone }).OfType<Output>();

    internal static IEnumerable<DeviceReplacement> Missing(Preferences prefs, Snapshot state)
    {
        var outputs = prefs.Slots.Select(s => s.Device)
            .Concat(prefs.Profiles.SelectMany(p => new[] { p.Playback, p.Calls }).OfType<Output>());
        foreach (var device in outputs.DistinctBy(d => d.Id))
            if (state.Find(device.Id) == null) yield return new(device, false);
        if (state.InputReadFailed) yield break;
        foreach (var device in SavedInputs(prefs).DistinctBy(d => d.Id))
            if (state.FindInput(device.Id) == null) yield return new(device, true);
    }

    internal (Preferences Result, string Preview) Apply(Preferences prefs, Snapshot state, string targetId)
    {
        if (Input && state.InputReadFailed) throw new InvalidDataException(T("InputReadFailed"));
        var old = Source.Id;
        var candidates = Input ? state.Inputs : state.Devices;
        var target = candidates.FirstOrDefault(d => d.Id == targetId);
        if (!Missing(prefs, state).Contains(this) || target == null || targetId == old ||
            candidates.Count(d => d.Id == targetId) != 1)
            throw new InvalidDataException(T("ManagerChanged"));

        // Never merge favorite rows or silently discard one of two different names.
        if (!Input && prefs.Slots.Any(s => s.Device.Id == old) && prefs.Slots.Any(s => s.Device.Id == targetId))
            throw new InvalidDataException(T("ManagerFavoriteConflict"));
        var alias = prefs.Aliases.GetValueOrDefault(old);
        var existing = prefs.Aliases.GetValueOrDefault(targetId);
        if (alias != null && existing != null && alias != existing)
            throw new InvalidDataException(T("ManagerNameConflict"));

        var aliases = new Dictionary<string, string>(prefs.Aliases);
        if (aliases.Remove(old, out var transferred)) aliases[targetId] = transferred;
        List<string> preview = [];
        if (aliases.TryGetValue(targetId, out var name)) preview.Add($"{T("Alias")} · {name}");
        var slots = prefs.Slots.Select(slot =>
        {
            if (Input || slot.Device.Id != old) return slot;
            preview.Add($"{T("Outputs")} · {slot.Hotkey}");
            return slot with { Device = target };
        }).ToList();

        bool resetVolume = false;
        AudioProfile Update(AudioProfile profile)
        {
            bool primary = (Input ? profile.Microphone : profile.Playback)?.Id == old;
            bool calls = (Input ? profile.CallsMicrophone : profile.Calls)?.Id == old;
            if (!primary && !calls) return profile;

            List<string> changes = [];
            if (primary) changes.Add(T(Input ? "Microphone" : "ProfilePlayback"));
            if (calls || primary && (Input ? profile.LinkMicrophone : profile.LinkPlayback))
                changes.Add(T(Input ? "CallsMicrophone" : "ProfileCalls"));
            if (profile.Hotkey is { } key) changes.Add(key.ToString());
            if (!Input && primary && profile.VolumeLabel is { } volume)
            {
                changes.Add($"{volume} → {T("VolumeKeep")}");
                resetVolume = true;
            }
            preview.Add($"{profile.Name} · {string.Join(" · ", changes)}");
            return Input ? profile with
            {
                Microphone = primary ? target : profile.Microphone,
                CallsMicrophone = calls ? target : profile.CallsMicrophone
            } : profile with
            {
                Playback = primary ? target : profile.Playback,
                Calls = calls ? target : profile.Calls,
                VolumeMode = primary ? VolumeMode.Keep : profile.VolumeMode,
                VolumePercent = primary ? null : profile.VolumePercent
            };
        }
        var result = prefs with { Slots = slots, Profiles = prefs.Profiles.Select(Update).ToList(), Aliases = aliases };
        if (resetVolume) preview.Insert(0, T("ManagerVolumeReset"));
        return (result, string.Join("\n", preview));
    }
}
