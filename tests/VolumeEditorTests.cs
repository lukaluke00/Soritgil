using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Soritgil;

internal static partial class Checks
{
    public static void VolumeEditorTests()
    {
        var night = new AudioProfile("Night", a, x, null, VolumeMode.Limit, 37);
        var prefs = p.WithProfile(-1, night);
        var twin = new Output("speaker-twin", a.Name);
        var sim = new Simulated(state with { Devices = [a, b, c, x, twin] });
        var main = new MainWindow(sim, prefs, sim.State)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, ShowInTaskbar = false,
            ShowActivated = false, Left = -9000, Top = -9000
        };
        main.Show();
        try
        {
            WithEditor<ProfileDialog>(main, main.AddProfile, dialog =>
            {
                dialog.NameInput.Text = "New";
                Check(dialog.Result.Profiles.Last() is { VolumeMode: VolumeMode.Keep, VolumePercent: null }
                    && !dialog.VolumeSlider.IsVisible, "new profiles leave volume unchanged");
                dialog.Close();
            });
            WithEditor<ProfileDialog>(main, main.CaptureProfile, dialog =>
            {
                dialog.NameInput.Text = "Captured";
                Check(dialog.Result.Profiles.Last().VolumeMode == VolumeMode.Keep && !dialog.VolumeSlider.IsVisible,
                    "capturing outputs does not opt into volume changes");
                dialog.Close();
            });

            Button EditNight() => main.ProfileList.Children.OfType<DockPanel>()
                .SelectMany(row => row.Children.OfType<Button>()).Single(b => Equals(b.Content, Lang.T("Edit")));
            WithEditor<ProfileDialog>(main, EditNight(), dialog =>
            {
                Check(dialog.Result.Profiles.Single() == night && dialog.VolumeSlider.IsVisible &&
                    dialog.VolumeChoice.SelectedIndex == (int)VolumeMode.Limit && dialog.VolumeSlider.Value == 37,
                    "editing restores the exact saved volume mode and percentage");
                Check(AutomationProperties.GetName(dialog.VolumeSlider) == Lang.T("VolumePercentLabel") &&
                    AutomationProperties.GetName(dialog.VolumeChoice) == Lang.T("VolumeModeLabel") &&
                    dialog.VolumeSlider.SmallChange == 1, "volume controls have localized names and one-percent keyboard steps");
                dialog.CallsChoice.SelectedValue = c.Id;
                Check(dialog.Result.Profiles.Single() == (night with { Calls = c }), "changing calls preserves playback volume");
                dialog.VolumeChoice.SelectedIndex = (int)VolumeMode.Set;
                dialog.VolumeSlider.Value = 100;
                Check(dialog.Accept.IsEnabled && dialog.Result.Profiles.Single() is { VolumeMode: VolumeMode.Set, VolumePercent: 100 },
                    "the editor can explicitly choose the top of the volume range");
                dialog.PlaybackChoice.SelectedValue = twin.Id;
                Check(dialog.Result.Profiles.Single() is { VolumeMode: VolumeMode.Keep, VolumePercent: null } &&
                    !dialog.VolumeSlider.IsVisible && dialog.VolumeSlider.Value != 100,
                    "a different playback ID clears volume even for identical device names");
                dialog.Close();
            });
            Check(main.Draft.Profiles.Single() == night, "canceling volume edits does not alter the draft");
            WithEditor<ProfileDialog>(main, EditNight(), dialog =>
            {
                dialog.VolumeChoice.SelectedIndex = (int)VolumeMode.Keep;
                Check(dialog.Result.Profiles.Single().VolumePercent == null, "keep mode clears the stored percentage");
                dialog.VolumeChoice.SelectedIndex = (int)VolumeMode.Set;
                dialog.VolumeSlider.Value = 0;
                Click(dialog.Accept);
            });
            Check(main.Draft.Profiles.Single() is { VolumeMode: VolumeMode.Set, VolumePercent: 0 } &&
                prefs.Profiles.Single() == night && sim.Calls.Count == 0,
                "zero volume is explicit and applying edits changes only the draft");
        }
        finally { main.Close(); }
    }
}
