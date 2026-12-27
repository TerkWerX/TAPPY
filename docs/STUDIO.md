# Tappy Studio guide

Open **Studio tools** for searchable help, scenes, startup preferences, the rollover overlay, group arrangement and offline hardware preparation. Use **Bank tools** for templates and bank history. Use the **assignment editor** for macros and endpoint presets.

## Offline designer

Open **Offline designer** to put the workspace into Rehearsal. Add a virtual Fire, APC MINI, G13 or Targus, or open trusted bank exports and saved profiles. A profile contributes one slot per bank. Search by control ID, key combination, MIDI message or step type. A virtual slot is an editing surface and has no physical output connection.

1. Select an entry and use **Build replacement sequence offline** to create a new assignment. This replaces the previous action. The offline editor does not enumerate MIDI ports. Check the actual destination before enabling output.
2. Choose **Open interactive virtual pad** and click a control to hold it. Click again to release. You can hold a control on one slot, switch slots and press another. Advance the virtual clock manually. Reset clears all simulated state. The held condition gates the next simulated press.
3. Use the step walkthrough to inspect the stored action, optionally pausing before a step number. Next stored step advances manually. The virtual timeline projects one sequence pass on release. It omits scene resolution, live gesture recognition, OS scheduling and physical output.
4. Remember named assignments and explicitly save or load the local macro library. The file includes private macro data. Linked tiles update only when you refresh draft links. Export makes independent copies. Application suggestions search the local command catalog.
5. Review the bank and compare it with a confirmed device in Rehearsal. Export each changed bank to a new .tappy-bank.json file. Apply with Bank tools after verifying the matching IDs. Exported banks can contain commands and private text.
6. Save a plain text reference or printable local HTML map. The latter includes a schematic when all controls have coordinates, plus a full row listing. Browser scaling, irregular tile sizes and hardware alignment require visual checking.

## Studio controls and recovery

- **Focus protection** checks the foreground window during new sequences and aborts subsequent steps when a change is detected. It does not lock focus, protect ordinary pass-through input or stop an already launched program.
- **Retrigger** applies across tabs. Allow preserves existing overlap behavior. Ignore suppresses overlap, Restart cancels the previous standalone worker, and QueueOne admits a single pending sequence. Held and paired actions use the conservative ignore behavior when overlap is restricted.
- Set a per-tab hold timeout in seconds. Zero disables it. A prolonged tracked press, including a toggle, can return the tab to Rehearsal. A held-control condition applies to the current bank and selected assignment for this confirmation. Check it in Rehearsal. Reconfirmation clears conditions.
- Rehearsal preview distinguishes the last resolved press from the manual bank. Studio tools can show a reference map while an unassigned tile is held in Rehearsal. Physical pass-through still applies. Avoid private labels on a shared display.
- Workspace presets capture bank IDs and aliases from confirmed devices. Recall checks identities, switches to Rehearsal, and attempts rollback on failure. Recall can synchronize device indicators. If interrupted, inspect each tab before rearming. An emergency stop takes priority over rollback.
- When importing a bank or restoring a slot file, review active mappings privately. Unchecked program, PowerShell, MIDI and OSC mappings are imported disabled. Review all keyboard and text actions independently.

## MIDI pickup

Use a single run-once CC press with no release sequence. Select pickup and enter the stored destination value. Map both directions of the absolute CC to the same destination and value. Output waits until the raw input meets or crosses that value. A bank change or rearming resets pickup. This uses a configured value without querying a DAW. In the trigger simulator, try pickup 64,20,60,67,80 without transmitting.

## Macros

- **Edit release** switches to the other sequence. Save from either side. A release sequence runs once. Time added steps measures the time between editor additions and inserts delays, up to ten minutes per interval and 500 steps per side.
- Text variables use one name=value per line. Preview inserts fixed text. Enable dynamic text to resolve {control} and {layer} from the press context on both sides. Existing plain text stays literal. Variables never expand into commands or program arguments.
- Left drag inserts down, relative movement and up. Test in Rehearsal before trying a disposable target.
- The capture checkbox applies to the next mapped PowerShell invocation across tabs. The host runs under the current user. Output and errors may contain private information. Up to 4,096 characters per stream stay in memory until viewed, replaced or the app exits. Mapped PowerShell steps now wait within the sequence time budget of 30 seconds per pass. Cancellation requests termination of the launched process tree. It cannot undo work already performed.

## Application scenes

Confirm a controller and choose a trusted bank. Type a process name without .exe or explicitly request one local list. Shortcut labels may differ from process names. Matching uses a process name only. Review every command in the selected bank before enabling output. No process list is saved.

Activate one or more rules for the current session. A matching rule overrides the normal bank on input. A held assignment keeps its release action even if focus changes. Tappy cannot keep the target window in focus. Review mappings in the chosen bank as the normal bank selector continues to show the manual selection. Saving a draft stores the rule locally for a stable device. Loading a draft leaves it inactive until you add the rule. Reconfirming clears active rules.

## MIDI and OSC

Choose **Presets and simulated send** for a named local preset. Set variables under Text + delay, then preview and insert them into the editor fields before saving. Simulate uses the MIDI parser or OSC packet encoder without transmitting. MIDI sample scaling clips to the endpoint range and supports reversed endpoints. Studio tools can preview calibrated CC values on the active tab without output. Continuous mapping and endpoint acceptance remain open.

## Diagnostics and layout

The live rollover overlay samples the active tab at 10 Hz, shows up to 32 labels and resets its peak on request. Very short presses can be missed. Unlock the layout and group-select tiles before arranging a row or column. Start minimized applies when launching Tappy. Use **Manage launch at Windows sign-in** to create or remove a per-user Startup shortcut. The confirmation shows the executable path. Keep the executable in place. Tappy checks a saved receipt before removal and leaves conflicting or edited shortcuts alone. If an installation moves, review its shortcut manually. The workspace snapshot includes the receipt. It does not include the Windows shortcut.

### Trigger simulator

Use **Simulate joystick, MIDI clock and SysEx** in Studio tools. Enter one stream per line. For example, the following lines show a return to center, two clock ticks between Start and Stop, and a noncommercial SysEx frame.

~~~text
axis -100,100,0,75,60,0,-90,0
FA F8 F8 FC
F0 7D 01 F7
~~~

An axis line begins with minimum and maximum, then samples. Reversing the endpoints reverses direction. The simulator uses separate press and neutral thresholds to avoid chatter. A quarter note is 24 clock ticks. Clock transport and SysEx validation run locally without a device or transmission.

## Hardware preparation

The filter remains pass-through. A missing or invalid primary, failed acknowledgement or interrupted initialization must prevent arming. The protected primary must acknowledge pass-through first. Retain Pause/Break and tray recovery. Do not attempt driver trials from a remote session.

The simulated HID learner compares two equal-length hex reports with the same leading report ID and up to 64 data bytes. Changed bits are candidates only. An isolated test provider checks session identity, suppresses repeats and emits cleanup releases on disconnect. No physical provider is activated.

A label pack is a ZIP up to 128 KiB containing controller.json (Version 1, Model, Labels) and signature.bin. Verify the exact JSON bytes using RSA-PSS with SHA-256 via .NET against the bundled publisher list. The catalog rechecks signatures and previews the labels in a generic grid. The shipped list is empty. No production pack can currently be accepted.

## Bank editing

Group-select assignable tiles, choose the destination and preview an application template. The first catalog shortcuts are paired with selected tiles in controller order. Read the change list for skipped controls. Check duplicates for equal enabled actions. Shared actions can be intentional. History covers successful bank changes in the open window, up to 20 edits and a bounded total size. Undo and redo require the original destination and unchanged device, layout and bank state. Closing the window discards edit history.

## Workspace recovery

Exit Tappy including the tray before either operation. The snapshot contains private data including profiles, commands, presets, history and device settings. Use a new local snapshot directory outside the workspace. Keep it private. Restore only trusted snapshots. Hashes catch changes but cannot identify the author.

Run from the checkout in PowerShell 7. The second command is for recovery only.

~~~powershell
pwsh -File tools/Workspace.ps1 Backup F:\TappyBackups\my-workspace
pwsh -File tools/Workspace.ps1 Restore F:\TappyBackups\my-workspace
~~~

Restore stages and checks every file, retains the previous workspace in an adjacent uniquely named folder and switches directories with Tappy closed. Reopen in Rehearsal and review every tab. The test script uses temporary synthetic data only.
