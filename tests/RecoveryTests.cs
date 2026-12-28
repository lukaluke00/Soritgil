using System;
using System.IO;
using System.Linq;
using System.Windows.Input;
using Soritgil;

internal static partial class Checks
{
    public static void RecoveryTests(string temp)
    {
        var path = Path.ChangeExtension(temp, "recovery.json");
        var backup = path + ".bak";
        string[] Quarantined() => Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + ".corrupt-*");
        var store = new SettingsStore(path);
        var profile = new AudioProfile("Night", b, x, new Shortcut(ModifierKeys.Alt, Key.F7), VolumeMode.Limit, 32);
        var original = p.WithDevices([c, b, a]).WithProfile(-1, profile).WithAlias(b.Id, "Desk") with
        {
            UndoShortcut = new Shortcut(ModifierKeys.Control | ModifierKeys.Shift, Key.F6)
        };
        Check(store.Inspect().Status == SettingsStatus.Missing, "missing primary and backup mean first run");
        store.Save(original);
        var valid = File.ReadAllBytes(path);
        store.Save(p);
        Check(File.ReadAllBytes(backup).SequenceEqual(valid), "ordinary save rotates the last valid settings");

        const string damaged = "{";
        File.WriteAllText(path, damaged);
        var opened = store.Inspect();
        Check(opened is { Status: SettingsStatus.Damaged, Current: null, Backup: not null } &&
            opened.Backup.Profiles.Single() == profile, "damage offers a validated backup without applying it");
        Check(File.ReadAllText(path) == damaged && File.ReadAllBytes(backup).SequenceEqual(valid) && Quarantined().Length == 0,
            "abandoning recovery leaves both files untouched");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Error(() => store.Save(opened.Backup!), "locked primary blocks recovery after inspection");
        Check(File.ReadAllText(path) == damaged && File.ReadAllBytes(backup).SequenceEqual(valid) && Quarantined().Length == 0,
            "failed recovery preserves both files for retry");
        store.Save(opened.Backup!);
        Check(File.ReadAllBytes(backup).SequenceEqual(valid) && File.ReadAllText(Quarantined().Single()) == damaged,
            "recovering preserves the good backup and separates the damaged primary");
        var restarted = new SettingsStore(path).Inspect();
        Check(restarted is { Status: SettingsStatus.Ready, Current: { } restored, Backup: null } &&
            restored.Display(b) == "Desk" && restored.Slots.SequenceEqual(original.Slots) &&
            restored.Profiles.Single() == profile && restored.Bindings().SequenceEqual(original.Bindings()),
            "restored settings survive restart with aliases, order, shortcuts and volume intact");

        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(store.Inspect().Status == SettingsStatus.Unavailable, "a locked file is never mistaken for a first run");
        Error(() => store.Save(p), "an unreadable session cannot overwrite settings after a lock clears");
        Check(store.Inspect().Status == SettingsStatus.Ready && File.ReadAllBytes(path).SequenceEqual(valid),
            "reinspection after unlocking reads the existing settings");

        File.WriteAllText(path, "{}");
        Check(store.Inspect().Backup != null, "invalid settings with valid JSON offer the last good backup");
        File.WriteAllText(backup, "{}");
        Error(() => store.Save(original), "changed backup cancels pending recovery");
        Check(File.ReadAllText(path) == "{}" && File.ReadAllText(backup) == "{}" && Quarantined().Length == 1,
            "a changed backup and damaged primary remain untouched");
        Check(store.Inspect() is { Status: SettingsStatus.Damaged, Backup: null },
            "semantically invalid backup is rejected using the same validation as the primary");
        File.WriteAllBytes(path, valid);
        Error(() => store.Save(p), "externally repaired primary cancels a stale start-over request");
        Check(File.ReadAllBytes(path).SequenceEqual(valid) && File.ReadAllText(backup) == "{}",
            "a stale recovery draft cannot overwrite newer settings");

        File.WriteAllBytes(backup, valid);
        File.WriteAllText(path, "{}");
        using (File.Open(backup, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(store.Inspect().Status == SettingsStatus.Unavailable, "unreadable backup blocks destructive recovery");
        Check(store.Inspect().Backup != null, "unlocking makes the backup available for a fresh choice");
        store.Save(p);
        Check(File.ReadAllBytes(backup).SequenceEqual(valid) && Quarantined().Length == 2 &&
            Quarantined().Any(f => File.ReadAllText(f) == "{}") && store.Load()!.Profiles.Count == 0,
            "starting over preserves the backup and previously separated damaged files");

        var orphan = Path.ChangeExtension(temp, "orphan.json");
        File.WriteAllBytes(orphan + ".bak", valid);
        var missing = new SettingsStore(orphan);
        Check(missing.Inspect() is { Status: SettingsStatus.Damaged, Backup: not null },
            "a missing primary with a good backup still offers recovery");
        missing.Save(original);
        Check(File.ReadAllBytes(orphan + ".bak").SequenceEqual(valid), "recreating the primary leaves its backup alone");

        var alone = Path.ChangeExtension(temp, "alone.json");
        File.WriteAllText(alone, damaged);
        var noBackup = new SettingsStore(alone);
        Check(noBackup.Inspect() is { Status: SettingsStatus.Damaged, Backup: null },
            "a damaged primary without a backup offers no invalid restore");
        noBackup.Save(p);
        Check(!File.Exists(alone + ".bak") && noBackup.Load()!.Slots.SequenceEqual(p.Slots),
            "a damaged primary never becomes a new backup");
    }
}
