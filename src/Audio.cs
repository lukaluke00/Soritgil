using System.Runtime.InteropServices;
using System.Threading;

namespace Soritgil;

internal enum Role { Console, Multimedia, Communications }
internal sealed record Snapshot(Output[] Devices, string? Console, string? Media, string? Calls)
{
    public Output? Find(string? id) => Array.Find(Devices, d => d.Id == id);
    public string? this[Role role] => role switch { Role.Console => Console, Role.Multimedia => Media, _ => Calls };
    public static readonly Snapshot Empty = new([], null, null, null);
    public bool Same(Snapshot other) => Console == other.Console && Media == other.Media && Calls == other.Calls && Devices.SequenceEqual(other.Devices);
}
internal interface IAudio
{
    Snapshot Read();
    void Set(Role role, string id);
}

internal static class Switcher
{
    public static Snapshot Change(IAudio audio, Snapshot before, string id, bool linkCalls) =>
        Route(audio, before, id, linkCalls ? id : before.Calls);

    public static Snapshot ApplyProfile(IAudio audio, Snapshot before, AudioProfile profile) =>
        Route(audio, before, profile.Playback.Id, profile.Calls?.Id ?? before.Calls);

    private static Snapshot Route(IAudio audio, Snapshot before, string playback, string? calls)
    {
        bool Connected(Snapshot state) => state.Find(playback) != null && (calls == null || state.Find(calls) != null);
        if (!Connected(before)) throw new InvalidOperationException(T("NotConnected"));
        var roles = Enum.GetValues<Role>();
        string? Desired(Role r) => r == Role.Communications ? calls : playback;
        bool Correct(Snapshot state) => Connected(state) && roles.All(r => Desired(r) == null || state[r] == Desired(r));
        if (Correct(before)) return before;
        try
        {
            var state = before;
            // Some Windows configurations couple the general and communications roles.
            foreach (var role in roles)
            {
                if (Desired(role) is not { } desired || state[role] == desired) continue;
                audio.Set(role, desired);
                state = audio.Read();
                if (!Connected(state)) throw new InvalidOperationException(T("LostDevice"));
            }
            for (int n = 0; n < 5 && !Correct(state); n++) { Thread.Sleep(35); state = audio.Read(); }
            if (!Correct(state)) throw new InvalidOperationException(T("VerifyFailed"));
            return state;
        }
        catch (Exception ex)
        {
            bool restored = false;
            try { Restore(audio, before); restored = true; } catch { /* report the partial failure below */ }
            throw new InvalidOperationException(restored ? T("FailedRestored") : T("Failed"), ex);
        }
    }
    public static void Restore(IAudio audio, Snapshot before)
    {
        foreach (var role in Enum.GetValues<Role>())
        {
            try
            {
                var current = audio.Read();
                if (before[role] is { } id && current[role] != id && current.Find(id) != null) audio.Set(role, id);
            }
            catch { /* attempt remaining roles even when one disappeared */ }
        }
        var final = audio.Read();
        if (Enum.GetValues<Role>().Any(r => before[r] != final[r])) throw new InvalidOperationException(T("RestoreFailed"));
    }
}

internal sealed class WindowsAudio : IAudio
{
    public Snapshot Read()
    {
        var e = (IEnum)new Enumerator();
        try
        {
            e.EnumAudioEndpoints(0, 1, out var collection);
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
                    e.GetDefaultAudioEndpoint(0, role, out var device);
                    try { device.GetId(out string id); return id; } finally { Marshal.ReleaseComObject(device); }
                }
                catch (COMException ex) when (ex.HResult == unchecked((int)0x80070490)) { return null; }
            }
            return new(devices.OrderBy(x => x.Name).ThenBy(x => x.Id).ToArray(), Default(Role.Console), Default(Role.Multimedia), Default(Role.Communications));
        }
        finally { Marshal.ReleaseComObject(e); }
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

    // Isolate the undocumented policy API. The caller only passes IDs from active render endpoints.
    public void Set(Role role, string id)
    {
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
