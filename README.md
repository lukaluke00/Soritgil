<p align="center">
  <img src="docs/showcase-en.png" width="920" alt="The Soritgil tray card shows current outputs, microphones and the next profile.">
</p>

<p align="center">
  <strong>English</strong> · <a href="README.ko.md">한국어</a> &nbsp;&nbsp; | &nbsp;&nbsp;
  <a href="#get-started">Get started</a> · <a href="#audio-profiles">Audio profiles</a> · <a href="#shortcuts">Shortcuts</a> · <a href="#build-and-test">Build and test</a>
</p>

# Soritgil · 소릿길

Switch Windows 11 outputs and microphones with a shortcut or from the tray. Save a gaming profile that sends game audio to your headset’s Game output, calls to Chat and your voice through a USB microphone. Hover over the tray icon to see your current microphone and what the next profile will change. When you finish, restore the previous devices and volume in one step.

**Author** &nbsp; H.K. KIM · [@lukaluke00](https://github.com/lukaluke00)

**[Download v0.9.1](https://github.com/lukaluke00/Soritgil/releases/tag/v0.9.1)** · Windows 11 x64 · C# · .NET 10 · WPF

## How switching works

- [Output selection](core/Outputs.cs) runs independently of the WPF interface. Cycling skips disconnected favorites and keeps their place in the list.
- [Windows audio routing](src/Audio.cs) reads console, multimedia and communications defaults for both playback and recording through Core Audio. Windows can change several roles together, so Soritgil checks the result and attempts to restore previous settings if a switch fails. The undocumented `IPolicyConfig` interface used to switch defaults may change with Windows updates.
- [Input and output tests](tests/InputRoutingTests.cs) cover profile switching and restore. [Profile cycle tests](tests/ProfileCycleTests.cs) cover profiles that share devices, cycling order and shortcut conflicts.
- [Profile tests](tests/ProfileAudio.cs) simulate disconnected devices, failed switches and requests that Windows silently ignores. In local testing, v0.9.1 passed 664 checks with simulated audio devices, including [restore and profile cycling tests](tests/Stability091Tests.cs). All 18 Korean and English UI previews matched the reference images.

## Get started

**Terms for the executable.** For v0.9.1 copies that include the [Soritgil Personal Use License 1.0](LICENSE.txt), only personal, non-commercial use of the executable is free. Work, commercial or organizational use and redistribution require prior written permission from the copyright holder. Read `LICENSE.txt` and the applicable terms in the ZIP’s `licenses` folder before installing or using the app. Proceed only if you agree.

**Source code.** You may view the code as a portfolio sample. For public repositories, the [GitHub Terms of Service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#5-license-grant-to-other-users) allow viewing and forking on GitHub. Beyond the rights granted by those terms and applicable law, using the source, modifying the program or distributing modified versions requires prior written permission under section 2. No additional open-source license is granted.

**Running the packaged app**

1. Download [Standalone](https://github.com/lukaluke00/Soritgil/releases/download/v0.9.1/Soritgil-0.9.1-win-x64-standalone.zip) for the bundled runtime or [Lite](https://github.com/lukaluke00/Soritgil/releases/download/v0.9.1/Soritgil-0.9.1-win-x64-lite.zip) if you have .NET 10 Desktop Runtime x64. Both executables are unsigned. Compare the ZIP’s SHA-256 with the corresponding entry in [SHA256SUMS.txt](https://github.com/lukaluke00/Soritgil/releases/download/v0.9.1/SHA256SUMS.txt), extract all files to a permanent folder and run `Soritgil.exe`.
2. Select **Choose devices** and check up to nine outputs in your preferred order. To start without an output, select **Add profile**, enter a name, choose a microphone and select **Apply**.
3. Select **Save to tray** to enable shortcuts and keep your current outputs and microphones. Clicking a device or profile name in settings switches immediately.

**Hover** over the tray icon to see your Windows outputs and microphones, the next output and the next profile. Settings also shows your default and communications microphones. If both use the same device, it appears on one line. Individual apps may use different devices.

**Left- or right-click** the icon to pick an output or saved profile, open settings or exit. If the icon is hidden, open the taskbar overflow. Launching Soritgil again opens settings.

The system tray shows saved profiles and shortcuts. **Tray menu** in settings previews your unsaved edits. Selecting a device or profile there applies its output, microphone and volume changes immediately. **Cancel** leaves those changes in effect.

### Restore previous audio settings

Preview the devices and playback volume you’ll return to in settings or the tray menu. The restore button reflects the last change. Choose **Restore previous audio settings** after changing both outputs and microphones, or **Restore previous microphones** after changing only microphones. The same button restores outputs or playback volume when you change those alone.

Soritgil remembers one change in memory, clears it on exit and writes no history log. Running a profile that changes nothing keeps the previous undo available. Switching with a shortcut closes the open tray menu. Reopen it to check the new restore target.

If you adjust volume or mute after applying a profile, restore preserves those changes. If Windows or another app changed a required default or a required device disconnected, Soritgil leaves the current settings in place.

If Soritgil temporarily cannot read the device list when you open the tray menu, it keeps your restore history. Retry before exiting once the devices and volume are readable again. Settings and the tray menu explain why restore is unavailable. In settings, press Tab to focus the explanation.

If Soritgil temporarily loses access to device information during a microphone switch, it retries recovery. If it cannot verify the result, check your outputs and microphones in Windows **Settings > System > Sound** before starting a call.

To assign an optional shortcut, select **No shortcut** next to the restore button in settings, enable **Assign a shortcut**, choose a combination and save.

## Audio profiles

Select **Add profile**, enter a name and choose at least one of four devices to change. A new profile starts with a playback device selected if one is available. Choose **Keep current** for any role you want to leave alone. You can pick connected devices outside your favorites.

| Example | Playback output | Communications output | Default microphone | Communications microphone |
| --- | --- | --- | --- | --- |
| Split game and voice chat | Headset - Game | Headset - Chat | USB mic | Same as default microphone |
| Switch microphones only | Keep current | Keep current | USB mic | Same as default microphone |
| Route calls to the current playback device | Keep current | Same as playback | Keep current | Keep current |

- **Separate Game and Chat outputs.** If Windows device names identify exactly one matching pair ending in ` - Game` and ` - Chat`, select the suggestion to fill in both outputs. The suggestion leaves microphones alone. You can also choose both devices manually.
- **Same as playback** and **Same as default microphone** follow the default at the time you run the profile, including a new default set by that profile. If you haven’t made a separate choice for calls, picking a default microphone for the first time selects **Same as default microphone**. Clear the checkbox to keep the current communications microphone or choose another one.
- **Add from current outputs** copies your playback and communications outputs. Both must be connected, and Windows must use the same device for console and multimedia playback.
- Select [**Include current microphones**](docs/capture-en.png) in that editor to copy the default and communications microphones separately, even if both use the same device. This option starts off. If Soritgil cannot read the microphones or the default and multimedia inputs differ, the editor explains why it copied only the outputs.

Give the profile a unique name and optionally select **Assign a shortcut**. **Apply** updates the draft. Select **Save to tray** to save the profile and enable its shortcut. [View the profile editor](docs/profile-en.png)

Click a profile name in settings to run it immediately. Profiles use their own choices regardless of **Also switch the communications output**. These changes affect apps that follow Windows defaults. Apps with their own device selections keep those settings. Soritgil never records audio or changes microphone volume or mute.

If a required device disconnects, Soritgil skips the entire profile. Reconnect the device or **Edit** the profile to use another one. Output-only profiles still work if Soritgil cannot read the microphone list.

### Cycle through profiles

Hover over the tray icon to preview the next profile, device changes and any volume setting. You can also check **Next profile** in settings. In the **Compact** layout, hover over the button for details.

Select **Next profile** to cycle through available profiles in list order. Soritgil checks the devices again before switching. If the preview has changed, Soritgil asks you to check again before it switches any devices. This also applies when a different device has the same name. If there is no next profile or Soritgil cannot read the volume needed to choose one, the button is disabled and the app explains why.

Soritgil starts from the last profile you applied if it still matches the current devices and volume. Otherwise it starts from the first matching profile. With no match, Soritgil runs the first available profile.

The profile cycle shortcut starts unassigned. Select **No shortcut** next to **Next profile**, enable **Assign a shortcut**, choose a key combination and save. This shortcut is independent of output cycling. Deleting the last profile and saving releases the shortcut in Windows. Saving a new profile registers the same key again.

### Playback volume

Select a specific playback device to enable a **Playback volume** setting. The profile applies it once each time you run it, even if the playback device is already active.

| Setting | Example using 30% |
| --- | --- |
| **Keep current volume** | Leaves the device’s volume unchanged. |
| **Set to this volume** | Sets the volume to 30%, whether it was higher or lower. |
| **Lower only if above this level** | Lowers 60% to 30% and leaves 20% alone. You can still turn it up afterwards. |

The last two options accept 0–100%. Devices can round the requested level. Soritgil considers the level reached if it is within half a percentage point of the requested value. They change the playback device’s **master volume**, affecting all apps using that device. Mute and the volume of a separate communications device stay unchanged.

New profiles, including those created with **Add from current outputs**, and profiles from v0.5 default to **Keep current volume**. Choosing a different playback device in the editor resets this setting to **Keep current volume**. Selecting or cycling through individual devices leaves volume unchanged.

### Arrange favorites and profiles

In settings, drag a row by its handle or use the up and down buttons within each list. Favorites and profiles each cycle in their own list order. Shortcuts stay with their devices and profiles. To delete a profile, click the trash icon and confirm. **Save to tray** keeps your changes. **Cancel** discards unsaved edits, including reordering and deletions. Output, microphone and volume changes you already applied stay in effect.

### Name microphones and replace disconnected devices

Open [**Manage devices**](docs/manager-en.png) and use **Microphone aliases** to give each microphone a short name. Numbers distinguish microphones with identical names. For outputs, select **Alias** next to the device in settings. Aliases are local to Soritgil. Clear a field to restore the original label.

If you replace hardware or a driver update makes a device appear disconnected, you can update all affected profiles together.

1. In **Manage devices**, choose a **Saved device**, then a **New device** of the same type. You can replace an output with another output or a microphone with another microphone.
2. Review the profiles, device roles, aliases and shortcuts under **Affected settings**. Profiles that use the replacement as their playback output reset to **Keep current volume**. Edit each profile to set a new level if needed.
3. Select **Apply**, then **Save to tray**. Your current Windows outputs and microphones stay active.

## Shortcuts

| Default shortcut | Action |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>1</kbd> … <kbd>9</kbd> | Switch directly to the assigned output |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>0</kbd> | Cycle through connected favorites |
| Unassigned | Cycle through available profiles |
| Unassigned | Restore previous outputs, microphones or volume |

When you have no favorite outputs, Soritgil skips registration of output and output cycle shortcuts. You can still use microphone profiles and restore shortcuts.

Click a shortcut to rebind it. **Edit modifiers** changes only the output and output cycle shortcuts. Restore, direct profile and profile cycle shortcuts are independent. To change a profile shortcut, select **Edit**. Use one or more of Ctrl, Alt, Shift and Win with a number, numpad key, letter, F1–F11 or Space.

If a shortcut is in use at startup, Soritgil opens settings and lists **Unavailable shortcuts**. The tray menu marks those shortcuts as **Inactive**. Other shortcuts work immediately. Free the combination in the other app, then select **Retry shortcuts** to try the saved combinations again. If the conflict persists, choose a different shortcut and save.

## Make it yours

<p align="center">
  <a href="docs/settings-en.png"><img src="docs/settings-en.png" width="51%" alt="Standard layout in dark mode with three named outputs"></a>
  <a href="docs/compact-en.png"><img src="docs/compact-en.png" width="45%" alt="Compact layout in light mode with a teal accent"></a>
</p>

- **Calls** stay on the current Windows communications output by default. Enable **Also switch the communications output** to move calls when switching or cycling through individual devices. Microphones and app-specific device choices stay unchanged.
- **Layout** offers **Standard** and **Compact** views. The theme and accent color follow Windows by default, or you can choose them yourself.
- **[Switch notifications](docs/alert-en.png)** show the playback and communications outputs that Windows confirmed. Profiles with microphone settings also show the default and communications microphones. If a switch fails, the message explains why and reports the outcome of any recovery attempt.
- **Notification settings** let you preview the bottom-center or bottom-right position and choose 1.1, 2.5 (default) or 5 seconds. Error messages stay visible for at least 3.5 seconds. With notifications off, you can still check the last switch error on the [hover card](docs/hover-en.png) and use the [tray menu](docs/menu-en.png).
- **Language** follows Windows, using Korean for a Korean UI and English otherwise. Select either language manually to preview it. Save to keep it or cancel to revert.
- Select **Startup** at the top of settings or focus it with Tab and press Enter to jump to **Start at sign-in**. It’s off by default. Changing the switch shows both the current and pending states. Select **Save to tray** to apply the change at your next sign-in.
- If this copy of Soritgil is registered to start at sign-in, **Turn off startup now** removes its entry immediately, even if a shortcut is in use. This leaves other edits unsaved. **Cancel** keeps startup off.

<details>
<summary>Disconnected devices, local settings, updates and removal</summary>

Disconnected devices keep their shortcuts and are skipped when cycling. If a driver changes a device ID, use **Manage devices** to select a replacement.

Settings and profiles live in `%LOCALAPPDATA%\Soritgil\settings.json`. Keep this file and its backups private. They can include the names and IDs of your outputs and microphones. Saving over a valid file backs it up to `settings.json.bak`. If you move the app and use **Start at sign-in**, run it from its new location and save again.

**Settings recovery.** Choose **Load backup** to review a valid backup when available, or **Start fresh**. Files stay unchanged until you select **Save to tray**. That save keeps the existing backup and sets aside any damaged original as `settings.json.corrupt-<GUID>`. If Soritgil disables saving because it can’t open a file, check permissions or close other apps using it, then select **Retry reading**.

**Update** — Choose **Exit** from the tray. Back up the entire app folder, including its licenses, and `settings.json`. Extract the new ZIP into the app folder and keep the executable name.

**Roll back** — Disable startup and exit Soritgil. Keep a separate copy of the current settings if you want to preserve your profiles. Restore the entire app folder and settings file you backed up before updating.

To remove the app, disable startup, choose **Exit** from the tray and delete the extracted files. To clear your preferences, also delete `settings.json`, its backup and any damaged copies. Windows keeps the last selected outputs and microphones.

</details>

## Build and test

With permission to use the source, open PowerShell at the project root on Windows 11 x64 with the .NET 10 SDK and Desktop Runtime installed. Exit Soritgil first. The [default checks](tests/Program.cs) temporarily register shortcuts, read the Windows output and input lists and test startup using a temporary registry key. They simulate changes to outputs and microphones and generate previews in `test-output` using fictional devices.

```powershell
.\build.ps1 -Test -Standalone
```

To skip Windows audio device enumeration, run the checks with simulated devices. These checks still use temporary global shortcuts and a temporary registry key.

```powershell
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --mock
```

| Executable | Runtime |
| --- | --- |
| `dist\Soritgil.exe` | Requires .NET 10 Desktop Runtime x64 |
| `dist\standalone\Soritgil.exe` | Includes the runtime |

### Optional hardware checks

**Keep logs private.** Listing outputs can reveal device names. Before sharing commands, logs or screenshots, remove device names, IDs, aliases and personal paths.

```powershell
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --list-outputs
```

The two [live checks](tests/Live.cs) below **change real Windows outputs**. Pause calls and playback first. Replace each placeholder with the exact label from `--list-outputs`, keeping the quotes. Each label must identify one connected device. The checks attempt to restore the original outputs. Verify them afterwards, especially if interrupted.

- `--live` cycles through A, B and the original default. Use three different devices. The last must be the current default for both console and multimedia.
- `--live-profile` tests playback and communications with two different devices.

```powershell
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --live "<output A>" "<output B>" "<original default>"
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --live-profile "<output A>" "<output B>"
```

The [input and output check](tests/LiveRouting080.cs) temporarily changes **real Windows defaults for outputs and microphones**, then attempts to restore them. It leaves volume unchanged and skips inputs or outputs if the defaults are unavailable or no alternative device is connected. Pause calls, playback and recording first. Keep devices connected and avoid changing defaults during the check. If interrupted, verify both input and output settings in Windows.

```powershell
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --live-routing
```

The separate [profile volume check](tests/VolumeLive.cs) **changes real playback and communications outputs and volume**. Pause calls and playback first. Avoid connecting devices or changing volume during the test. It selects a device, exercises both modes and undo, and checks the original routes, levels and mute states afterwards. It can skip some or all checks depending on available devices and volume levels. If interrupted, verify your Windows sound settings.

```powershell
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --live-volume
```

### Package checks

Run `.\build.ps1 -Test -Package` to create both ZIPs and `SHA256SUMS.txt` in `dist/packages/0.9.1`. The [packaging tool](tools/Package.cs) requires the matching Windows SDK redistributable Direct3D compiler, license and notices. Set `WindowsSdkDir` to the SDK root for a nondefault installation.

After packaging, run `dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --test-packages`. The [package test](tests/RuntimeIsolation.cs) isolates the .NET search path. Lite should detect the missing runtime and Standalone should start on its own. Standalone uses temporary settings and a temporary registry key to test first launch, saved settings, a shortcut conflict and a damaged file. The test compares the user’s settings and backup hashes and sign-in registration before and after the run.

The [app mark](src/SoritgilMark.xaml) is a WPF vector. Run `.\tools\Build-Icon.ps1` after editing it to regenerate the executable icon and [PNG](docs/soritgil.png).
