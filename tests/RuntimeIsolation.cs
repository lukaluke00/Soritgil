using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Automation;
using Soritgil;

// Opt-in test for locally built ZIPs. Never changes the machine's .NET installation
// or the user's settings. An empty shared framework search path must break Lite.
internal static class RuntimeIsolation
{
    public static void Run()
    {
        if (Process.GetProcessesByName("Soritgil").Length != 0)
            throw new InvalidOperationException("Exit Soritgil before testing the packages.");
        var version = typeof(Controller).Assembly.GetName().Version!.ToString(3);
        var packages = Path.Combine("dist", "packages", version);
        var sums = File.ReadAllLines(Path.Combine(packages, "SHA256SUMS.txt"));
        var temp = Directory.CreateTempSubdirectory("소릿길 package ");
        string root = Path.Combine(temp.FullName, "dotnet");
        string cache = Path.Combine(temp.FullName, "bundle");
        string? SettingsHash() => File.Exists(SettingsStore.DefaultFile)
            ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(SettingsStore.DefaultFile))) : null;
        var settings = SettingsHash();
        var login = LoginStart.ForCurrentUser();
        var initial = login.Read();
        try
        {
            // Supply hostfxr only, so a runtime lookup cannot fall back to Program Files.
            var dotnet = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory()).Parent!.Parent!.Parent!;
            var fxr = new DirectoryInfo(Path.Combine(dotnet.FullName, "host", "fxr"))
                .GetDirectories().Where(d => Version.TryParse(d.Name, out _)).MaxBy(d => Version.Parse(d.Name))!;
            var dest = Directory.CreateDirectory(Path.Combine(root, "host", "fxr", fxr.Name));
            File.Copy(Path.Combine(fxr.FullName, "hostfxr.dll"), Path.Combine(dest.FullName, "hostfxr.dll"));
            if (sums.Length != 2) throw new InvalidDataException("Expected two ZIP checksums.");
            Test("lite", "dist/Soritgil.exe");
            Test("standalone", "dist/standalone/Soritgil.exe");
        }
        finally { temp.Delete(recursive: true); }
        if (SettingsHash() != settings || login.Read() != initial)
            throw new InvalidOperationException("User settings or sign-in registration changed during the test.");
        Console.WriteLine("Package checks passed. Settings and sign-in registration unchanged.");

        void Test(string edition, string published)
        {
            string name = $"Soritgil-{version}-win-x64-{edition}.zip";
            string folder = Directory.CreateDirectory(Path.Combine(temp.FullName, edition)).FullName;
            string exe = Path.Combine(folder, "Soritgil.exe");
            using (var file = File.OpenRead(Path.Combine(packages, name)))
            {
                if (!sums.Contains($"{Convert.ToHexString(SHA256.HashData(file))}  {name}"))
                    throw new InvalidDataException($"Checksum mismatch: {name}");
                file.Position = 0;
                using var zip = new ZipArchive(file);
                zip.Entries.Single(e => e.FullName == "Soritgil.exe").ExtractToFile(exe);
            }
            using (var original = File.OpenRead(published))
            using (var copy = File.OpenRead(exe))
                if (!SHA256.HashData(copy).SequenceEqual(SHA256.HashData(original)))
                    throw new InvalidDataException($"Published executable mismatch: {name}");

            var start = new ProcessStartInfo(exe, "--startup")
            {
                WorkingDirectory = folder, UseShellExecute = false, WindowStyle = ProcessWindowStyle.Hidden,
                RedirectStandardError = edition == "lite"
            };
            start.Environment["DOTNET_ROOT_X64"] = start.Environment["DOTNET_ROOT"] = root;
            start.Environment["DOTNET_BUNDLE_EXTRACT_BASE_DIR"] = cache;
            start.Environment["DOTNET_DISABLE_GUI_ERRORS"] = "1";
            using var process = Process.Start(start)!;
            try
            {
                if (edition == "lite")
                {
                    var diagnostic = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(10000) || process.ExitCode != unchecked((int)0x80008096) ||
                        !diagnostic.Result.Contains("Microsoft.NETCore.App"))
                        throw new InvalidOperationException("Lite did not report FrameworkMissingFailure.");
                    Console.WriteLine("Lite control passed. No shared runtime available (0x80008096).");
                    return;
                }
                CheckStandalone(process, cache, settings != null);
            }
            finally
            {
                if (!process.HasExited) { process.Kill(); process.WaitForExit(); }
            }
        }
    }

    static void CheckStandalone(Process process, string cache, bool saved)
    {
        IntPtr tray = IntPtr.Zero;
        if (!SpinWait.SpinUntil(() =>
            {
                tray = FindWindow(null, "Soritgil.Tray");
                GetWindowThreadProcessId(tray, out int id);
                return id == process.Id && process.WaitForInputIdle(250);
            }, 15000))
            throw new InvalidOperationException("The packaged tray did not start.");
        process.Refresh();
        // The Windows single-file host embeds CoreCLR. Check the extracted WPF libraries.
        var modules = process.Modules.Cast<ProcessModule>().ToArray();
        foreach (var name in new[] { "PresentationNative_cor3.dll", "wpfgfx_cor3.dll" })
            if (!modules.Any(m => name.Equals(m.ModuleName, StringComparison.OrdinalIgnoreCase) &&
                m.FileName.StartsWith(cache + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException($"Did not load {name} from the fresh bundle cache.");
        if (modules.Any(m => m.FileName.Contains(@"\shared\Microsoft.", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Unexpected shared runtime module.");
        Console.WriteLine("Standalone started with bundled WPF libraries from a fresh cache.");
        if (saved)
        {
            if (process.MainWindowHandle != IntPtr.Zero) throw new InvalidOperationException("Unexpected startup window.");
            // Target this instance. Only invoke the last menu button (Exit), never a device or profile.
            if (!PostMessage(tray, 0x8001, IntPtr.Zero, (IntPtr)0x10400))
                throw new InvalidOperationException("Cannot open the tray menu.");
            var owner = new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id);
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
                throw new InvalidOperationException("Could not find the tray exit command.");
        }
        else if (!SpinWait.SpinUntil(() => process.CloseMainWindow(), 5000))
            throw new InvalidOperationException("Missing first-run settings window.");
        if (!process.WaitForExit(6000) || process.ExitCode != 0)
            throw new InvalidOperationException("Standalone failed to exit cleanly.");
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string? className, string title);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr handle, out int processId);
    [DllImport("user32.dll")]
    static extern bool PostMessage(IntPtr handle, uint message, IntPtr w, IntPtr l);
}
