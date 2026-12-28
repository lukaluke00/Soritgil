using System;
using System.Linq;
using System.Windows;
using Soritgil;

internal static partial class Checks
{
    public static void CaptureTests()
    {
        var playback = new Output("capture-speaker", "USB Audio");
        var calls = new Output("capture-calls", "USB Audio");
        var live = new Snapshot([a, calls, playback], playback.Id, playback.Id, calls.Id);
        var sim = new Simulated(state);
        var main = new MainWindow(sim, p, state)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowInTaskbar = false, ShowActivated = false, Left = -9000, Top = -9000
        };
        main.Show();
        try
        {
            // Change both endpoints after opening settings. Neither is in the favorites.
            sim.State = live;
            WithEditor<ProfileDialog>(main, main.CaptureProfile, dialog =>
            {
                Check((string)dialog.PlaybackChoice.SelectedValue == playback.Id &&
                    (string)dialog.CallsChoice.SelectedValue == calls.Id,
                    "capture reads fresh defaults by ID even for same-name outputs outside favorites");
                Check(!dialog.Accept.IsEnabled && dialog.UseShortcut.IsChecked == false,
                    "captured profile still needs a name and has no automatic shortcut");
                dialog.NameInput.Text = "Listen";
                Click(dialog.Accept);
            });
            Check(main.Draft.Profiles.Single() == new AudioProfile("Listen", playback, calls) &&
                p.Profiles.Count == 0 && sim.Calls.Count == 0,
                "capture applies only to the settings draft without switching outputs");

            sim.State = live with { Calls = playback.Id };
            WithEditor<ProfileDialog>(main, main.CaptureProfile, dialog =>
            {
                dialog.NameInput.Text = "Shared";
                Check(dialog.Result.Profiles.Last() == new AudioProfile("Shared", playback, playback),
                    "shared output is captured explicitly instead of keeping future calls unchanged");
                dialog.Close();
            });
            Check(main.Draft.Profiles.Count == 1 && sim.Calls.Count == 0,
                "canceling capture leaves the draft and endpoints unchanged");
        }
        finally { main.Close(); }

        static void Reject(Snapshot input, string reason, string description)
        {
            try { ProfileDialog.FromCurrent(p, input).Close(); }
            catch (InvalidOperationException ex) when (ex.Message == Lang.T(reason))
            {
                Check(true, description);
                return;
            }
            throw new CheckFailure("FAILED: " + description);
        }
        Reject(live with { Calls = null }, "CaptureMissing", "capture rejects a missing communications default");
        Reject(live with { Devices = [a, playback] }, "CaptureMissing", "capture rejects disconnected calls");
        Reject(live with { Devices = [a, calls] }, "CaptureMissing", "capture rejects disconnected playback");
        Reject(live with { Media = null }, "CaptureMissing", "capture rejects a missing media default");
        Reject(live with { Media = a.Id }, "CaptureSplit", "capture rejects split playback roles");
    }
}
