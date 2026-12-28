<p align="center">
  <img src="docs/showcase-en.png" width="920" alt="Soritgil for Windows 11 — hover over the tray icon to see your speakers, call device and next output.">
</p>

<p align="center">
  <strong>English</strong> · <a href="README.ko.md">한국어</a> &nbsp;&nbsp; | &nbsp;&nbsp;
  <a href="#get-started">Get started</a> · <a href="#audio-profiles">Audio profiles</a> · <a href="#shortcuts">Shortcuts</a> · <a href="#build-and-test">Build and test</a>
</p>

# Soritgil · 소릿길

Switch Windows 11 audio outputs from the tray or with a keyboard shortcut. Play music through speakers and take calls on a headset. A gaming profile can switch both to the headset and lower its volume if it exceeds 30%. When you finish, preview what will change and restore your previous settings in one step.

**Author** &nbsp; H.K. KIM · [@lukaluke00](https://github.com/lukaluke00)

**[Download v0.7.0](https://github.com/lukaluke00/Soritgil/releases/tag/v0.7.0)** · Windows 11 x64 · C# · .NET 10 · WPF

## How switching works

- [Output selection](core/Outputs.cs) runs independently of the WPF interface. Cycling skips disconnected favorites and keeps their place in the list.
- [Windows audio routing](src/Audio.cs) reads the current console, multimedia and communications outputs through Core Audio. It rechecks the state after each change because Windows can change two roles together. If the result still differs from the profile, Soritgil tries to restore the previous outputs. The undocumented `IPolicyConfig` interface used to switch defaults may change with Windows updates.
- [Profile tests](tests/ProfileAudio.cs) simulate disconnected devices, failed switches and requests that Windows silently ignores. In local testing, v0.7.0 passed 429 checks with simulated audio devices. All 14 generated UI previews matched the reference images. [Hardware checks](#optional-hardware-checks) run separately.

## Get started

**Terms for the executable.** For v0.7.0 copies that include the [Soritgil Personal Use License 1.0](LICENSE.txt), only personal, non-commercial use of the executable is free. Work, commercial or organizational use and redistribution require prior written permission from the copyright holder. Read `LICENSE.txt` and the applicable terms in the ZIP’s `licenses` folder before installing or using the app. Proceed only if you agree.

**Source code.** You may view the code as a portfolio sample. For public repositories, the [GitHub Terms of Service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#5-license-grant-to-other-users) allow viewing and forking on GitHub. Beyond the rights granted by those terms and applicable law, using the source, modifying the program or distributing modified versions requires prior written permission under section 2. No additional open-source license is granted.

**Running the packaged app**

1. Download [Standalone](https://github.com/lukaluke00/Soritgil/releases/download/v0.7.0/Soritgil-0.7.0-win-x64-standalone.zip) for the bundled runtime or [Lite](https://github.com/lukaluke00/Soritgil/releases/download/v0.7.0/Soritgil-0.7.0-win-x64-lite.zip) if you have .NET 10 Desktop Runtime x64. Both executables are unsigned. Compare the ZIP’s SHA-256 with the corresponding entry in [SHA256SUMS.txt](https://github.com/lukaluke00/Soritgil/releases/download/v0.7.0/SHA256SUMS.txt), extract all files to a permanent folder and run `Soritgil.exe`.
2. Select **Choose devices** and check up to nine outputs in the order you want to cycle through them. Give each one a short **Alias** if the Windows names look alike.
3. Select **Save to tray**. This enables your shortcuts and leaves your current output in place. Clicking a device name switches immediately.

**Hover** over the tray icon to see the current output, calls, next output and cycle shortcut. **Left- or right-click** to pick an output or saved profile, open settings or exit. If the icon is hidden, open the taskbar overflow. Launching Soritgil again opens settings.

**Tray menu** in settings previews your unsaved edits. Selecting a device or profile there applies its output and volume changes immediately. **Cancel** leaves those changes in effect.

### Restore previous outputs

In the tray menu or settings, preview the playback and communications devices you’ll return to. The preview uses your aliases and, when a profile changed the volume, shows which device and level will be restored.

Choose **Restore previous outputs** to undo the last actual change once. If a profile changed only the volume on the current device, choose **Restore previous volume**. Running a profile that changes nothing keeps the previous undo available. Soritgil keeps one entry in memory, clears it on exit and writes no history log.

If you adjust volume or mute after applying a profile, restore preserves those changes. Restoring outputs requires all three Windows output roles to have assigned devices before and after the switch. If Windows or another app changed the defaults, or a required device is disconnected, Soritgil leaves the current outputs in place.

When restore is unavailable, settings and the tray menu explain why. In settings, press Tab to focus the explanation. If Soritgil cannot read the device volume, it leaves the outputs and volume alone. Retry before exiting the app once it can read the volume on the same device again.

To assign an optional shortcut, select **No shortcut** next to **Restore previous outputs** in settings, enable **Assign a shortcut**, choose a combination and save.

## Audio profiles

Under **Audio profiles**, choose how to start.

- **Add from current outputs** fills in both devices, including the specific device currently handling calls. Both must be connected, and Windows must use the same device for console and multimedia playback.
- **Add profile** lets you choose any connected playback device, including one outside your favorites. **Keep current communications output** leaves calls on whichever device is active when you run the profile. You can also select a specific call device.

Give the profile a unique name and optionally select **Assign a shortcut**. **Apply** updates the draft. Select **Save to tray** to save the profile and enable its shortcut. [View the profile editor](docs/profile-en.png)

Click a profile name in settings to run it immediately. Profiles use their own choice for calls regardless of **Also switch the communications output**. If a required device disconnects, reconnect it or **Edit** the profile to use another device.

### Playback volume

In the profile editor, choose a **Playback volume** setting. The profile applies it once each time you run it, even if the playback device is already active.

| Setting | Example using 30% |
| --- | --- |
| **Keep current volume** | Leaves the device’s volume unchanged. |
| **Set to this volume** | Sets the volume to 30%, whether it was higher or lower. |
| **Lower only if above this level** | Lowers 60% to 30% and leaves 20% alone. You can still turn it up afterwards. |

The last two options accept 0–100%. They change the playback device’s **master volume**, affecting all apps using that device. Mute and the volume of a separate communications device stay unchanged.

New profiles, including those created with **Add from current outputs**, and profiles from v0.5 default to **Keep current volume**. Choosing a different playback device in the editor resets this setting to **Keep current volume**. Selecting or cycling through individual devices leaves volume unchanged.

### Arrange favorites and profiles

In settings, drag a row by its handle or use the up and down buttons within each list. The favorites order controls cycling. Shortcuts stay with their devices and profiles. To delete a profile, click the trash icon and confirm. **Save to tray** keeps your changes. **Cancel** discards unsaved edits, including reordering and deletions. Output and volume changes you already applied stay in effect.

## Shortcuts

| Default shortcut | Action |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>1</kbd> … <kbd>9</kbd> | Switch directly to the assigned output |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>0</kbd> | Cycle through connected favorites |
| Unassigned | Restore previous outputs or volume |

Click a shortcut to rebind it. **Edit modifiers** changes only the device and cycle shortcuts. Restore and profile shortcuts are independent. To change a profile shortcut, select **Edit**. Use one or more of Ctrl, Alt, Shift and Win with a number, numpad key, letter, F1–F11 or Space.

If a shortcut is in use at startup, Soritgil opens settings and lists **Unavailable shortcuts**. The tray menu marks those shortcuts as **Inactive**. Other shortcuts work immediately. Free the combination in the other app, then select **Retry shortcuts** to try the saved combinations again. If the conflict persists, choose a different shortcut and save.

## Make it yours

<p align="center">
  <a href="docs/settings-en.png"><img src="docs/settings-en.png" width="51%" alt="Windows 11 layout in dark mode with three named outputs"></a>
  <a href="docs/compact-en.png"><img src="docs/compact-en.png" width="45%" alt="Compact layout in light mode with a teal accent"></a>
</p>

- **Aliases** are local to Soritgil. Clear the field to restore the original label. Removing and reselecting the same device ID keeps the alias.
- **Calls** stay on the current Windows communications output by default. Enable **Also switch the communications output** to move calls when switching or cycling through individual devices. Microphones and app-specific device choices stay unchanged.
- **Appearance** follows Windows by default. Choose a light or dark theme, an accent color and a layout.
- **[Switch notifications](docs/alert-en.png)** show the playback and communications outputs that Windows confirmed. If all roles use the same device, it appears once. If a switch fails, the message explains why and reports the outcome of any recovery attempt.
- **Notification settings** let you preview the bottom-center or bottom-right position and choose 1.1, 2.5 (default) or 5 seconds. Error messages stay visible for at least 3.5 seconds. With notifications off, you can still check the last switch error on the [hover card](docs/hover-en.png) and use the [tray menu](docs/menu-en.png).
- **Language** follows Windows, using Korean for a Korean UI and English otherwise. Select either language manually to preview it. Save to keep it or cancel to revert.
- Select **Startup** at the top of settings or focus it with Tab and press Enter to jump to **Start at sign-in**. It’s off by default. Changing the switch shows both the current and pending states. Select **Save to tray** to apply the change at your next sign-in.
- If this copy of Soritgil is registered to start at sign-in, **Turn off startup now** removes its entry immediately, even if a shortcut is in use. This leaves other edits unsaved. **Cancel** keeps startup off.

<details>
<summary>Disconnected devices, local settings, updates and removal</summary>

Disconnected devices keep their shortcuts and are skipped when cycling. If a driver changes a device ID, select the new entry again.

Settings and profiles live in `%LOCALAPPDATA%\Soritgil\settings.json`. Saving over a valid file backs it up to `settings.json.bak`. If you move the app and use **Start at sign-in**, run it from its new location and save again.

**Settings recovery.** Choose **Load backup** to review a valid backup when available, or **Start fresh**. Files stay unchanged until you select **Save to tray**. That save keeps the existing backup and sets aside any damaged original as `settings.json.corrupt-<GUID>`. If Soritgil disables saving because it can’t open a file, check permissions or close other apps using it, then select **Retry reading**.

**Update** — Choose **Exit** from the tray. Back up the entire app folder, including its licenses, and `settings.json`. Extract the new ZIP into the app folder and keep the executable name.

**Roll back** — Disable startup and exit Soritgil. Keep a separate copy of the current settings if you want to preserve your profiles. Restore the entire app folder and settings file you backed up before updating.

To remove the app, disable startup, choose **Exit** from the tray and delete the extracted files. To clear your preferences, also delete `settings.json`, its backup and any damaged copies. Windows keeps the last selected output.

</details>

## Build and test

With permission to use the source, open PowerShell at the project root on Windows 11 x64 with the .NET 10 SDK and Desktop Runtime installed. Exit Soritgil first. The [default checks](tests/Program.cs) temporarily register shortcuts, read the Windows output list and test startup using a temporary registry key. They simulate output changes and generate previews in `test-output` using fictional devices.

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

The separate [profile volume check](tests/VolumeLive.cs) **changes real playback and communications outputs and volume**. Pause calls and playback first. Avoid connecting devices or changing volume during the test. It selects a device, exercises both modes and undo, and checks the original routes, levels and mute states afterwards. It can skip some or all checks depending on available devices and volume levels. If interrupted, verify your Windows sound settings.

```powershell
dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --live-volume
```

### Package checks

Run `.\build.ps1 -Test -Package` to create both ZIPs and `SHA256SUMS.txt` in `dist/packages/0.7.0`. The [packaging tool](tools/Package.cs) requires the matching Windows SDK redistributable Direct3D compiler, license and notices. Set `WindowsSdkDir` to the SDK root for a nondefault installation.

After packaging, run `dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --test-packages`. The [package test](tests/RuntimeIsolation.cs) isolates the .NET search path. Lite should detect the missing runtime and Standalone should start on its own. Standalone uses temporary settings and a temporary registry key to test first launch, saved settings, a shortcut conflict and a damaged file. The test compares the user’s settings and backup hashes and sign-in registration before and after the run.

The [app mark](src/SoritgilMark.xaml) is a WPF vector. Run `.\tools\Build-Icon.ps1` after editing it to regenerate the executable icon and [PNG](docs/soritgil.png).
