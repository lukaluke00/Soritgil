Soritgil v0.9.1  |  Windows 11 x64
Switch outputs and microphones with a shortcut or the tray menu. For
example, send game audio to your headset's Game output, calls to Chat and
your voice through a separate USB microphone.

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

  Get-FileHash -Algorithm SHA256 -Path .\Soritgil-0.9.1-win-x64-*.zip

Compare the hash with the entry for the same filename in SHA256SUMS.txt
from a trusted source. If they differ or you can't verify the source,
don't run the app.

1. Extract all files to a folder you plan to keep. Run Soritgil.exe and
   leave its filename unchanged.
2. Select "Choose devices" and check up to nine outputs in your preferred
   order. To start without an output, select "Add profile", enter a name,
   choose a microphone and select "Apply".
3. Select "Save to tray" to enable shortcuts and keep your current outputs
   and microphones. Clicking a device or profile name switches immediately.

Switch outputs

  Ctrl + Alt + 1–9   Switch to the assigned output
  Ctrl + Alt + 0     Cycle through connected favorites

With no favorite outputs, Soritgil skips registration of output and output
cycle shortcuts. You can still use microphone profiles and restore shortcuts.

Hover over the tray icon to see your Windows outputs and microphones,
the next output and the next profile. Settings also shows your default and
communications microphones. If both use the same device, it appears on one
line. Individual apps may use different devices.
Left- or right-click for the menu. Check the hidden icons on the taskbar if
you can't see Soritgil. Launching the app again also opens settings.

Calls stay on the current communications output by default. Turn on
"Also switch the communications output" to move calls when you pick or cycle
through individual devices. Apps with their own output settings keep them.

Restore previous audio settings

Preview the devices and playback volume you'll return to in settings or
the tray menu. Choose "Restore previous audio settings" after changing
outputs and microphones, or "Restore previous microphones" after changing
only microphones. The same button restores outputs or playback volume
when you change those alone. Switching with a shortcut closes the open
tray menu. Reopen it to check the new restore target.

Soritgil remembers one change in memory, clears it on exit and writes no
history log. If you adjust volume or mute after running a profile, restore
preserves those changes.

If Windows or another app changed a required default or a required device
disconnected, Soritgil leaves your current settings in place.

When restore is unavailable, settings and the tray menu explain why. In
settings, press Tab to focus the explanation. If Soritgil temporarily
cannot read devices when you open the tray menu, it keeps your restore
history. Retry once the devices and volume are readable again.

If Soritgil temporarily loses access to device information during a
microphone switch, it retries recovery. If it cannot verify the result,
check your outputs and microphones in Windows Settings under System > Sound
before starting a call.

The restore shortcut starts unassigned. Select "No shortcut" next to the
restore button in settings, enable "Assign a shortcut", choose a combination
and save. "Edit modifiers" leaves restore, direct profile and profile cycle
shortcuts unchanged.

Audio profiles

1. Select "Add profile" and enter a unique name.
2. Choose at least one device to change. You can set playback output,
   communications output, default microphone and communications microphone
   separately. A playback device is selected if available. To switch only
   microphones, select "Keep current" for both outputs.
3. Optionally select "Assign a shortcut". Select "Apply", then "Save to tray"
   to use the profile from the tray menu or with its shortcut.

• For separate Game and Chat outputs, choose Game for playback and Chat for
  communications. If Windows device names identify exactly one matching
  pair ending in " - Game" and " - Chat", select the suggestion to fill in
  both outputs. Microphones stay unchanged.
• "Same as playback" and "Same as default microphone" follow the default
  when you run the profile, including a new default set by that profile.
  Picking a default microphone for the first time selects "Same as default
  microphone". Clear the checkbox to keep the current communications
  microphone or choose another one.
• "Add from current outputs" copies the playback and communications outputs.
  Both must be connected, and Windows must use the same device for console
  and multimedia playback.
• Select "Include current microphones" in that editor to copy the default
  and communications microphones separately, even if both use the same
  device. This option starts off. If Soritgil cannot read the microphones
  or the default and multimedia inputs differ, the editor explains why it
  copied only the outputs.

Profiles use their own choices regardless of "Also switch the communications
output". Soritgil never records audio or changes microphone volume or mute.
Output-only profiles still work if Soritgil cannot read the microphone list.
If a required device disconnects, Soritgil skips the entire profile.
Reconnect the device or select "Edit" to choose another one.

Click a profile name in settings to run it immediately. This also applies to
unsaved profiles in the "Tray menu" preview. To delete a profile, click the
trash icon and confirm.

Check "Next profile" in settings or the tray menu to preview the next
profile and device changes. In the Compact layout, hover over the button
for details. Select it to cycle through available profiles in list order.
When there is no next profile, the button is disabled and the app explains why.
If the preview changes before you click, check the new preview and try again.
This also applies when a different device has the same name. If Soritgil
cannot read a volume needed to choose the next profile, cycling stops.
Try again once the volume is available.

The shortcut starts unassigned. In settings, select
"No shortcut" next to "Next profile", enable "Assign a shortcut", choose a
combination and save. Deleting the last profile and saving releases the
cycle shortcut in Windows. Saving a new profile registers the same key again.

Playback volume

Select a specific playback device to enable "Playback volume".
Devices can round the requested level. Soritgil considers the level reached
if it is within half a percentage point of the requested value.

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
and down buttons. Favorites and profiles each cycle in their own list order.
Shortcuts stay with their devices and profiles. "Save to tray" keeps your
changes. "Cancel" discards unsaved edits, including reordering and deletions.
Output, microphone and volume changes you already applied stay in effect.

Switch notifications show the playback and communications outputs that
Windows confirmed. Profiles with microphone settings also show the default
and communications microphones. If a switch fails, the message explains
why and reports the outcome of any recovery attempt. Choose 1.1, 2.5
(default) or 5 seconds, or turn notifications off. With notifications on,
errors stay visible for at least 3.5 seconds.

Choose Korean or English at the top of the window.

Name microphones and replace disconnected devices

Open "Manage devices" and use "Microphone aliases" to give each microphone
a short name. Numbers distinguish microphones with identical names. For
outputs, select "Alias" next to the device in settings. Aliases are local to
Soritgil. Clear a field to restore the original label. Select "Apply", then
"Save to tray" to keep your edits.

1. In "Manage devices", choose a disconnected "Saved device", then a
   "New device" of the same type. You can replace an output with another
   output or a microphone with another microphone.
2. Review the profiles, roles, aliases and shortcuts under "Affected settings".
   Profiles that use the replacement as their playback output reset to "Keep
   current volume". Edit each profile to set a new level if needed.
3. Select "Apply", then "Save to tray". Your Windows outputs and microphones
   stay active.

Startup

Select "Startup" at the top of settings or focus it with Tab and press Enter
to jump to "Start at sign-in". It's off by default. Changing the switch shows
both the current and pending states. Turning it on and saving registers the
executable for your Windows account. Soritgil starts in the tray the next
time you sign in.

If this copy of Soritgil is registered, "Turn off startup now" removes its
entry immediately, even if a shortcut is in use. This leaves other edits
unsaved. "Cancel" keeps startup off.

Settings recovery

Both editions use %LOCALAPPDATA%\Soritgil\settings.json on this PC. It holds
output and microphone names and IDs, aliases, shortcuts and profiles.
Saving over a valid file backs it up to settings.json.bak.

If the file is damaged, choose "Load backup" to review a valid backup when
available, or "Start fresh". Files stay unchanged until you select
"Save to tray". That save keeps the existing backup and sets aside the file
as settings.json.corrupt-<GUID>. If Soritgil disables saving because it can't
open a file, check permissions or close other apps using it, then select
"Retry reading".

Update, roll back or remove

• To update, choose "Exit" in the tray menu. Back up the entire app folder,
  including its licenses, and settings.json. Extract the ZIP into the app
  folder, replacing the old files. If you use "Start at sign-in" and move
  the app, run it from its new location and save your settings again.
• Before rolling back or removing the app, disable startup and choose
  "Exit" in the tray menu.
• To roll back, keep a separate copy of your current settings.json to
  preserve your profiles. Restore the entire app folder and settings file
  from the backup you made before updating.
• To remove the app, delete its extracted files. To clear your preferences,
  also delete settings.json, its backup and any damaged copies. Windows
  keeps the last selected outputs and microphones.

Troubleshooting

If a shortcut is in use at startup, Soritgil opens settings and lists
"Unavailable shortcuts". Other shortcuts work immediately. Free the
combination in the other app, then select "Retry shortcuts" to try the saved
combinations again. If the conflict persists, choose another shortcut and save.

If a device appears disconnected after a driver change, select a replacement
in "Manage devices". If switching fails after a Windows update, check your
outputs and microphones in Windows Settings under System > Sound.

When reporting a problem, include the app version and edition, Windows
version, steps to reproduce and error message. Leave out settings files.
Hide device names and IDs, aliases, profile names and personal paths.
