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
        string suffix = args.Contains("--package-check") ? ".PackageCheck" : "";
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Soritgil.Show.8a53ef3d" + suffix);
        using var instance = new Mutex(true, @"Local\Soritgil.Instance.8a53ef3d" + suffix, out var first);
        if (!first) { if (!args.Contains("--startup")) show.Set(); return; }
        try
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Theme.Init();
            using var controller = PackageCheck.Open(args) ?? new Controller(new WindowsAudio(), new SettingsStore(SettingsStore.DefaultFile),
                LoginStart.ForCurrentUser(), new WindowsEndpointVolume());
            var handle = ThreadPool.RegisterWaitForSingleObject(show, (_, _) => app.Dispatcher.InvokeAsync(controller.Settings), null, -1, false);
            try
            {
                app.Startup += (_, _) => controller.Start();
                app.Run();
            }
            finally { handle.Unregister(null); }
        }
        catch (Exception ex)
        {
            if (suffix.Length != 0) Environment.ExitCode = 1;
            else MessageBox.Show(ex.Message, T("App"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

internal sealed class Controller : IDisposable
{
    private readonly IAudio audio;
    private readonly SettingsStore store;
    private readonly LoginStart login;
    private readonly Hotkeys keys = new();
    private readonly TrayIcon tray = new();
    private readonly RouteHistory history;
    private readonly ProfileCycle cycle = new();
    private Preferences? saved;
    private SettingsInspection? recovery;
    private string? lastRouteError;
    internal MainWindow? Main { get; private set; }
    internal Flyout? Menu, Hover, Toast;
    internal TrayIcon Tray => tray;
    internal IntPtr HotkeyWindow => keys.Handle;
    private bool closing;
    private Preferences Active => saved ?? new Preferences();
    internal Controller(IAudio audio, SettingsStore store, LoginStart login, IEndpointVolume? volume = null)
    {
        history = new RouteHistory(volume);
        this.audio = audio; this.store = store; this.login = login;
        keys.Intercept = key =>
        {
            if (Main?.Editing is { } editor) { editor.Capture(key); return true; }
            Main?.OwnedWindows.OfType<ProfileDialog>().FirstOrDefault()?.Capture(key);
            return Main?.InDialog == true;
        };
        keys.Triggered += target =>
        {
            if (target.Undo) Undo(Active);
            else if (target.CycleProfiles) CycleProfile(Active);
            else if (target.Profile is { } profile) ApplyProfile(profile, Active);
            else Switch(target.DeviceId, Active);
        };
        tray.Open += point =>
        {
            if (closing || Main?.InDialog == true) return;
            if (recovery != null) { Settings(); return; }
            // The draft is available only through the tray preview in settings.
            ShowMenu(point, Active, Read());
        };
        tray.Hover += point => ShowHover(point, fromTray: true);
        tray.Leave += HideHover;
        tray.Refresh += () => { if (Hover != null) RefreshHover(Read()); };
        SystemEvents.UserPreferenceChanged += SystemChanged;
    }
    private Snapshot Read()
    {
        try
        {
            var result = audio.Read();
            history.Observe(result);
            return result;
        }
        catch { return Snapshot.Empty; }
    }
    internal void Start()
    {
        var inspected = store.Inspect();
        saved = inspected.Current;
        recovery = inspected.Status is SettingsStatus.Damaged or SettingsStatus.Unavailable ? inspected : null;
        Translate(Active.Language);
        tray.UpdateTip();
        Theme.Apply(Active);
        if (saved != null) keys.RegisterAvailable(saved);
        if (saved == null || keys.Unavailable.Count != 0) Settings();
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
        var initial = saved ?? Preferences.Suggest(state);
        if (recovery?.Backup is { } backup) initial = initial with { Language = backup.Language };
        var main = new MainWindow(audio, initial, state, saved == null, loginState, history, cycle);
        Main = main;
        if (recovery != null)
        {
            main.OfferRecovery(recovery, () => recovery = null, () =>
            {
                Main = null;
                main.Close();
                Start();
            });
        }
        if (saved != null && keys.Unavailable.Count != 0)
            main.ShowUnavailable(keys.Unavailable, () => keys.RegisterAvailable(saved));
        main.OnDisableLoginOnly = () => loginState = login.DisableCurrent(loginState);
        main.OnSwitch = Switch;
        main.OnProfile = ApplyProfile;
        main.OnCycleProfile = p => CycleProfile(p, main.NextProfile);
        main.OnUndo = Undo;
        main.OnSave = p =>
        {
            if (recovery != null) throw new InvalidOperationException(T("LoadFailed"));
            keys.Install(p, () => login.Save(loginState, main.Login.IsChecked == true, () =>
            {
                try { store.Save(p); }
                catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
                {
                    throw new InvalidOperationException(T("SaveFailed"), ex);
                }
            }));
            if (saved?.Language != p.Language) lastRouteError = null;
            HideHover();
            saved = p;
            main.Close();
            Alert(p, () => Flyout.Alert(T("Saved"), "\uE73E"), 1600);
        };
        main.OnPreview = (p, s) => Alert(p, () => Flyout.RouteAlert(p, s, T("PreviewAlert"), s.Inputs.Length != 0));
        main.OnTray = (p, s) => ShowMenu(Cursor.Position, p, s, draft: true);
        main.Closed += (_, _) =>
        {
            if (Main != main) return;
            Main = null;
            if (closing) return;
            if (saved == null) { Exit(); return; }
            Translate(saved.Language);
            tray.UpdateTip();
            Theme.Apply(saved);
        };
        main.Show(); main.Activate();
    }
    private void Alert(Preferences p, Func<Flyout> create, int? duration = null)
    {
        Toast?.Close();
        if (p.Notification == Notice.Off) return;
        var toast = create();
        Toast = toast; toast.Closed += (_, _) => { if (Toast == toast) Toast = null; };
        toast.Place(Cursor.Position, p.Notification, duration ?? p.NotificationMs);
    }
    internal void Switch(string? id, Preferences p) => Route(p, null, before =>
    {
        string target = id ?? p.Next(before) ?? throw new InvalidOperationException(T("NoOther"));
        var after = Switcher.Change(audio, before, target, p.LinkCalls);
        history.Record(before, after);
        cycle.Reset();
        return after;
    });
    internal void ApplyProfile(AudioProfile profile, Preferences p) =>
        Route(p, null, select: _ => profile);
    internal void CycleProfile(Preferences p, ProfilePreview? expected = null) =>
        Route(p, null, select: before =>
        {
            var choice = cycle.Preview(p, before, history.MatchingLevel(p, before));
            // A tray menu may have been open when a microphone was unplugged.
            if (expected != null && expected != choice) throw new InvalidOperationException(T("NextChanged"));
            return choice.Target ?? throw new InvalidOperationException(choice.Detail);
        });
    internal void Undo(Preferences p) => Undo(p, null);
    private void Undo(Preferences p, long? revision) => Route(p,
        T(history.VolumeOnly ? "VolumeRestored" : history.HasInputs ? "AudioRestored" : "Restored"),
        undoRevision: revision);

    private void Route(Preferences p, string? title, Func<Snapshot, Snapshot>? change = null,
        Func<Snapshot, AudioProfile>? select = null, long? undoRevision = null)
    {
        // A hotkey can execute while the tray is still displaying an older action.
        Menu?.Close();
        Snapshot after;
        bool undo = change == null && select == null;
        bool inputs = undo && history.HasInputs;
        try
        {
            if (undo) { after = history.Undo(audio, undoRevision); cycle.Reset(); }
            else
            {
                Snapshot before;
                try { before = audio.Read(); }
                catch (Exception ex) { throw new InvalidOperationException(T("RefreshError"), ex); }
                history.Observe(before);
                if (select != null)
                {
                    var profile = select(before);
                    after = history.ApplyProfile(audio, before, profile);
                    cycle.Applied(profile);
                    title = profile.Name;
                    inputs = profile.UsesInputs;
                }
                else after = change!(before);
            }
        }
        catch (Exception ex)
        {
            var error = ex is InvalidOperationException ? ex.Message : T("WindowsSwitchFailed");
            lastRouteError = error;
            var actual = Read();
            if (actual != Snapshot.Empty)
            {
                Main?.UpdateState(actual);
                RefreshHover(actual);
            }
            Main?.Inform(error, true);
            Alert(p, () => Flyout.Alert(error, "\uE7BA", true), Math.Max(3500, p.NotificationMs));
            return;
        }
        lastRouteError = null;
        if (undo && history.KeptManualLevel) title += " · " + T("VolumeRetained");
        if (title != null && history.AppliedLevel is { } level)
            title += " · " + T(level.Muted ? "MutedPercent" : "SetPercent", VolumeChange.Percent(level.Scalar));
        Main?.UpdateState(after);
        var name = after.Find(after.Console) is { } current ? p.Display(current) : T("None");
        Main?.Inform((title ?? T("Current")) + (after.Console == null ? "" : " · " + name) +
            (inputs ? " · " + p.InputName(after, after.InputRoute.Console) : ""));
        RefreshHover(after);
        Alert(p, () => Flyout.RouteAlert(p, after, title, inputs));
    }
    private ProfilePreview NextProfile(Snapshot state) => cycle.Preview(Active, state, history.MatchingLevel(Active, state));
    private void RefreshHover(Snapshot state) =>
        Hover?.SetHover(Active, state, lastRouteError, keys.Unavailable, NextProfile(state));
    private void HideHover()
    {
        var hover = Hover;
        Hover = null;
        hover?.Close();
    }
    internal void ShowHover(Point anchor, bool fromTray = false)
    {
        if (closing || Menu != null || Hover != null || recovery != null) return;
        var current = Read();
        var next = NextProfile(current);
        // A nested dispatcher during either audio read can already have processed Leave.
        if (closing || Menu != null || Hover != null || fromTray && !tray.Hovering) return;
        var hover = Flyout.Hover(Active, current, lastRouteError, keys.Unavailable, next);
        Hover = hover;
        hover.Closed += (_, _) => { if (Hover == hover) Hover = null; };
        hover.Place(anchor);
    }
    internal void ShowMenu(Point anchor, Preferences p, Snapshot state, bool draft = false)
    {
        HideHover();
        if (Menu != null) { Menu.Close(); return; }
        var level = history.MatchingLevel(p, state);
        var next = cycle.Preview(p, state, level);
        var reason = ReferenceEquals(state, Snapshot.Empty) ? T("RefreshError") : history.UnavailableReason(state);
        var revision = history.Revision;
        var menu = Flyout.Menu(p, state, id => Switch(id, p), Settings, Exit, profile => ApplyProfile(profile, p),
            () => Undo(p, revision), reason, reason == null ? history.Preview(p, state) : null, history.VolumeOnly,
            level, draft, keys.Unavailable, () => CycleProfile(p, next), history.UndoLabel, next);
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
