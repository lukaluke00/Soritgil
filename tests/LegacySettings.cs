using System.IO;
using System.Linq;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void LegacySettings(string temp)
    {
        // Keep this fixture independent of the current serializer and model defaults.
        const string original = """
            {
              "Slots": [
                { "Device": { "Id": "usb-b", "Name": "USB Audio" },
                  "Hotkey": { "Mods": "Control, Shift", "Key": "F8" } },
                { "Device": { "Id": "usb-a", "Name": "USB Audio" },
                  "Hotkey": { "Mods": "Alt", "Key": "NumPad3" } }
              ],
              "Common": "Control, Shift",
              "Cycle": { "Mods": "Alt, Shift", "Key": "Space" },
              "LinkCalls": true,
              "Compact": true,
              "Language": "Korean",
              "Aliases": { "usb-a": "Desk", "usb-b": "헤드셋", "unused": "TV" },
              "Mode": "Dark",
              "Accent": "Violet",
              "Notification": "BottomRight"
            }
            """;

        static void Verify(Preferences prefs, Notice notification, string stage)
        {
            var common = ModifierKeys.Control | ModifierKeys.Shift;
            Check(prefs.Common == common && prefs.Cycle == new Shortcut(ModifierKeys.Alt | ModifierKeys.Shift, Key.Space) &&
                prefs.Slots.SequenceEqual([
                    new Slot(new("usb-b", "USB Audio"), new(common, Key.F8)),
                    new Slot(new("usb-a", "USB Audio"), new(ModifierKeys.Alt, Key.NumPad3))
                ]), $"legacy settings {stage} preserves output order and custom shortcuts");
            Check(prefs.Display(prefs.Slots[0].Device) == "헤드셋" && prefs.Display(prefs.Slots[1].Device) == "Desk" &&
                prefs.Display(new("unused", "HDMI")) == "TV", $"legacy settings {stage} keeps aliases by ID including unselected devices");
            Check(prefs.Language == UiLanguage.Korean && prefs.Compact && prefs.LinkCalls &&
                prefs.Mode == UiMode.Dark && prefs.Accent == Tint.Violet && prefs.Notification == notification,
                $"legacy settings {stage} reads language, layout, calls and notifications");
        }

        var path = Path.ChangeExtension(temp, "legacy.json");
        var store = new SettingsStore(path);
        File.WriteAllText(path, original);
        var loaded = store.Load()!;
        Check(loaded.UndoShortcut == null && loaded.Duration == NoticeLength.Normal, "existing settings need no new global shortcut");
        Verify(loaded, Notice.BottomRight, "load");
        store.Save(loaded with { Notification = Notice.Off });
        Check(File.ReadAllText(path + ".bak") == original, "first save backs up the original settings without profiles");
        Verify(store.Load()!, Notice.Off, "reload");
    }
}
