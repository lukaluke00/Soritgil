using System.Runtime.InteropServices;
using System.Threading;

namespace Soritgil;

internal enum Role { Console, Multimedia, Communications }
internal readonly record struct OutputRoute(string? Console, string? Media, string? Calls)
{
    public string? this[Role role] => role switch { Role.Console => Console, Role.Multimedia => Media, _ => Calls };
    public bool Complete => !string.IsNullOrWhiteSpace(Console) && !string.IsNullOrWhiteSpace(Media) && !string.IsNullOrWhiteSpace(Calls);
    public bool Connected(Snapshot state) =>
        (Console == null || state.Find(Console) != null) && (Media == null || state.Find(Media) != null) &&
        (Calls == null || state.Find(Calls) != null);
}

internal sealed record Snapshot(Output[] Devices, string? Console, string? Media, string? Calls)
{
    public Output[] Inputs { get; init; } = [];
    public OutputRoute InputRoute { get; init; }
    public bool InputReadFailed { get; init; }
    public Output? FindInput(string? id) => Array.Find(Inputs, d => d.Id == id);
    internal Snapshot ForInput() => new(Inputs, InputRoute.Console, InputRoute.Media, InputRoute.Calls);
    public Output? Find(string? id) => Array.Find(Devices, d => d.Id == id);
    public OutputRoute Route => new(Console, Media, Calls);
    public string? this[Role role] => Route[role];
    public static readonly Snapshot Empty = new([], null, null, null);
    public bool Same(Snapshot other) => Route == other.Route && Devices.SequenceEqual(other.Devices) &&
        InputReadFailed == other.InputReadFailed && InputRoute == other.InputRoute && Inputs.SequenceEqual(other.Inputs);
}
internal interface IAudio
{
    Snapshot Read();
    void Set(Role role, string id);
    void SetInput(Role role, string id) => throw new NotSupportedException();
}

internal static partial class Switcher
{
    public static Snapshot Change(IAudio audio, Snapshot before, string id, bool linkCalls) =>
        Route(audio, before, new(id, id, linkCalls ? id : before.Calls));

    public static Snapshot ApplyProfile(IAudio audio, Snapshot before, AudioProfile profile) =>
        new RouteHistory().ApplyProfile(audio, before, profile);

    // Undo can restore separate console and multimedia defaults. Normal switches use one output for both.
    internal static Snapshot Route(IAudio audio, Snapshot before, OutputRoute target)
    {
        if (!target.Connected(before)) throw new InvalidOperationException(T("NotConnected"));
        var roles = Enum.GetValues<Role>();
        bool Correct(Snapshot state) => roles.All(r => target[r] == null || state[r] == target[r]);
        if (Correct(before)) return before;
        var state = before;
        var writes = new Dictionary<Role, string>();
        // A console write can also move the other defaults to that same device.
        bool External(Role role, string id) => id != before[role] &&
            id != writes.GetValueOrDefault(role) && id != writes.GetValueOrDefault(Role.Console);
        bool Conflict(Snapshot current) => roles.Any(r => current[r] is { } id && External(r, id));
        Exception? error = null;
        try
        {
            // Some Windows configurations couple the general and communications roles.
            foreach (var role in roles)
            {
                if (target[role] is not { } desired || state[role] == desired) continue;
                writes[role] = desired;
                audio.Set(role, desired);
                state = audio.Read();
                if (!target.Connected(state) || Conflict(state)) break;
            }
            for (int n = 0; n < 5 && target.Connected(state) && !Correct(state) && !Conflict(state); n++) { Thread.Sleep(35); state = audio.Read(); }
            if (target.Connected(state) && Correct(state)) return state;
        }
        catch (Exception ex) { error = ex; }

        // Keep system exception details out of user-facing messages.
        string cause = error != null ? "WindowsSwitchFailed" : target.Connected(state) ? "VerifyFailed" : "LostDevice";
        string recovery;
        try { Restore(audio, before, External); recovery = "FailedRestored"; }
        catch (RecoveryReadFailure) { recovery = "RecoveryUnverified"; }
        catch { recovery = "Failed"; }
        throw new InvalidOperationException(T(cause) + " " + T(recovery), error);
    }

    private sealed class RecoveryReadFailure(Exception error) : InvalidOperationException(T("RecoveryUnverified"), error) { }

    public static void Restore(IAudio audio, Snapshot before, Func<Role, string, bool>? external = null)
    {
        // Share a short retry budget across all roles. Retry the read for the same
        // role, never a write or a restoration based on a stale snapshot.
        int retries = 3;
        Snapshot ReadCurrent()
        {
            while (true)
            {
                try
                {
                    var current = audio.Read();
                    if (ReferenceEquals(current, Snapshot.Empty)) throw new InvalidOperationException();
                    return current;
                }
                catch (Exception ex)
                {
                    if (retries-- <= 0) throw new RecoveryReadFailure(ex);
                    Thread.Sleep(25);
                }
            }
        }

        var roles = Enum.GetValues<Role>();
        var preserve = new Dictionary<Role, string>();
        string? restoredConsole = null;
        foreach (var role in roles)
        {
            var current = ReadCurrent();
            // Capture other apps' choices before restoring console, which may
            // otherwise drag a new communications default back with it.
            if (external != null)
                foreach (var other in roles)
                    if (current[other] is { } value && value != restoredConsole && external(other, value))
                        preserve[other] = value;
            var id = preserve.GetValueOrDefault(role) ?? before[role];
            if (id == null || current[role] == id || current.Find(id) == null) continue;
            if (role == Role.Console) restoredConsole = id;
            try { audio.Set(role, id); }
            catch { /* attempt remaining roles even when one disappeared */ }
        }
        var final = ReadCurrent();
        for (int n = 0; n < 5 && before.Route != final.Route; n++) { Thread.Sleep(35); final = ReadCurrent(); }
        if (before.Route != final.Route || !before.Route.Connected(final)) throw new InvalidOperationException(T("RestoreFailed"));
    }
}

internal sealed class WindowsAudio : IAudio
{
    public Snapshot Read()
    {
        var e = (IEnum)new Enumerator();
        try
        {
            var outputs = ReadFlow(e, 0);
            try
            {
                // Enumerate capture endpoints only. No recording stream is opened.
                var inputs = ReadFlow(e, 1);
                return outputs with { Inputs = inputs.Devices, InputRoute = inputs.Route };
            }
            catch (COMException) { return outputs with { InputReadFailed = true }; }
            catch (UnauthorizedAccessException) { return outputs with { InputReadFailed = true }; }
        }
        finally { Marshal.ReleaseComObject(e); }
    }

    private static Snapshot ReadFlow(IEnum e, int flow)
    {
        e.EnumAudioEndpoints(flow, 1, out var collection);
        List<Output> devices = [];
        try
        {
            collection.GetCount(out uint count);
            for (uint i = 0; i < count; i++)
            {
                collection.Item(i, out var d);
                try
                {
                    d.GetId(out string id);
                    devices.Add(new(id, Name(d) ?? id));
                }
                finally { Marshal.ReleaseComObject(d); }
            }
        }
        finally { Marshal.ReleaseComObject(collection); }
        string? Default(Role role)
        {
            try
            {
                e.GetDefaultAudioEndpoint(flow, role, out var device);
                try { device.GetId(out string id); return id; } finally { Marshal.ReleaseComObject(device); }
            }
            catch (COMException ex) when (ex.HResult == unchecked((int)0x80070490)) { return null; }
        }
        return new(devices.OrderBy(x => x.Name).ThenBy(x => x.Id).ToArray(), Default(Role.Console), Default(Role.Multimedia), Default(Role.Communications));
    }

    static string? Name(IDevice d)
    {
        d.OpenPropertyStore(0, out var store);
        try
        {
            PropertyKey key = new() { Format = new("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
            store.GetValue(ref key, out var value);
            try { return value.Type == 31 ? Marshal.PtrToStringUni(value.Pointer) : null; }
            finally { PropVariantClear(ref value); }
        }
        finally { Marshal.ReleaseComObject(store); }
    }

    // SetDefaultEndpoint infers the flow from the ID. Never submit an ID from the other list.
    public void Set(Role role, string id) => SetDefault(role, id, Read().Find(id));
    public void SetInput(Role role, string id) => SetDefault(role, id, Read().FindInput(id));
    private static void SetDefault(Role role, string id, Output? active)
    {
        if (active == null) throw new InvalidOperationException(T("NotConnected"));
        var p = (IPolicyConfig)new PolicyConfigClient();
        try { p.SetDefaultEndpoint(id, role); } finally { Marshal.ReleaseComObject(p); }
    }
    public static void CheckPolicyInterface()
    {
        var policy = (IPolicyConfig)new PolicyConfigClient();
        Marshal.ReleaseComObject(policy);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct PropertyKey { public Guid Format; public uint Id; }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Variant { [FieldOffset(0)] public ushort Type; [FieldOffset(8)] public IntPtr Pointer; }
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnum
    {
        void EnumAudioEndpoints(int flow, uint mask, out IDevices list);
        void GetDefaultAudioEndpoint(int flow, Role role, out IDevice device);
    }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices
    {
        void GetCount(out uint n);
        void Item(uint i, out IDevice device);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice
    {
        void Activate();
        void OpenPropertyStore(uint mode, out IStore store);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IStore
    {
        void GetCount(); void GetAt();
        void GetValue(ref PropertyKey key, out Variant val);
    }
    [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }
    [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        // The first ten slots are intentionally unused, in IPolicyConfig (not Vista) order.
        void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat();
        void GetProcessingPeriod(); void SetProcessingPeriod(); void GetShareMode(); void SetShareMode();
        void GetPropertyValue(); void SetPropertyValue();
        void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, Role role);
    }
}
