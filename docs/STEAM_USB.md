# Steam USB • phases 37–42

The main window’s Steam USB command is separate from Offline designer → Steam MIDI. Opening it does not arm output. It accepts one wired Steam Controller, USB 28DE/1302, collection 03, usage FF00/0001. It excludes the puck, mouse and keyboard collections. Windows and Steam may still respond to controls.

## First hands-on check

1. Open **Steam USB → Scan USB and MIDI**. Choose **Monitor USB • no MIDI output**. No MIDI port is needed. Keep the sticks centered through the first 250 states.
2. Press and release each button, including shoulders, trigger clicks, D-pad, View, Menu, Steam, Quick, sticks, rear buttons and both pads. Test touches separately. The cycle list requires both edges after baseline without a packet gap. Verify each label against the physical control.
3. Sweep sticks and triggers, slide on both pads individually and together, then vary contact force. Grip flags are experimental. Gyro mapping is continuous when selected. Verify orientation and signs.
4. Save the range and button report. Readings use 0–1000 before calibration. In Offline designer → Joyride choose Steam Controller 2026 with slot Pilot, then use Axes to save corrections. The next wired session loads them.
5. Test unplug during monitoring before trying a live route. Reconnect manually. Timeout or sequence loss while live stops the session.

## MIDI routing

Tappy uses an existing Windows MIDI output. It does not install a driver or create a virtual port. [Microsoft Windows MIDI Loopback Setup](https://microsoft.github.io/MIDI/tools/midiloopbacksetup/) describes creating a pair. Name the sending endpoint **Tappy** or **Tappy DAW**, select the opposite endpoint as a MIDI input in the DAW and avoid return routing. Verify the actual endpoint. A name alone cannot prove loopback identity. Use a dedicated port because cleanup resets the output.

- In [Steam MIDI rehearsal](WORKBENCH.md), save the desired map, channel and velocity. Restart the USB session after edits. Older maps may omit LeftTriggerClick and RightTriggerClick. Preserve custom assignments before restoring defaults.
- Scale modes use just the two 4×4 grids for 32 consecutive scale degrees starting at the selected note. The left grid comes first. Contact velocity uses the level at cell entry and falls back to configured velocity when no contact level is available.
- **Start live MIDI** requires a unique destination, explicit confirmation and 32 centered states. Press and release A when prompted. Identification does not play a note. The USB session controls its own output independently of other tabs. Use Stop USB, Pause/Break or emergency stop. Check for held notes after disconnect, lock and sleep.

## Verification

The local candidate in artifacts/SteamUSB-20261227 passed five readiness checks with zero injected input. The final idle run processed 1,024 reports in 4,112 ms, including 1,023 state reports and one other report. No gaps, duplicate sequences or preview events were observed. Left X ranged 506–508, left Y 507–510, right X 503–507 and right Y 504–507. Both triggers were zero. The sequence counter wraps at 256.

For a read-only repeat, use tools/Test-SteamUsb.ps1 with -BuildDirectory pointing to the Windows build folder containing Tappy.Core.dll and Tappy.Windows.dll. The single-file release folder is not a DLL build folder.

The decoder follows the [SDL Triton implementation](https://github.com/libsdl-org/SDL/blob/main/src/joystick/hidapi/SDL_hidapi_steam_triton.c) and the [community protocol table](https://github.com/tkubicz/steam-controller-bridge/blob/main/docs/STEAM_CONTROLLER_PROTOCOL.md). Direct USB 0x42 reports were observed locally. The last eight bytes are unused. Physical controls, performance timing, virtual-port routing, DAW cleanup and wireless operation remain unverified.
