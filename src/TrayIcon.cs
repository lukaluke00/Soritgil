using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Point = System.Drawing.Point;
using Cursor = System.Windows.Forms.Cursor;

namespace Soritgil;

internal sealed class TrayIcon : IDisposable
{
    private const int Callback = 0x8001;
    private readonly HwndSource window;
    private readonly System.Drawing.Icon icon;
    private readonly DispatcherTimer watch = new() { Interval = TimeSpan.FromMilliseconds(95) };
    private readonly uint taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private IconData data;
    private long entered, until;
    private int ticks;
    private bool over, disposed;
    private Point first;
    public event Action<Point>? Open;
    public event Action<Point>? Hover;
    public event Action? Leave;
    public event Action? Refresh;
    internal Func<Point> Pointer { get; set; } = () => Cursor.Position;
    internal Func<bool> MouseDown { get; set; } = () => System.Windows.Forms.Control.MouseButtons != System.Windows.Forms.MouseButtons.None;
    internal bool Hovering => over && !disposed;
    internal IntPtr Handle => window.Handle;
    internal TrayIcon()
    {
        window = new HwndSource(new HwndSourceParameters("Soritgil.Tray") { WindowStyle = 0, ExtendedWindowStyle = 0x80, Width = 0, Height = 0 });
        window.AddHook(Hook);
        using var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Soritgil;component/soritgil.ico")).Stream;
        icon = new System.Drawing.Icon(resource, 32, 32);
        data = new()
        {
            Size = (uint)Marshal.SizeOf<IconData>(),
            Hwnd = window.Handle,
            Id = 1,
            Flags = 7,
            Message = Callback,
            Icon = icon.Handle,
            Tip = T("App"),
            Info = "",
            Title = "",
            Version = 4
        };
        watch.Tick += (_, _) => Tick();
        if (!Add())
        {
            Dispose(); throw new InvalidOperationException(T("TrayError"));
        }
    }
    internal void UpdateTip()
    {
        if (data.Tip == T("App")) return;
        data.Tip = T("App");
        Shell_NotifyIcon(1, ref data);
    }
    private bool Add()
    {
        if (!Shell_NotifyIcon(0, ref data)) return false;
        if (Shell_NotifyIcon(4, ref data)) return true;
        Shell_NotifyIcon(2, ref data); return false;
    }
    internal bool Bounds(out RectI rect)
    {
        var identifier = new Identifier { Size = (uint)Marshal.SizeOf<Identifier>(), Hwnd = window.Handle, Id = 1 };
        return Shell_NotifyIconGetRect(ref identifier, out rect) == 0 && rect.Right > rect.Left;
    }
    private IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (disposed) return IntPtr.Zero;
        if (msg == taskbarCreated) { StopHover(); Add(); return IntPtr.Zero; }
        if (msg != Callback) return IntPtr.Zero;
        handled = true;
        switch (l.ToInt64() & 0xffff)
        {
            case 0x200: // WM_MOUSEMOVE
            case 0x406: // NIN_POPUPOPEN
                if ((l.ToInt64() & 0xffff) == 0x200) first = Pointer();
                if (!watch.IsEnabled && Environment.TickCount64 >= until)
                {
                    entered = Environment.TickCount64; first = Pointer(); watch.Start();
                }
                break;
            case 0x201: // WM_LBUTTONDOWN (including dragging the icon)
            case 0x204: // WM_RBUTTONDOWN
            case 0x407: // NIN_POPUPCLOSE
                StopHover(); break;
            case 0x400: // NIN_SELECT
            case 0x401: // NIN_KEYSELECT
            case 0x7b:  // WM_CONTEXTMENU
                StopHover(); until = Environment.TickCount64 + 500;
                var pointer = Pointer();
                Post(() => Open?.Invoke(Bounds(out var r) ? new Point((r.Left + r.Right) / 2, r.Top) : pointer));
                break;
        }
        return IntPtr.Zero;
    }
    // Explorer can send another notification while WPF is still creating the
    // hover HWND. Finish that call before closing the card or opening a menu.
    private void Post(Action action)
    {
        window.Dispatcher.BeginInvoke(() =>
        {
            if (!disposed && !window.IsDisposed) action();
        });
    }
    private void Tick()
    {
        if (MouseDown())
        {
            StopHover();
            return;
        }
        Point p = Pointer();
        bool valid = Bounds(out var box);
        if (!watch.IsEnabled) return;
        bool within = valid && p.X >= box.Left - 4 && p.X < box.Right + 4 && p.Y >= box.Top - 4 && p.Y < box.Bottom + 4;
        // Explorer can return the overflow button rectangle for a hidden icon.
        if (!within && (Math.Abs(p.X - first.X) > 9 || Math.Abs(p.Y - first.Y) > 9)) { StopHover(); return; }
        if (!over && Environment.TickCount64 - entered >= 260)
        {
            over = true; ticks = 0;
            Hover?.Invoke(within ? new Point((box.Left + box.Right) / 2, box.Top) : first);
        }
        else if (over && ++ticks % 10 == 0) Refresh?.Invoke();
    }
    private void StopHover()
    {
        watch.Stop();
        if (!over) return;
        over = false;
        Post(() => Leave?.Invoke());
    }
    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        watch.Stop();
        Shell_NotifyIcon(2, ref data);
        if (!window.IsDisposed)
        {
            window.RemoveHook(Hook);
            window.Dispose();
        }
        icon.Dispose();
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(uint op, ref IconData item);
    [DllImport("shell32.dll")] private static extern int Shell_NotifyIconGetRect(ref Identifier item, out RectI box);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string name);
    [StructLayout(LayoutKind.Sequential)]
    private struct Identifier { public uint Size; public IntPtr Hwnd; public uint Id; public Guid Guid; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public uint Size; public IntPtr Hwnd; public uint Id, Flags, Message; public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Title;
        public uint InfoFlags; public Guid Guid; public IntPtr Balloon;
    }
}
