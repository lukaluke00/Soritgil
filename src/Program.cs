using System.Threading;
using Microsoft.Win32;
using Point = System.Drawing.Point;
using Cursor = System.Windows.Forms.Cursor;

namespace Soritgil;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Soritgil.Show.8a53ef3d");
        using var instance = new Mutex(true, @"Local\Soritgil.Instance.8a53ef3d", out var first);
        if (!first) { if (!args.Contains("--startup")) show.Set(); return; }
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Theme.Init();
            using var controller = new Controller(new WindowsAudio(), new SettingsStore(SettingsStore.DefaultFile), LoginStart.ForCurrentUser());
            var handle = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.Dispatcher.InvokeAsync(controller.Settings), null, -1, false);
            try
            {
                app.Startup += (_, _) => controller.Start();
                app.Run();
            }
            finally { handle.Unregister(null); }
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, T("App"), MessageBoxButton.OK, MessageBoxImage.Error); }
    }
}

internal sealed class Controller : IDisposable
{
    private readonly IAudio audio;
    private readonly SettingsStore store;
    private readonly LoginStart login;
    private readonly Hotkeys keys = new();
    private readonly TrayIcon tray = new();
    private Preferences? saved;
    internal MainWindow? Main { get; private set; }
    internal Flyout? Menu, Hover, Toast;
    internal TrayIcon Tray => tray;
    internal IntPtr HotkeyWindow => keys.Handle;
    private bool closing;
    private Preferences Active => saved ?? Main?.Draft ?? new Preferences();
    internal Controller(IAudio audio, SettingsStore store, LoginStart login)
    {
        this.audio = audio; this.store = store; this.login = login;
        keys.Intercept = key =>
        {
            if (Main?.Editing is { } editor) { editor.Capture(key); return true; }
            Main?.OwnedWindows.OfType<ProfileDialog>().FirstOrDefault()?.Capture(key);
            return Main?.InDialog == true;
        };
        keys.Triggered += target =>
        {
            if (target.Profile is { } profile) ApplyProfile(profile, Active);
            else Switch(target.DeviceId, Active);
        };
        tray.Open += point =>
        {
            if (Main?.InDialog == true) return;
            // The settings window has its own tray preview. Only saved profiles go live.
            ShowMenu(point, saved ?? Active with { Profiles = [] }, Read());
        };
        tray.Hover += ShowHover;
        tray.Leave += HideHover;
        tray.Refresh += () => Hover?.SetHover(Active, Read());
        SystemEvents.UserPreferenceChanged += SystemChanged;
    }
    private Snapshot Read()
    {
        try { return audio.Read(); }
        catch { return Snapshot.Empty; }
    }
    internal void Start()
    {
        string? error = null;
        try { saved = store.Load(); }
        catch { error = T("LoadFailed"); }
        Translate(Active.Language);
        tray.UpdateTip();
        Theme.Apply(Active);
        if (saved != null)
        {
            try { keys.Install(saved); }
            catch (Exception ex) { error = ex.Message; }
        }
        if (saved == null || error != null) { Settings(); if (error != null) Main?.Inform(error, true); }
    }
    private void SystemChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        Application.Current?.Dispatcher.InvokeAsync(() => { if (!closing) Theme.Apply(Main?.Draft ?? Active); });
    }
    internal void Settings()
    {
        if (closing) return;
        HideHover();
        if (Main != null)
        {
            if (Main.WindowState == WindowState.Minimized) Main.WindowState = WindowState.Normal;
            if (Main.InDialog) Main.OwnedWindows[0].Activate(); else Main.Activate();
            return;
        }
        var state = Read();
        var loginState = login.Read();
        var main = new MainWindow(audio, saved ?? Preferences.Suggest(state), state, saved == null, loginState);
        Main = main;
        main.OnSwitch = Switch;
        main.OnProfile = ApplyProfile;
        main.OnSave = p =>
        {
            keys.Install(p, () => login.Save(loginState, main.Login.IsChecked == true, () =>
            {
                try { store.Save(p); }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    throw new InvalidOperationException(T("SaveFailed"), ex);
                }
            }));
            saved = p;
            main.Close();
            Alert(T("Saved"), "\uE73E", p, false, 1600);
        };
        main.OnPreview = (p, s) =>
        {
            var current = s.Find(s.Console);
            Alert(current == null ? T("PreviewAlert") : p.Display(current), current == null ? "\uE767" : Theme.Glyph(current), p, false, 1500);
        };
        main.OnTray = (p, s) => ShowMenu(Cursor.Position, p, s);
        main.Closed += (_, _) =>
        {
            Main = null;
            if (closing) return;
            if (saved == null) { Exit(); return; }
            Translate(saved.Language);
            tray.UpdateTip();
            Theme.Apply(saved);
        };
        main.Show(); main.Activate();
    }
    private void Alert(string text, string icon, Preferences p, bool error = false, int duration = 1100)
    {
        Toast?.Close();
        if (p.Notification == Notice.Off) return;
        var toast = Flyout.Alert(text, icon, error);
        Toast = toast; toast.Closed += (_, _) => { if (Toast == toast) Toast = null; };
        toast.Place(Cursor.Position, p.Notification, duration);
    }
    internal void Switch(string? id, Preferences p) => Route(id, null, p);
    internal void ApplyProfile(AudioProfile profile, Preferences p) => Route(profile.Playback.Id, profile, p);
    private void Route(string? id, AudioProfile? profile, Preferences p)
    {
        try
        {
            var before = audio.Read();
            id ??= p.Next(before);
            if (id == null) throw new InvalidOperationException(T("NoOther"));
            var after = profile == null ? Switcher.Change(audio, before, id, p.LinkCalls) :
                Switcher.ApplyProfile(audio, before, profile);
            var current = after.Find(id) ?? throw new InvalidOperationException(T("Disconnected"));
            string message = profile == null ? p.Display(current) : profile.Name + " · " + p.Display(current);
            Main?.UpdateState(after); Main?.Inform(T("Current") + " · " + message);
            Hover?.SetHover(Active, after);
            Alert(message, Theme.Glyph(current), p);
        }
        catch (Exception ex)
        {
            Main?.Inform(ex.Message, true);
            Alert(ex.Message, "\uE7BA", p, true, 2300);
        }
    }
    private void HideHover() { Hover?.Close(); Hover = null; }
    internal void ShowHover(Point anchor)
    {
        if (closing || Menu != null || Hover != null) return;
        Hover = Flyout.Hover(Active, Read()); Hover.Place(anchor);
    }
    internal void ShowMenu(Point anchor, Preferences p, Snapshot state)
    {
        HideHover();
        if (Menu != null) { Menu.Close(); return; }
        var menu = Flyout.Menu(p, state, id => Switch(id, p), Settings, Exit, profile => ApplyProfile(profile, p));
        Menu = menu; menu.Closed += (_, _) => Menu = null; menu.Place(anchor);
    }
    private void Exit()
    {
        closing = true;
        Application.Current.Shutdown();
    }
    public void Dispose()
    {
        closing = true;
        SystemEvents.UserPreferenceChanged -= SystemChanged;
        keys.Dispose(); tray.Dispose();
        foreach (var w in new Window?[] { Hover, Toast, Menu, Main }) if (w?.IsVisible == true) w.Close();
    }
}
