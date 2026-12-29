using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Soritgil;

internal static partial class Checks
{
    public static void ProfileEditor080Tests()
    {
        var desk = new Output("desk", "USB microphone");
        var twin = new Output("twin", desk.Name);
        var headset = new Output("headset", "Microphone (Test Headset - Chat)");
        var live = state with { Inputs = [desk, twin, headset], InputRoute = new(desk.Id, desk.Id, headset.Id) };
        var dialog = new ProfileDialog(p, live, -1)
        {
            WindowStartupLocation = WindowStartupLocation.Manual, Left = -9000, Top = -9000,
            MaxHeight = 460, ShowActivated = false
        };
        dialog.Show();
        try
        {
            dialog.UpdateLayout();
            var scroll = ((DockPanel)dialog.Content).Children.OfType<ScrollViewer>().Single();
            Check(scroll.ScrollableHeight > 0 && dialog.Accept.IsVisible, "short profile windows scroll above fixed actions");
            dialog.NameInput.Text = "Studio";
            Check(dialog.Result.Profiles.Single() == new AudioProfile("Studio", a, null) &&
                dialog.UseGameChat is { IsVisible: true } && dialog.LinkMicrophone.IsChecked == false,
                "new profile offers Game and Chat without choosing them or either microphone");
            Check(dialog.MicrophoneChoice.Items.OfType<ComboBoxItem>().Select(item => item.Tag).OfType<string>()
                    .SequenceEqual(new[] { desk.Id, twin.Id, headset.Id }) &&
                dialog.PlaybackChoice.Items.OfType<ComboBoxItem>().All(item => !Equals(item.Tag, headset.Id)),
                "input and output pickers list separate endpoint IDs");
            dialog.VolumeChoice.SelectedIndex = (int)VolumeMode.Set;
            dialog.PlaybackChoice.SelectedIndex = 0;
            Check(!dialog.Accept.IsEnabled && !dialog.VolumeChoice.IsEnabled &&
                dialog.VolumeChoice.SelectedIndex == (int)VolumeMode.Keep && !dialog.VolumeSlider.IsVisible,
                "keeping playback clears volume and keeping every role disables Apply");
            dialog.MicrophoneChoice.SelectedValue = desk.Id;
            Check(dialog.Accept.IsEnabled && !dialog.CallsMicrophoneChoice.IsVisible &&
                dialog.Result.Profiles.Single() == new AudioProfile("Studio", null, null, Microphone: desk, LinkMicrophone: true),
                "choosing a microphone initially links communications input without changing playback");
            dialog.MicrophoneChoice.SelectedIndex = 0;
            Check(dialog.LinkMicrophone.IsChecked == false && !dialog.Accept.IsEnabled,
                "clearing the microphone also clears the suggested link");
            dialog.MicrophoneChoice.SelectedValue = desk.Id;
            dialog.LinkMicrophone.IsChecked = false;
            dialog.CallsMicrophoneChoice.SelectedValue = headset.Id;
            dialog.MicrophoneChoice.SelectedValue = twin.Id;
            var separate = new AudioProfile("Studio", null, null, Microphone: twin, CallsMicrophone: headset);
            Check(dialog.Result.Profiles.Single() == separate, "changing the microphone preserves a separate calls input");
            Click(dialog.UseGameChat!);
            Check(dialog.Result.Profiles.Single() == (separate with { Playback = b, Calls = c }) &&
                !dialog.UseGameChat!.IsVisible && dialog.VolumeChoice.IsEnabled && p.Profiles.Count == 0,
                "accepting Game and Chat changes only the draft outputs and preserves both inputs");
            dialog.LinkMicrophone.IsChecked = true;
            dialog.CallsChoice.SelectedIndex = 1;
            Check(dialog.Result.Profiles.Single() == new AudioProfile("Studio", b, null,
                Microphone: twin, LinkMicrophone: true, LinkPlayback: true),
                "linking each communications role clears its explicit destination");
            dialog.LinkMicrophone.IsChecked = false;
            Check(dialog.Result.Profiles.Single().CallsMicrophone == headset,
                "clearing the link restores the previous explicit choice in this edit");
        }
        finally { dialog.Close(); }

        var captured = ProfileDialog.FromCurrent(p, live);
        captured.NameInput.Text = "Capture";
        Check(captured.Result.Profiles.Single() == new AudioProfile("Capture", a, x),
            "capturing current outputs never opts into microphone changes");
        captured.Close();

        var callsOnly = new AudioProfile("Calls", null, null, CallsMicrophone: desk);
        var prefs = p.WithProfile(-1, callsOnly);
        var edit = new ProfileDialog(prefs, live with { Inputs = [twin, headset] }, 0);
        Check(edit.Result.Profiles.Single() == callsOnly && edit.PlaybackChoice.SelectedIndex == 0 &&
            ((string)((ComboBoxItem)edit.CallsMicrophoneChoice.SelectedItem).Content).Contains(Lang.T("Offline")),
            "a disconnected calls input remains selected even with a same-name replacement");
        edit.MicrophoneChoice.SelectedValue = twin.Id;
        Check(edit.Result.Profiles.Single() == (callsOnly with { Microphone = twin }),
            "selecting a microphone in an existing profile preserves the saved calls input");
        edit.Close();

        var interrupted = new ProfileDialog(prefs, live with { Inputs = [], InputReadFailed = true }, 0);
        Check(interrupted.Result.Profiles.Single() == callsOnly && interrupted.Accept.IsEnabled,
            "a failed input read retains saved selections for editing");
        interrupted.Close();

        var links = new AudioProfile("Linked", null, null, LinkPlayback: true, LinkMicrophone: true);
        var linked = new ProfileDialog(p.WithProfile(-1, links), live, 0);
        Check(linked.Result.Profiles.Single() == links && linked.Accept.IsEnabled &&
            linked.LinkMicrophone.IsChecked == true && linked.CallsChoice.SelectedIndex == 1 &&
            AutomationProperties.GetName(linked.MicrophoneChoice) == Lang.T("Microphone") &&
            AutomationProperties.GetName(linked.CallsMicrophoneChoice) == Lang.T("CallsMicrophone"),
            "editing links to current defaults restores both choices and accessible input labels");
        linked.Close();

        var game = new Output("g", "헤드폰(무선 헤드셋 - Game)");
        var chat = new Output("c2", "헤드셋 이어폰(무선 헤드셋 - Chat)");
        Check(GameChatSuggestion.Find([chat, game]) == new GameChatSuggestion(game, chat, "무선 헤드셋"),
            "Game and Chat can use different Windows endpoint prefixes");
        Check(GameChatSuggestion.Find([b, chat]) == null && GameChatSuggestion.Find([b, c, game, chat]) == null &&
            GameChatSuggestion.Find([b, c, b with { Id = "other" }]) == null &&
            GameChatSuggestion.Find([b, c, c with { Id = "other" }]) == null &&
            GameChatSuggestion.Find([b, c, x with { Id = b.Id }]) == null &&
            GameChatSuggestion.Find([b with { Name = b.Name + " (USB A)" }, c with { Name = c.Name + " (USB B)" }]) == null &&
            GameChatSuggestion.Find([b, c with { Id = b.Id }]) == null,
            "mismatched, ambiguous or same-ID devices never produce a Game and Chat suggestion");
    }
}
