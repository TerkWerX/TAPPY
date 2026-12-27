# Joyride in Tappy

See [Steam MIDI and control surfaces](WORKBENCH.md) for phases 25–36, including input tapes and layout-linked bank bundles.

Open **Offline designer → Joyride • controller lab and templates**. The designer enters Rehearsal. The offline designer never sends actions, MIDI, OSC or vibration. Other apps can still respond to physical input.

## Rehearse without hardware

1. Choose Steam Controller 2026 and keep the Pilot slot. Add it to the designer. Close the lab, edit a binding in the designer and reopen the lab under the same slot and layout. Export the bank before leaving the designer to keep edits.
2. Apply an empty frame to establish neutral. Apply \`A Grip Pitch=950 LeftTouch PadX=1000 PadY=500\`. Look for A, PitchHigh and Sector0. Select Pitch to see its value and packet preview. Apply an empty frame for releases. Frames replace all inputs for that slot.
3. Try HOTAS with \`ThrottleL=950 ThrottleR=100 Button42\`, then Rudder pedals with \`BrakeL=1000 BrakeR=500 Rudder=500\`. Each slot and layout pair retains independent state until cleared or the lab closes. The explicitly linked slot bank feeds an isolated Tappy mapping engine in Rehearsal mode. The trace shows its disposition alongside stored steps. No live macro runs. Use different slot names for different banks.
4. For each axis enter minimum, center, maximum, dead zone percent, curve percent, response percent inversion and anti-dead-zone percent. The default range is 0–1000. Use a midpoint and zero dead zone for a continuous lever. High and low switch on at 75% from center and release below 60%. Sector zero points toward positive X. Feedback above zero previews a 60 ms pulse with at least 150 ms between pulses.
5. The routing field takes MIDI channel 1–16, controller 0–127, OSC address and feedback percent. MIDI spans 0–127 and OSC spans 0–1. Calibration and assignments are saved separately under LocalAppData/Tappy/Studio. Attachment and routing previews last only for the dialog.

## Replay a complete report

Choose Steam Controller 2026 and an unused slot. Paste this **synthetic example** in the layout field. It illustrates the lab format only. No Valve protocol is assumed.

\`\`\`json
{"Device":"fixture","Length":3,"ReportId":7,"Fields":[{"Control":"L4","Offset":8,"Bits":1},{"Control":"Yaw","Offset":9,"Bits":12,"Min":-2048,"Max":2047},{"Control":"Grip","Offset":21,"Bits":1}]}
\`\`\`

Use source identifier \`fixture\`. Replay \`070000\` for neutral, \`07FF2F\` for L4 plus grip and maximum yaw, then \`070000\` for releases. Each frame replaces the previous state. Changing source type or layout starts a fresh baseline. Detach monitoring before replay. The source label checks consistency only and cannot authenticate hardware.

Offsets count from bit zero of the first byte, least significant bit first. Use a null ReportId for unnumbered reports. Digital fields take one bit. Analog fields accept up to 32 bits, signed when Min is negative. Supply the logical range. Only complete frames are supported. For independent pad rehearsal try \`LeftTouch RightTouch LeftPadX=1000 LeftPadY=500 RightPadX=0 RightPadY=500\` and look for LeftSector0 and RightSector4.

## Integration boundaries

- M018 and M019 require matching real descriptors, interface identifiers and paired reports. Verify neutral, individual edges and releases before binding a layout to physical input.
- M022 has per-slot timed pulse handling. A failed stop blocks further pulses until cleanup succeeds. The lab uses no hardware port.
- M027 uses disposable virtual sessions. Confirm physical activation, routing and disconnect handling before enabling live macros.
- M028 previews named MIDI and loopback OSC plans. Its scheduler adapter was tested with a recording output only. Validate exact endpoint selection, cancellation and loss before enabling delivery. The adapter retains the last pending sample for a host Flush call after the 50 ms window. Stopping cancels pending data.

## Attended qualification

- Discover Windows joystick slots and take a single reading with controls at rest. Repeat with one control moved. Discovery and single reads stop monitoring. WinMM supports up to six axes, 32 buttons and one hat here. Hat0 is north, followed clockwise by diagonals and cardinal directions. Larger layouts are available in simulation.
- Select the intended layout and slot. Enter assignments such as \`X=StickX Y=StickY Z=ThrottleL R=ThrottleR Button1=Button1\` for HOTAS. Save, then monitor. Only mapped inputs are used. Attach another device under a distinct slot. Stop monitoring before changing assignments. Slot numbers can change on reconnect. Rediscover and check identities every time.
- Check held switches on startup, extremes, independent toe brakes, both throttles, trim, diagonals, short taps and unplug with held controls. A failed read detaches all monitors. Record device model, connection, visible controls, missing events, CPU and latency. UI polling at 50 ms can miss short events.
- See [Steam USB](STEAM_USB.md) for direct wired monitoring, the separate opt-in live MIDI route and outstanding device checks.
