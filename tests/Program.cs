using System;
using Soritgil;
using System.Windows;

internal sealed class CheckFailure(string message) : Exception(message) { }

class TestProgram
{
    [STAThread]
    static int Main(string[] args)
    {
        try { Run(args); return 0; }
        catch (Exception ex)
        {
            // System exceptions and stack traces can contain local paths or endpoint details.
            Console.Error.WriteLine((args.Length == 0 || args is ["--mock"]) && ex is not CheckFailure
                ? $"Check failed in {ex.TargetSite?.Name} ({ex.GetType().Name})."
                : ex.Message);
            return 1;
        }
    }

    static void Run(string[] args)
    {
        if (args is ["--live", var first, var second, var original]) { Live.Run(first, second, original); return; }
        if (args is ["--list-outputs"]) { Live.ListOutputs(); return; }
        if (args is ["--live-profile", var playback, var calls]) { Live.Profiles(playback, calls); return; }
        if (args is ["--test-packages"]) { RuntimeIsolation.Run(); return; }
        if (args is ["--live-volume"]) { VolumeLive.Run(); return; }
        if (args is ["--live-routing"]) { Checks.LiveRouting080(); return; }
        if (args.Length == 0)
        {
            _ = new WindowsAudio().Read();
            WindowsAudio.CheckPolicyInterface();
            Console.WriteLine("Windows audio read and policy interface OK");
        }
        else if (args is not ["--mock"])
            throw new ArgumentException("Expected no arguments, --mock, --test-packages, --list-outputs, --live-volume, --live-routing, --live-profile <output A> <output B>, or --live <output A> <output B> <original default>.");
        Checks.LiveTargets();
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; Theme.Init();
        Visual.Run();
        Console.WriteLine("Visual OK");
        string path = System.IO.Path.GetFullPath("test-output/settings-" + Guid.NewGuid().ToString("N") + ".json");
        Checks.Logic(path); Checks.Registration(); Checks.ControllerTest(path);
        Checks.LanguageAliasesAndSignIn(path);
        Checks.LegacySettings(path);
        Checks.RecoveryTests(path);
        Checks.ProfileAudio();
        Checks.ProfileSettings(path);
        Checks.ProfileUI(path);
        Checks.RouteHistoryTests();
        Checks.CaptureTests();
        Checks.ReorderTests();
        Checks.SwitchControls(path);
        Checks.VolumeEditorTests();
        Checks.ProfileVolumeTests(path);
        Checks.StartupUiTests();
        Checks.StartupIntegrationTests(path);
        Checks.InputRoutingTests(path);
        Checks.ProfileEditor080Tests();
        Checks.ProfileCycleTests(path);
        Checks.Recovery090Tests();
        Checks.Capture090Tests(path);
        Checks.DeviceManagerTests(path);
        Checks.Preview090Tests(path);
        Checks.Stability091Tests(path);
        Console.WriteLine("All checks passed");
        app.Shutdown();
    }
}
