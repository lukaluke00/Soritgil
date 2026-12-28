using System;
using System.Runtime.InteropServices;

// Measures the scalar endpoint peak only. No recording or audio data is collected.
internal static class Meter
{
    public static float? Peak(string id)
    {
        try
        {
            var e = (IEnum)new Enumerator();
            try
            {
                e.GetDevice(id, out var d);
                try
                {
                    var iid = typeof(IMeter).GUID;
                    d.Activate(ref iid, 23, IntPtr.Zero, out var meter);
                    try { meter.GetPeakValue(out float v); return v; }
                    finally { Marshal.ReleaseComObject(meter); }
                }
                finally { Marshal.ReleaseComObject(d); }
            }
            finally { Marshal.ReleaseComObject(e); }
        }
        catch (COMException) { return null; }
    }
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IEnum
    {
        void EnumAudioEndpoints(); void GetDefaultAudioEndpoint();
        void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice d);
    }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { void Activate(ref Guid guid, uint context, IntPtr args, out IMeter meter); }
    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { void GetPeakValue(out float peak); }
}
