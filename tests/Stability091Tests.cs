using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    private sealed class IntermittentLevels(FakeLevels levels) : IEndpointVolume
    {
        internal bool FailNext;
        public EndpointLevel ReadLevel(string id)
        {
            if (!FailNext) return levels.ReadLevel(id);
            FailNext = false;
            throw new IOException();
        }
        public void SetLevel(string id, float scalar) => levels.SetLevel(id, scalar);
    }

    public static void Stability091Tests(string temp)
    {
        var cycleKey = new Shortcut(p.Common | ModifierKeys.Shift, Key.F8);
        var direct = cycleKey with { Key = Key.F7 };
        var loud = new AudioProfile("Loud", a, x, null, VolumeMode.Set, 90);
        var medium = loud with { Name = "Medium", VolumePercent = 30 };
        var quiet = loud with { Name = "Quiet", VolumePercent = 15, Hotkey = direct };
        var prefs = p with { Language = UiLanguage.English, Profiles = [loud, medium, quiet],
            ProfileCycleShortcut = cycleKey, Notification = Notice.Off };
        var cycle = new ProfileCycle();
        var unknown = cycle.Preview(prefs, state, null);
        Check(unknown.Target == null && unknown.Detail == Lang.T("VolumeReadFailed") &&
            cycle.Next(prefs, state, null) == null, "unknown volume blocks ambiguous cycling");
        Check(cycle.Preview(prefs, state with { Console = b.Id, Media = b.Id }, null).Target == loud,
            "no volume read is required to cycle from an unrelated output");

        var sim = new Simulated(state);
        var levels = new FakeLevels(.30f);
        var intermittent = new IntermittentLevels(levels);
        var store = new SettingsStore(Path.ChangeExtension(temp, "stability.json"));
        store.Save(prefs);
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        using var controller = new Controller(sim, store, login, intermittent);
        controller.Start();
        var shortcuts = prefs.Bindings().Keys.ToArray();
        void Trigger(Shortcut key) => SendMessage(controller.HotkeyWindow, 0x312,
            (IntPtr)(501 + Array.IndexOf(shortcuts, key)), IntPtr.Zero);
        intermittent.FailNext = true;
        Trigger(cycleKey);
        Check(!intermittent.FailNext && levels.Writes.Count == 0 && sim.Calls.Count == 0,
            "one transient read failure never falls back to the loudest first profile");
        Trigger(cycleKey);
        Check(levels.Writes.Count == 1 && levels.Current.Scalar == .15f,
            "retry after a read failure advances from the matching volume");
        controller.Undo(prefs);
        Check(levels.Current.Scalar == .30f, "undo restores the original medium volume");

        controller.ApplyProfile(loud, prefs);
        Button OpenUndo()
        {
            controller.ShowMenu(new System.Drawing.Point(300, 360), prefs, sim.State);
            return controller.Menu!.Body.Children.OfType<Button>()
                .Single(b => AutomationProperties.GetName(b) == Lang.T("UndoVolume"));
        }
        var stale = OpenUndo();
        Check(AutomationProperties.GetHelpText(stale).Contains("30%"), "tray previews the first undo entry");
        Trigger(direct);
        Check(controller.Menu == null && levels.Current.Scalar == .15f, "a profile hotkey dismisses the old menu");
        // A delayed click on the old button must not apply the new entry.
        int count = levels.Writes.Count;
        stale.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(levels.Writes.Count == count && levels.Current.Scalar == .15f,
            "queued undo cannot restore a different level than its preview");
        var fresh = OpenUndo();
        Check(AutomationProperties.GetHelpText(fresh).Contains("90%"), "stale undo leaves the new entry available");
        Click(fresh);
        Check(levels.Current.Scalar == .9f, "explicitly confirmed fresh undo works");
    }
}
