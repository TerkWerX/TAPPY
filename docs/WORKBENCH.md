# Steam MIDI and control surface rehearsal

Open **Offline designer → Joyride • controller lab and templates**. Rehearsal shows control changes and mapping decisions without sending keys, vibration, MIDI or OSC. Windows and other applications can still receive physical input. See the [master checklist](TAPPY_MASTER_CHECKLIST.html) and [device guide](JOYRIDE.md).

## F010 • Try Steam MIDI first

1. Select **Steam Controller 2026** and leave the slot as Pilot. In **Steam MIDI**, select channel 1–16 and note velocity 1–127. Enable both grids to preview notes alongside continuous XY.
2. Click **Apply and save MIDI rehearsal map**, then **Try both pads and rear buttons**. The demo uses synthetic frames, runs without a controller and finishes with all buttons released. The trace shows the last 20 messages. A saved map must be applied again when reopening the lab.
3. On **Rehearse**, apply an empty frame first. Then enter **L4 R5 LeftTouch LeftPadX=0 LeftPadY=0 RightTouch RightPadX=1000 RightPadY=1000**. Move LeftPadX to 1000, then remove LeftTouch. Check that the other pad remains held. Apply an empty frame for release. Return to **Steam MIDI** for the message history.
4. Test triggers, sticks and motion with **Grip Pitch=800 Yaw=200 Roll=500 LT=850 RT=900 LeftX=600 RightY=200**. Grip gates motion. Send complete frames. Omitted inputs are released or absent.
5. Emergency stop clears voices, drops monitor attachments and disables the applied map. Reapply deliberately before another session. A button already down at baseline must be released first.

| Logical input | Suggested mapping |
| --- | --- |
| Face, shoulder, rear, menu, grip, click, touch and hat controls | Individual notes starting at 36 |
| Left and right sticks | CC 16–19 |
| LT and RT | CC 20–21 |
| Shared pad XY for older rehearsal layouts | CC 22–23 |
| Left and right independent pad XY | CC 24–27 |
| Pitch, yaw and roll | CC 28–30 |
| Optional left and right pressure | CC 31–32 |
| Left and right 4×4 note grids | Notes 72–87 and 88–103 |

Edit the assignment list with one entry per control. For example, **L4=N36 R5=C20 LeftPadX=C16 LeftPadY=C17** replaces the full list with four assignments. Digital controls accept notes or momentary CCs. Axes use CCs. Choose distinct numbers within each type. CC 120–127 are excluded. Grid cells run left to right in increasing Y. Disable grid notes for XY-only performance and remove touch note entries as desired. Reassign CCs to match the destination instrument.

The rehearsal log remains silent. Use [Steam USB](STEAM_USB.md) separately for wired input and opt-in MIDI. Physical control identities remain provisional.

## Phases 25–30 • Build a surface

- Use unique slot names. **Devices** supports opt-in Windows joystick monitoring. Changed capabilities stop the monitor. Two identical units may be indistinguishable. Rediscover after reconnect. A 30-second hold is a warning, including for intentional latching switches.
- In the designer, add a layout or select a compatible bank and explicitly link it. Export **Joyride slot banks** to retain slot and layout associations. A bundle includes private actions. Only import trusted files. Calibration, action libraries and surface rules are separate. Studio saves retain one previous version and preserve malformed originals on replacement. A missing or malformed current file can load from the previous version.
- On **Axes**, enter low, center, high, dead-zone percent, curve percent, response percent, inversion and anti-dead-zone percent. The graph shows the static response. Use **BrakeR-BrakeL** to combine pedals, **ThrottleL+ThrottleR** to average levers or **StickX+** and **StickX-** for separate halves. Configure that expression under **Actions**.
- In **Actions**, set zones such as **0-99=Idle 900-1000=Boost**. Use **Pilot.Zone_BoostEnterUp=Start** or **Pilot.Zone_BoostExitDown=Stop**. Reported transitions depend on sampled positions. Zone ranges cannot overlap.
- Load the designer macro library before opening the lab. Use **Pilot.A=Play Feet.BrakeRHigh+Pilot.A=Record Pilot.B>Pilot.X=Save Pilot.Y=Next@250**. Leaders expire after 500 ms. Repeat intervals are 50–5000 ms and require subsequent frames. Multiple qualifying modifiers suppress the action and show a conflict. External holds such as **Keys.Shift Midi.Pad1** are simulated. Action names are case sensitive.
- Apply rules and baseline each slot. Save under an application process name without its extension. Foreground selection is optional during monitoring. Excluded or unknown contexts with no fallback clear the rules. A Desktop preset supplies the fallback. Manual override disables following. Exported surface files contain rules, bands and an axis expression. Compare before importing. Undo and redo cover applied rules.

## Phases 31–36 • Inspect, record and verify

- **Monitor** shows calibrated axes and buttons. Drag tiles to reorder, save the order per layout, filter to configured controls or open a reference image for the session.
- **Axes** previews OSC and MIDI, including 14-bit pairs for CC 0–31 and learning from a typed CC sample. The scheduler adapter requires periodic Flush calls for trailing values. Live routing and feedback need destination testing.
- **Actions** can check missing links, save a local report and browse the palette with Hat0 and Hat4. Button1 or A previews the selection. Tappy Doctor also runs a simulated Joyride check in isolation.
- **Recording** stores normalized inputs and slot names, including simulated data. Start with neutral frames. Clear a slot to insert a disconnect. Save before closing. Files are limited to 8 MiB, 10,000 frames and one hour. Replay detaches monitoring and uses current calibration and rules, with 0.25×–4× pacing. It cannot reconstruct transitions missed between polls.
- The readiness check uses isolated data. Native polling, physical disconnects, UI scaling, focus changes and latency still require an attended session. The initial 50 ms polling interval is intended for rehearsal and can miss quick taps.
