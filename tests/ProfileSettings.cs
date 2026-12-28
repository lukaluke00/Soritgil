using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void ProfileSettings(string temp)
    {
        static void Reject<T>(Action action, string description) where T : Exception
        {
            try { action(); }
            catch (T) { Check(true, description); return; }
            throw new CheckFailure("Missing error: " + description);
        }

        var desk = new Output("usb-desk", "USB Audio");
        var chat = new Output("usb-chat", "USB Audio");
        var initial = new Preferences().WithDevices([desk]);
        Check(initial.Profiles.Count == 0 && initial.Bindings().Count == 2, "profiles and profile shortcuts default to empty");
        var key = new Shortcut(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.F7);
        var game = new AudioProfile("Game", desk, chat, key);
        var music = new AudioProfile("음악", chat, null);
        var added = initial.WithProfile(-1, game with { Name = "  Game  " }).WithProfile(-1, music);
        Check(initial.Profiles.Count == 0 && added.Profiles.SequenceEqual([game, music]), "add trims the name and preserves the original settings");
        var edited = added.WithProfile(0, game with { Name = "  Play  ", Calls = null });
        var removed = edited.WithoutProfile(0);
        Check(added.Profiles[0] == game && edited.Profiles[0] == (game with { Name = "Play", Calls = null }) &&
            removed.Profiles.SequenceEqual([music]) && !removed.Bindings().ContainsKey(key), "edit and remove only change the new draft");

        void Invalid(AudioProfile profile, string reason) =>
            Reject<InvalidDataException>(() => added.WithProfile(1, profile).Bindings(), reason);
        Invalid(music with { Name = " gAmE " }, "case-insensitive duplicate profile name after trimming");
        Invalid(music with { Name = " " }, "blank profile name");
        Invalid(music with { Name = "A\nB" }, "multiline profile name");
        Invalid(music with { Name = new string('가', Output.AliasLimit + 1) }, "overlong profile name");
        Invalid(music with { Playback = chat with { Id = " " } }, "missing playback endpoint ID");
        Invalid(music with { Calls = desk with { Name = "" } }, "missing communications endpoint name");
        Invalid(music with { Hotkey = initial.Slots[0].Hotkey }, "profile shortcut conflicts with device");
        Invalid(music with { Hotkey = initial.Cycle }, "profile shortcut conflicts with cycle");
        Invalid(music with { Hotkey = key }, "two profiles cannot share a shortcut");
        Invalid(music with { Hotkey = key with { Mods = ModifierKeys.None } }, "profile shortcut requires a modifier");
        Invalid(music with { Hotkey = key with { Key = Key.F12 } }, "profile shortcut rejects reserved F12");

        var change = new Shortcut(ModifierKeys.Control | ModifierKeys.Shift, Key.D0);
        var changed = added.ChangeShortcut(-2, change);
        Check(changed.Cycle == change && changed.Slots[0].Hotkey.Mods == change.Mods && changed.Bindings()[key].Profile == game,
            "common modifier changes preserve independent profile shortcuts");
        var reserved = added.WithProfile(0, game with { Hotkey = change with { Key = Key.D1 } });
        Reject<InvalidDataException>(() => reserved.ChangeShortcut(-2, change).Bindings(), "common modifier change cannot collide with a profile");
        var numbered = added.WithProfile(0, game with { Hotkey = new Shortcut(initial.Common, Key.D2) });
        Check(numbered.WithDevices([desk, chat]).Slots[1].Hotkey.Key == Key.D3, "new device skips the number assigned to a profile");

        var path = Path.ChangeExtension(temp, "profiles.json");
        var store = new SettingsStore(path);
        store.Save(added.WithAlias(chat.Id, "Voice"));
        var loaded = store.Load()!;
        Check(loaded.Profiles.SequenceEqual([game, music]) && loaded.Slots.SequenceEqual(initial.Slots) &&
            loaded.Display(chat) == "Voice" && loaded.Bindings().Count == 3, "profiles round-trip with optional targets, shortcuts and non-favorite devices");
        var saved = File.ReadAllText(path);
        Reject<InvalidDataException>(() => store.Save(added.ChangeShortcut(-1, key)), "saving conflicting cycle shortcut fails");
        Check(File.ReadAllText(path) == saved, "invalid shortcut edit preserves the profile file");
        var json = JsonNode.Parse(saved)!.AsObject();
        json.Remove("Profiles");
        File.WriteAllText(path, json.ToJsonString());
        Check(store.Load()!.Profiles.Count == 0, "settings without a profiles property load with no profiles");
        foreach (string invalid in new[] { "null", "[null]", """[{"Name":"Missing playback"}]""", """[{"Playback":{"Id":"p","Name":"Output"}}]""" })
        {
            json["Profiles"] = JsonNode.Parse(invalid);
            File.WriteAllText(path, json.ToJsonString());
            Reject<InvalidDataException>(() => store.Load(), "reject malformed profile data: " + invalid);
        }
        File.WriteAllText(path, "{");
        Reject<JsonException>(() => store.Load(), "reject truncated profile settings");

        using var keys = new Hotkeys();
        var commands = new List<HotkeyTarget>();
        keys.Triggered += commands.Add;
        void Send(int id) => SendMessage(keys.Handle, 0x312, (IntPtr)id, IntPtr.Zero);
        keys.Install(initial);
        Reject<IOException>(() => keys.Install(loaded, () => throw new IOException("save failed")), "failed save after acquiring profile shortcut");
        Send(501); Send(502); Send(503);
        Check(commands.SequenceEqual([new HotkeyTarget(null), new HotkeyTarget(desk.Id)]),
            "failed save leaves cycle and device shortcuts active and drops the new profile shortcut");
        keys.Install(loaded);
        commands.Clear();
        Send(504); // The failed registration transaction consumed ID 503.
        Check(commands.SequenceEqual([new HotkeyTarget(null, game)]), "WM_HOTKEY routes the retried shortcut to the complete profile");
        keys.Install(loaded.WithoutProfile(0));
        commands.Clear();
        Send(504);
        Check(commands.Count == 0, "removed profile no longer handles its old WM_HOTKEY");
    }
}
