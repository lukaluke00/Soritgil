using System;
using System.IO;
using System.Linq;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void Capture090Tests(string temp)
    {
        Output desk = new("desk", "USB microphone"), chat = new("chat", "USB microphone");
        var live = state with { Inputs = [desk, chat], InputRoute = new(desk.Id, desk.Id, chat.Id) };
        var prefs = p.WithAlias(desk.Id, "USB").WithAlias(chat.Id, "USB");
        var outputs = new AudioProfile("Capture", a, x);
        foreach (var route in new[] { live.InputRoute, new OutputRoute(desk.Id, desk.Id, desk.Id) })
        {
            var dialog = ProfileDialog.FromCurrent(prefs, live with { InputRoute = route });
            try
            {
                dialog.NameInput.Text = outputs.Name;
                var include = dialog.IncludeMicrophones!;
                Check(include is { IsEnabled: true, IsChecked: false } &&
                    AutomationProperties.GetName(include).Contains(Lang.T("CaptureInputs")) &&
                    dialog.Result.Profiles.Single() == outputs, "capture starts with outputs only");
                include.IsChecked = true;
                var both = outputs with { Microphone = desk, CallsMicrophone = live.FindInput(route.Calls) };
                Check(dialog.Accept.IsEnabled && dialog.Result.Profiles.Single() == both &&
                    dialog.LinkMicrophone.IsChecked == false, "capture pins both microphone IDs even when they match");
                var items = dialog.MicrophoneChoice.Items.OfType<ComboBoxItem>().Where(item => item.Tag is string);
                Check(items.Select(item => (string)item.Content).SequenceEqual(
                    live.Inputs.Select(m => $"{prefs.InputName(live, m.Id)}  ·  {m.Name}")) &&
                    prefs.InputName(live, desk.Id) != prefs.InputName(live, chat.Id),
                    "duplicate microphone aliases use the same numbering in the picker and summaries");
                include.IsChecked = false;
                Check(dialog.Result.Profiles.Single() == outputs, "unchecking capture keeps both microphones unchanged");
                dialog.MicrophoneChoice.SelectedValue = chat.Id;
                var manual = dialog.Result.Profiles.Single();
                include.IsChecked = true;
                include.IsChecked = false;
                Check(manual.LinkMicrophone && dialog.Result.Profiles.Single() == manual,
                    "turning capture off restores a previous linked microphone choice");
                include.IsChecked = true;
                dialog.MicrophoneChoice.SelectedValue = chat.Id;
                Check(include.IsChecked == false && dialog.Result.Profiles.Single() == (both with { Microphone = chat }),
                    "editing the captured default keeps its explicit calls input");
            }
            finally { dialog.Close(); }
        }
        foreach (var (unavailable, key) in new[]
        {
            (live with { InputReadFailed = true }, "CaptureInputReadFailed"),
            (live with { InputRoute = live.InputRoute with { Media = chat.Id } }, "CaptureInputSplit"),
            (live with { InputRoute = live.InputRoute with { Calls = null } }, "CaptureInputMissing"),
            (live with { Inputs = [desk, chat with { Id = "other" }] }, "CaptureInputMissing")
        })
        {
            var dialog = ProfileDialog.FromCurrent(prefs, unavailable);
            dialog.NameInput.Text = outputs.Name;
            var include = dialog.IncludeMicrophones!;
            Check(!include.IsEnabled && AutomationProperties.GetHelpText(include) == Lang.T(key) &&
                dialog.Accept.IsEnabled && dialog.Result.Profiles.Single() == outputs,
                "unavailable inputs explain why capture can still save outputs only");
            dialog.Close();
        }
        var inputOnly = live with { Devices = [], Console = null, Media = null, Calls = null };
        var audio = new DuplexAudio(inputOnly);
        var store = new SettingsStore(Path.ChangeExtension(temp, "mic-first.json"));
        var login = new LoginStart(@"C:\Test\Soritgil.exe", @"Software\SoritgilTest-" + Guid.NewGuid().ToString("N"));
        var keyPress = new Shortcut(ModifierKeys.Control | ModifierKeys.Shift | ModifierKeys.Alt, Key.F7);
        var profile = new AudioProfile("Voice", null, null, keyPress, Microphone: chat, LinkMicrophone: true);
        using (var controller = new Controller(audio, store, login))
        {
            controller.Start();
            var main = controller.Main!;
            main.Left = main.Top = -8000;
            Check(!main.Save.IsEnabled && !main.CaptureProfile.IsEnabled && main.AddProfile.IsEnabled,
                "input-only first run allows adding a profile without saving an empty setup");
            WithEditor<ProfileDialog>(main, main.AddProfile, dialog =>
            {
                dialog.NameInput.Text = profile.Name;
                Check(!dialog.Accept.IsEnabled && dialog.IncludeMicrophones == null && !dialog.VolumeChoice.IsEnabled,
                    "an empty microphone-only profile cannot be applied");
                dialog.MicrophoneChoice.SelectedValue = chat.Id;
                dialog.UseShortcut.IsChecked = true;
                dialog.KeyList.Focus();
                Check(dialog.Capture(keyPress) && dialog.Accept.IsEnabled && dialog.Result.Profiles.Single() == profile,
                    "the first microphone-only profile accepts its own shortcut");
                Click(dialog.Accept);
            });
            Check(main.Save.IsEnabled && main.Draft.Bindings().Single().Key == keyPress && store.Load() == null,
                "only the selected profile shortcut is present before first save");
            Click(main.Save);
            Check(controller.Main == null && store.Load()!.Profiles.Single() == profile &&
                audio.InputWrites.Count == 0 && audio.OutputWrites.Count == 0,
                "saving the first microphone profile persists settings without changing any endpoint");
        }
        using var restarted = new Controller(audio, store, login);
        restarted.Start();
        Check(restarted.Main == null, "input-only preferences restart in the tray");
        SendMessage(restarted.HotkeyWindow, 0x312, (IntPtr)501, IntPtr.Zero);
        Check(audio.State.InputRoute == new OutputRoute(chat.Id, chat.Id, chat.Id),
            "the first registered shortcut switches only the chosen microphone after restart");
        restarted.Undo(store.Load()!);
        Check(audio.State.InputRoute == inputOnly.InputRoute && audio.OutputWrites.Count == 0,
            "input-only undo restores the original split microphones without playback writes");
    }
}
