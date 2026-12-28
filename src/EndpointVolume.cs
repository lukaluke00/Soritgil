using System.Runtime.InteropServices;

namespace Soritgil;

internal readonly record struct EndpointLevel(float Scalar, bool Muted);

internal interface IEndpointVolume
{
    EndpointLevel ReadLevel(string id);
    void SetLevel(string id, float scalar);
}

internal sealed class WindowsEndpointVolume : IEndpointVolume
{
    public EndpointLevel ReadLevel(string id)
    {
        EndpointLevel result = default;
        WithVolume(id, volume =>
        {
            volume.GetMasterVolumeLevelScalar(out float scalar);
            if (!(scalar >= 0 && scalar <= 1)) throw new COMException("Invalid device volume.");
            volume.GetMute(out bool muted);
            result = new(scalar, muted);
        });
        return result;
    }

    public void SetLevel(string id, float scalar)
    {
        if (!(scalar >= 0 && scalar <= 1)) throw new ArgumentOutOfRangeException(nameof(scalar));
        WithVolume(id, volume => volume.SetMasterVolumeLevelScalar(scalar, IntPtr.Zero));
    }

    private static void WithVolume(string id, Action<IAudioEndpointVolume> use)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Contains('\0')) throw new ArgumentException(nameof(id));
        const int render = 0;
        const uint active = 1, clsctxAll = 23;
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        try
        {
            enumerator.GetDevice(id, out var device);
            try
            {
                // GetDevice also resolves microphones and inactive endpoints.
                ((IMMEndpoint)device).GetDataFlow(out int flow);
                device.GetState(out uint state);
                if (flow != render || state != active) throw new InvalidOperationException(T("NotConnected"));
                var iid = typeof(IAudioEndpointVolume).GUID;
                device.Activate(ref iid, clsctxAll, IntPtr.Zero, out var volume);
                try { use(volume); }
                finally { Marshal.ReleaseComObject(volume); }
            }
            finally { Marshal.ReleaseComObject(device); }
        }
        finally { Marshal.ReleaseComObject(enumerator); }
    }

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

    // Keep slots in Windows SDK order through the last method used by each interface.
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        void EnumAudioEndpoints(int flow, uint mask, out IntPtr devices);
        void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        void Activate(ref Guid iid, uint context, IntPtr args, out IAudioEndpointVolume volume);
        void OpenPropertyStore(uint access, out IntPtr properties);
        void GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetState(out uint state);
    }

    [ComImport, Guid("1BE09788-6894-4089-8586-9A2A6C265AC5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMEndpoint { void GetDataFlow(out int flow); }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        void RegisterControlChangeNotify(IntPtr callback);
        void UnregisterControlChangeNotify(IntPtr callback);
        void GetChannelCount(out uint count);
        void SetMasterVolumeLevel(float db, IntPtr context);
        void SetMasterVolumeLevelScalar(float scalar, IntPtr context);
        void GetMasterVolumeLevel(out float db);
        void GetMasterVolumeLevelScalar(out float scalar);
        void SetChannelVolumeLevel(uint channel, float db, IntPtr context);
        void SetChannelVolumeLevelScalar(uint channel, float scalar, IntPtr context);
        void GetChannelVolumeLevel(uint channel, out float db);
        void GetChannelVolumeLevelScalar(uint channel, out float scalar);
        void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr context);
        void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
