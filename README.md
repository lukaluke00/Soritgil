<p align="center">
  <img src="docs/showcase-en.png" width="920" alt="Soritgil for Windows 11 — hover over the tray icon to see your speakers, call device and next output.">
</p>

<p align="center">
  <strong>English</strong> · <a href="README.ko.md">한국어</a> &nbsp;&nbsp; | &nbsp;&nbsp;
  <a href="#get-started">Get started</a> · <a href="#audio-profiles">Audio profiles</a> · <a href="#shortcuts">Shortcuts</a> · <a href="#build-and-test">Build and test</a>
</p>

# Soritgil · 소릿길

Switch Windows 11 audio outputs from the tray or with a keyboard shortcut. Save a profile that sends music to your speakers and calls to your headset. When you start a game, switch both to your headset with one shortcut.

**Author** &nbsp; H.K. KIM · [@lukaluke00](https://github.com/lukaluke00)

**[Download the v0.4.1 pre-release](https://github.com/lukaluke00/Soritgil-Windows/releases/tag/v0.4.1)** · Windows 11 x64 · C# · .NET 10 · WPF

## How switching works

- [Output selection](core/Outputs.cs) runs independently of the WPF interface. Cycling skips disconnected favorites and keeps their place in the list.
- [Windows audio routing](src/Audio.cs) reads the current console, multimedia and communications outputs through Core Audio. It rechecks the state after each change because Windows can change two roles together. If the result still differs from the profile, Soritgil tries to restore the previous outputs. The undocumented `IPolicyConfig` interface used to switch defaults may change with Windows updates.
- [Profile tests](tests/ProfileAudio.cs) simulate disconnected devices, failed switches and requests that Windows silently ignores. In local testing, v0.4.1 passed 190 default checks. All 12 generated UI previews matched the reference images. [Hardware checks](#optional-hardware-checks) run separately.

## Get started

**Terms for the executable.** For v0.4.1 copies that include the [Soritgil Personal Use License 1.0](LICENSE.txt), only personal, non-commercial use of the executable is free. Work, commercial or organizational use and redistribution require prior written permission from the copyright holder. Read `LICENSE.txt` and the applicable terms in the ZIP’s `licenses` folder before installing or using the app. Proceed only if you agree.

**Source code.** You may view the code as a portfolio sample. For public repositories, the [GitHub Terms of Service](https://docs.github.com/en/site-policy/github-terms/github-terms-of-service#5-license-grant-to-other-users) allow viewing and forking on GitHub. Beyond the rights granted by those terms and applicable law, using the source, modifying the program or distributing modified versions requires prior written permission under section 2. No additional open-source license is granted.

**Running the packaged app**

1. From the [release assets](https://github.com/lukaluke00/Soritgil-Windows/releases/tag/v0.4.1), choose `*-standalone.zip` for the bundled runtime or `*-lite.zip` if you have .NET 10 Desktop Runtime x64. Both executables are unsigned. Compare the ZIP’s SHA-256 with the corresponding entry in `SHA256SUMS.txt`, extract all files to a permanent folder and run `Soritgil.exe`.
2. Select **Choose devices** and check up to nine outputs in the order you want to cycle through them. Give each one a short **Alias** if the Windows names look alike.
3. Select **Save to tray**. This enables your shortcuts and leaves your current output in place. Clicking a device name switches immediately.

**Hover** over the tray icon to see the current output, calls, next output and cycle shortcut. **Left- or right-click** to pick an output or saved profile, open settings or exit. If the icon is hidden, open the taskbar overflow. Launching Soritgil again opens settings.

## Audio profiles

1. Under **Audio profiles**, select **Add profile**. Give it a unique name and pick any connected playback device, including one outside your favorites.
2. Choose **Keep current communications output** or pick a specific device for calls. It can be the same as the playback device. Profiles use their own choice regardless of **Also switch the communications output**.
3. Optionally select **Assign a shortcut**. Select **Apply**, then **Save to tray** to make the profile available in the tray menu and enable its shortcut. [View the profile editor](docs/profile-en.png)

Click a profile name in settings to switch immediately. If a required device disconnects, the profile is unavailable until you reconnect it or **Edit** the profile to use another device.

To delete a profile, click the trash icon and confirm. Select **Save to tray** to keep your changes or **Cancel** to discard unsaved edits and deletions. Any output you already switched stays active.

## Shortcuts

| Default shortcut | Action |
| --- | --- |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>1</kbd> … <kbd>9</kbd> | Switch directly to the assigned output |
| <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>0</kbd> | Cycle through connected favorites |

Click a shortcut to rebind it. **Edit modifiers** changes the device and cycle shortcuts together. Profile shortcuts are separate and can be changed under **Edit**. Use one or more of Ctrl, Alt, Shift and Win with a number, numpad key, letter, F1–F11 or Space. If Windows or another app already uses a combination, choose a different one and save again.

## Make it yours

<p align="center">
  <a href="docs/settings-en.png"><img src="docs/settings-en.png" width="51%" alt="Windows 11 layout in dark mode with three named outputs"></a>
  <a href="docs/compact-en.png"><img src="docs/compact-en.png" width="45%" alt="Compact layout in light mode with a teal accent"></a>
</p>

- **Aliases** are local to Soritgil. Clear the field to restore the original label. Removing and reselecting the same device ID keeps the alias.
- **Calls** stay on the current Windows communications output by default. Enable **Also switch the communications output** to move calls when switching or cycling through individual devices. Microphones, volumes and app-specific device choices stay unchanged.
- **Appearance** follows Windows by default. Choose a light or dark theme, an accent color and a layout. Preview bottom-center or bottom-right notifications, or turn them off. The [hover card](docs/hover-en.png) and [tray menu](docs/menu-en.png) still work.
- **Language** follows Windows, using Korean for a Korean UI and English otherwise. Select either language manually to preview it. Save to keep it or cancel to revert.
- **Start at sign-in** is off by default. Enable it and save to start in the tray for your Windows account.

<details>
<summary>Device order, local settings, updates and removal</summary>

Uncheck a device and recheck it to move it to the end. Disconnected devices retain their assignments and are skipped when cycling. If a driver changes a device ID, select the new entry again.

Settings and profiles live in `%LOCALAPPDATA%\Soritgil\settings.json`. Each save backs up the previous settings to `settings.json.bak`. The optional sign-in entry points to the current executable. If you move the app, run it from its new location and save again.

**Update** — Choose **Exit** from the tray. Back up the entire app folder, including its licenses, and `settings.json`. Extract the new ZIP into the app folder and keep the executable name.

**Roll back** — Turn off **Start at sign-in**, save and exit Soritgil. Keep a separate copy of the current settings if you want to preserve your profiles. Restore the entire app folder and settings file you backed up before updating.

To remove the app, turn off **Start at sign-in**, save, choose **Exit** from the tray, and delete the executable. Delete the two settings files if you want to clear your preferences. Windows keeps the last selected output.

</details>

## Build and test

With permission to use the source, open PowerShell at the project root on Windows 11 x64 with the .NET 10 SDK and Desktop Runtime installed. Exit Soritgil first. The [default checks](tests/Program.cs) temporarily register shortcuts, read the Windows output list and test startup using a temporary registry key. They simulate output changes and generate previews in `test-output` using fictional devices.

```powershell
.\build.ps1 -Test -Standalone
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

### Package checks

Run `.\build.ps1 -Test -Package` to create both ZIPs and `SHA256SUMS.txt` in `dist/packages/0.4.1`. The [packaging tool](tools/Package.cs) requires the matching Windows SDK redistributable Direct3D compiler, license and notices. Set `WindowsSdkDir` to the SDK root for a nondefault installation.

After packaging, run `dotnet run --project .\tests\Soritgil.Tests.csproj -c Release -- --test-packages`. The [package test](tests/RuntimeIsolation.cs) launches both executables with an isolated .NET search path. Lite should detect the missing runtime and Standalone should start.

The [app mark](src/SoritgilMark.xaml) is a WPF vector. Run `.\tools\Build-Icon.ps1` after editing it to regenerate the executable icon and [PNG](docs/soritgil.png).
