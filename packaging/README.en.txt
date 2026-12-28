Soritgil v0.6.0  |  Windows 11 x64
Switch outputs with a shortcut or the tray menu. Save your playback and
call devices in an audio profile to switch both in one step.

Soritgil Personal Use License 1.0
Only personal, non-commercial use is free. Business use, organizational use
and redistribution require the copyright holder's prior written permission.
See section 2 of LICENSE.txt for permission requests and sections 5–7 for
warranties, liability and termination. Read LICENSE.txt and the applicable
terms in the licenses folder. Install or use the app only if you agree.

Get started

  *-standalone.zip   Includes .NET. Choose this edition if you're unsure.
  *-lite.zip         Requires the .NET 10 Desktop Runtime x64 on your PC.

This version is unsigned. Windows may show a warning or block the app.
Open PowerShell in the folder containing the ZIP and run

  Get-FileHash -Algorithm SHA256 -Path .\Soritgil-0.6.0-win-x64-*.zip

Compare the hash with the entry for the same filename in SHA256SUMS.txt
from a trusted source. If they differ or you can't verify the source,
don't run the app.

1. Extract all files to a folder you plan to keep. Run Soritgil.exe and
   leave its filename unchanged.
2. Select "Choose devices" and check 1 to 9 outputs in your preferred order.
3. Select "Save to tray" to enable shortcuts and keep your current output.
   Clicking a device name in settings switches immediately.

Switch outputs

  Ctrl + Alt + 1–9   Switch to the assigned output
  Ctrl + Alt + 0     Cycle through connected favorites

Hover over the tray icon to see the current output, calls and next output.
Left- or right-click for the menu. Check the hidden icons on the taskbar if
you can't see Soritgil. Launching the app again also opens settings.

Calls stay on the current communications output by default. Turn on
"Also switch the communications output" to move calls when you pick or cycle
through individual devices. Apps with their own output settings keep them.

Restore previous outputs

In the tray menu or settings, preview your previous playback and calls
devices by name or alias. If a profile changed the volume, the preview also
shows which device and level will be restored.

Choose "Restore previous outputs" to undo the last actual change once.
If only the volume changed, choose "Restore previous volume". Soritgil
keeps one entry in memory, clears it on exit and writes no history log.
If you adjust volume or mute after running a profile, restore preserves
those changes.

If another app or Windows changed the defaults, or a required device is
disconnected, Soritgil leaves the current outputs in place.

The restore shortcut is off by default. To set one, select "No shortcut"
next to "Restore previous outputs" in settings, enable "Assign a shortcut",
choose a combination and save. "Edit modifiers" leaves restore and profile
shortcuts unchanged.

Audio profiles

Choose "Add from current outputs" to fill in both devices, including the
specific device currently handling calls. Both must be connected and Windows
must use the same device for console and multimedia playback. Enter a name,
select "Apply" to update the draft, then "Save to tray" to save the profile.

To choose devices manually, follow these steps.

1. Select "Add profile", enter a unique name and choose any connected
   playback device, including one outside your favorites.
2. Choose a specific device for calls or "Keep current communications output"
   to leave calls on whichever device is active when you run the profile.
   Profiles use this choice regardless of "Also switch the communications
   output".
3. Optionally select "Assign a shortcut". Select "Apply", then "Save to tray"
   to use the profile from the tray menu or with its shortcut.

Click a profile name in settings to run it immediately. If a required device
disconnects, reconnect it or select "Edit" to choose another before using the
profile. To delete a profile, click the trash icon and confirm.

Playback volume

In the profile editor, choose a "Playback volume" setting.

• "Keep current volume" leaves the device’s volume unchanged. This is the
  default for v0.5 profiles and all new profiles, including those created
  with "Add from current outputs".
• "Set to this volume" raises or lowers the volume to the selected level.
• "Lower only if above this level" leaves quieter settings alone. For
  example, a target of 30% lowers 60% to 30% and leaves 20% unchanged.

Choose a level from 0 to 100%. Soritgil applies it once when you run the
profile, even if the device is already active. This changes the playback
device’s master volume for every app using it. Mute and the volume of a
separate communications device stay unchanged.

Selecting a different playback device in the editor resets the setting to
"Keep current volume". Selecting or cycling through individual devices
leaves the volume unchanged.

Settings and privacy

To reorder favorites or profiles, drag a row by its handle or use the up
and down buttons. Cycling follows the favorites order. Shortcuts stay with
their devices and profiles. "Save to tray" keeps your changes. "Cancel"
discards unsaved edits, including reordering and deletions. Output and
volume changes you already applied stay in effect.

Switch notifications show the playback and communications outputs that
Windows confirmed. If all roles use the same device, it appears once. Error
messages explain why a switch failed and report the outcome of any recovery
attempt. Choose 1.1, 2.5 (default) or 5 seconds, or turn notifications off.
With notifications on, errors stay visible for at least 3.5 seconds.

Choose Korean or English at the top of the window. To rename a device in
Soritgil, select "Alias", enter a name and select "Apply". Removing a device
from favorites keeps its alias. Clear the field and select "Apply" to remove
the alias. Select "Save to tray" to keep your edits or "Cancel" to discard them.

Both editions use %LOCALAPPDATA%\Soritgil\settings.json on this PC. It holds
device names and IDs, aliases, shortcuts and profiles. Each save replaces
the previous backup, settings.json.bak. "Start at sign-in" is off by default.
Turning it on and saving registers the executable path for your Windows account.

Update, roll back or remove

• To update, choose "Exit" in the tray menu. Back up the entire app folder,
  including its licenses, and settings.json. Extract the ZIP into the app
  folder, replacing the old files. If you use "Start at sign-in" and move
  the app, run it from its new location and save your settings again.
• Before rolling back or removing the app, turn off "Start at sign-in",
  save and choose "Exit" in the tray menu.
• To roll back, keep a separate copy of your current settings.json to
  preserve your profiles. Restore the entire app folder and settings file
  from the backup you made before updating.
• To remove the app, delete its extracted files. To clear your preferences,
  also delete settings.json and settings.json.bak. Windows keeps the last
  selected output.

Troubleshooting

If a shortcut conflicts, choose another combination and save. If a device
appears disconnected after a driver change, select it again under
"Choose devices". If switching fails after a Windows update, check your
output in Windows Settings under System > Sound.

When reporting a problem, include the app version and edition, Windows
version, steps to reproduce and error message. Leave out settings files.
Hide device IDs, aliases, profile names and user paths in screenshots and messages.
