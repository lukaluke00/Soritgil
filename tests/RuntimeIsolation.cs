using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Input;
using Microsoft.Win32;
using Soritgil;

// Opt-in test for locally built ZIPs. Never changes the machine's .NET installation
// or the user's settings. An empty shared framework search path must break Lite.
internal static class RuntimeIsolation
{
    private enum Startup { FirstRun, Saved, Conflict, Damaged }

    private static (string? Settings, string? Backup, LoginState Login) Capture(string path, LoginStart login)
    {
        static string? Hash(string file)
        {
            try
            {
                using var stream = File.OpenRead(file);
                return Convert.ToHexString(SHA256.HashData(stream));
            }
            catch (Exception ex) when (ex is DirectoryNotFoundException or FileNotFoundException) { return null; }
        }
        return (Hash(path), Hash(path + ".bak"), login.Read());
    }

    public static void Run()
    {
        if (Process.GetProcessesByName("Soritgil").Length != 0)
            throw new CheckFailure("Exit Soritgil before testing the packages.");
        try
        {
            // Observe the host solely to verify noninterference, including on failure.
            var login = LoginStart.ForCurrentUser();
            var before = Capture(SettingsStore.DefaultFile, login);
            try { RunIsolated(); }
            finally
            {
                if (before != Capture(SettingsStore.DefaultFile, login))
                    throw new CheckFailure("User settings, backup or sign-in registration changed during the test.");
            }
        }
        catch (Exception ex) when (ex is not CheckFailure)
        {
            // System error messages may contain a personal path.
            throw new CheckFailure($"Package check failed ({ex.GetType().Name}).");
        }
        Console.WriteLine("Package checks passed. Settings, backup and sign-in registration unchanged.");
    }

    private static void RunIsolated()
    {
        var version = typeof(Controller).Assembly.GetName().Version!.ToString(3);
        var packages = Path.Combine("dist", "packages", version);
        var sums = File.ReadAllLines(Path.Combine(packages, "SHA256SUMS.txt"));
        var id = Guid.NewGuid();
        string subkey = PackageCheck.Subkey(id);
        using var existing = Registry.CurrentUser.OpenSubKey(subkey);
        if (existing != null || Directory.Exists(PackageCheck.Folder(id)))
            throw new CheckFailure("Package test location already exists.");
        var temp = Directory.CreateDirectory(PackageCheck.Folder(id));
        string root = Path.Combine(temp.FullName, "dotnet");
        string cache = Path.Combine(temp.FullName, "bundle");
        try
        {
            // Supply hostfxr only, so a runtime lookup cannot fall back to Program Files.
            var dotnet = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory()).Parent!.Parent!.Parent!;
            var fxr = new DirectoryInfo(Path.Combine(dotnet.FullName, "host", "fxr"))
                .GetDirectories().Where(d => Version.TryParse(d.Name, out _)).MaxBy(d => Version.Parse(d.Name))!;
            var dest = Directory.CreateDirectory(Path.Combine(root, "host", "fxr", fxr.Name));
            File.Copy(Path.Combine(fxr.FullName, "hostfxr.dll"), Path.Combine(dest.FullName, "hostfxr.dll"));
            if (sums.Length != 2) throw new CheckFailure("Expected two ZIP checksums.");
            Test("lite", "dist/Soritgil.exe");
            Test("standalone", "dist/standalone/Soritgil.exe");
        }
        finally
        {
            try { Registry.CurrentUser.DeleteSubKey(subkey, false); }
            finally
            {
                temp.Refresh();
                if (temp.FullName != Path.GetFullPath(PackageCheck.Folder(id)) ||
                    temp.Parent?.FullName != Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())) ||
                    temp.LinkTarget != null)
                    throw new CheckFailure("Unexpected package test directory.");
                temp.Delete(recursive: true);
            }
        }

        void Test(string edition, string published)
        {
            string name = $"Soritgil-{version}-win-x64-{edition}.zip";
            string folder = Directory.CreateDirectory(Path.Combine(temp.FullName, edition)).FullName;
            string exe = Path.Combine(folder, "Soritgil.exe");
            using (var file = File.OpenRead(Path.Combine(packages, name)))
            {
                if (!sums.Contains($"{Convert.ToHexString(SHA256.HashData(file))}  {name}"))
                    throw new CheckFailure($"Checksum mismatch: {name}");
                file.Position = 0;
                using var zip = new ZipArchive(file);
                zip.Entries.Single(e => e.FullName == "Soritgil.exe").ExtractToFile(exe);
            }
            using (var original = File.OpenRead(published))
            using (var copy = File.OpenRead(exe))
                if (!SHA256.HashData(copy).SequenceEqual(SHA256.HashData(original)))
                    throw new CheckFailure($"Published executable mismatch: {name}");

            var start = new ProcessStartInfo(exe, $"--startup --package-check {id:N}")
            {
                WorkingDirectory = folder, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardError = edition == "lite"
            };
            start.Environment["DOTNET_ROOT_X64"] = start.Environment["DOTNET_ROOT"] = root;
            start.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = cache;
            start.Environment["DOTNET_DISABLE_GUI_ERRORS"] = "1";
            string path = Path.Combine(folder, "settings.json");
            var login = new LoginStart(exe, subkey);
            if (edition == "lite") { Launch(null); return; }
            Launch(Startup.FirstRun);
            var (settings, blocker) = ChooseShortcuts();
            var store = new SettingsStore(path);
            store.Save(settings);
            store.Save(settings with { Compact = true });
            login.Save(login.Read(), true, () => { });
            if (login.Read().Status != LoginStatus.On) throw new CheckFailure("Isolated sign-in fixture failed.");
            Launch(Startup.Saved);
            using (var owner = new Hotkeys())
            {
                owner.Install(blocker);
                Launch(Startup.Conflict);
            }
            File.WriteAllText(path, "{");
            Launch(Startup.Damaged);

            void Launch(Startup? scenario)
            {
                var before = Capture(path, login);
                using var process = Process.Start(start)!;
                try
                {
                    if (scenario == null)
                    {
                        var diagnostic = process.StandardError.ReadToEndAsync();
                        if (!process.WaitForExit(10000) || process.ExitCode != unchecked((int)0x80008096) ||
                            !diagnostic.Result.Contains("Microsoft.NETCore.App"))
                            throw new CheckFailure("Lite did not report FrameworkMissingFailure.");
                        Console.WriteLine("Lite control passed. No shared runtime available (0x80008096).");
                    }
                    else CheckStandalone(process, cache, scenario.Value);
                }
                finally
                {
                    if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
                    if (before != Capture(path, login))
                        throw new CheckFailure($"Isolated settings, backup or sign-in changed during {scenario}.");
                }
            }
        }
    }

    // Only the cycle key is shared by the two fixtures. Probe all three keys
    // first so a shortcut already in use by another application is never assumed free.
    private static (Preferences Settings, Preferences Blocker) ChooseShortcuts()
    {
        const ModifierKeys mods = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift;
        using var probe = new Hotkeys();
        for (int i = 0; i < 24; i += 3)
        {
            var settings = new Preferences
            {
                Common = mods, Language = UiLanguage.English, Cycle = new(mods, Key.A + i),
                Slots = [new(new("fixture", "Test Output"), new(mods, Key.B + i))]
            };
            var blocker = settings.ChangeShortcut(0, new(mods, Key.C + i));
            try
            {
                probe.Install(settings);
                probe.Install(blocker);
                return (settings, blocker);
            }
            catch (InvalidOperationException) { }
        }
        throw new CheckFailure("No free package test shortcuts.");
    }

    static void CheckStandalone(Process process, string cache, Startup scenario)
    {
        IntPtr tray = IntPtr.Zero;
        if (!SpinWait.SpinUntil(() =>
            {
                if (process.HasExited) throw new CheckFailure($"Standalone stopped during {scenario} startup.");
                tray = FindWindow(null, "Soritgil.Tray");
                GetWindowThreadProcessId(tray, out int id);
                return id == process.Id && process.WaitForInputIdle(250);
            }, 15000))
            throw new CheckFailure("The packaged tray did not start.");
        process.Refresh();
        // The Windows single-file host embeds CoreCLR. Check the extracted WPF libraries.
        var modules = process.Modules.Cast<ProcessModule>().ToArray();
        foreach (var name in new[] { "PresentationNative_cor3.dll", "wpfgfx_cor3.dll" })
            if (!modules.Any(m => name.Equals(m.ModuleName, StringComparison.OrdinalIgnoreCase) &&
                m.FileName.StartsWith(cache + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                throw new CheckFailure($"Did not load {name} from the fresh bundle cache.");
        if (modules.Any(m => m.FileName.Contains(@"\shared\Microsoft.", StringComparison.OrdinalIgnoreCase)))
            throw new CheckFailure("Unexpected shared runtime module.");

        var owner = new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id);
        if (scenario != Startup.Saved)
        {
            string expected = scenario switch
            {
                Startup.Damaged => "RestoreBackup",
                Startup.Conflict => "RetryHotkeys",
                _ => "LoginJump"
            };
            var prompt = new PropertyCondition(AutomationElement.AutomationIdProperty, expected);
            if (!SpinWait.SpinUntil(() =>
                {
                    foreach (AutomationElement window in AutomationElement.RootElement.FindAll(TreeScope.Children, owner))
                    {
                        var button = window.FindFirst(TreeScope.Descendants, prompt);
                        if (button == null || !button.Current.IsEnabled) continue;
                        process.Refresh();
                        return process.CloseMainWindow();
                    }
                    return false;
                }, 6000))
                throw new CheckFailure($"Missing {scenario} settings action.");
        }
        if (scenario is Startup.Saved or Startup.Conflict)
        {
            if (!SpinWait.SpinUntil(() =>
                {
                    process.Refresh();
                    return process.MainWindowHandle == IntPtr.Zero;
                }, 3000))
                throw new CheckFailure("Standalone did not return to the tray.");
            // Target this instance. Only invoke the last menu button (Exit), never a device or profile.
            if (!PostMessage(tray, 0x8001, IntPtr.Zero, (IntPtr)0x10400))
                throw new CheckFailure("Cannot open the tray menu.");
            var buttons = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button);
            if (!SpinWait.SpinUntil(() =>
                {
                    foreach (AutomationElement window in AutomationElement.RootElement.FindAll(TreeScope.Children, owner))
                    {
                        var items = window.FindAll(TreeScope.Descendants, buttons);
                        if (items.Count < 2 || items[items.Count - 1].Current.Name is not ("Exit" or "종료")) continue;
                        ((InvokePattern)items[items.Count - 1].GetCurrentPattern(InvokePattern.Pattern)).Invoke();
                        return true;
                    }
                    return false;
                }, 5000))
                throw new CheckFailure("Could not find the tray exit command.");
        }
        if (!process.WaitForExit(6000) || process.ExitCode != 0)
            throw new CheckFailure($"Standalone failed to exit after {scenario}.");
        Console.WriteLine($"Standalone {scenario} passed using bundled WPF libraries.");
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string? className, string title);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle, out int processId);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr handle, uint message, IntPtr w, IntPtr l);
}
