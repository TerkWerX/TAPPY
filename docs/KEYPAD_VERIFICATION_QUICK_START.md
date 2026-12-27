# One-keypad verification — prepared, not started

This is a local operator kit, not an installer, driver, public release or a repeat
of the completed G13 tests. Use one Targus PAUK10U with a separate typing keyboard
and mouse. The app, output witness and descriptor probe share one clean source
checkpoint recorded in `bundle-manifest.json`. App/probe/witness are self-contained:
no SDK or source checkout is needed on TESTBED. The launcher requires PowerShell
7.2 or later (`pwsh`), not the legacy Windows PowerShell console. No execution-policy
bypass is provided. If Windows blocks the
unsigned software/scripts, stop and report it; do not disable protection.

## Before visiting TESTBED

The developer prepares this kit from a clean checkout with
`tools/New-KeypadVerificationBundle.ps1`, pointing it at that revision's audited
portable package. Building it runs only diagnostic `--help` and file-integrity
checks. It does not start normal Tappy, enumerate hardware, arm capture, connect
to TESTBED, change mappings, or install a driver.

The copied `Tappy.slnx` is the existing witness's evidence-directory anchor, not
a buildable source checkout. Evidence stays under this kit's `artifacts` folder;
no hard-coded `C:\TAPPY` path or writes into another checkout are required.

## On TESTBED later — one check at a time

1. Copy the complete kit to a new local folder only when ready. Keep old builds and
   evidence. Open PowerShell in this kit folder. Verify without starting anything:

   ```powershell
   pwsh -NoProfile -File .\Run-KeypadCheck.ps1
   ```

   Hashes detect accidental changes; they are not a publisher signature. Do not
   edit static kit files after verification. Store notes only under `artifacts`.
2. Preserve existing Tappy profiles and the original assignment on the test key.
   Close older Tappy instances through their tray **Exit** command; open this kit's
   `app\Tappy.exe` manually. Do not run two copies. Initially keep Rehearsal ON.
3. Identify/confirm the intended Targus and keep the primary keyboard unselected.
   If needed, run `probe\Tappy.DeviceProbe.exe --json` explicitly for descriptor
   identity (no key capture). Match the actual pad, not another identical unit.
4. With Num Lock ON, map the numeric **1** tile to **F24 — hold until release**.
   Save after preserving the original mapping. This is not the navigation/End
   bank, a tap action, a sequence, or the device-local 000 key.
5. Run the following checks individually, only when prompted to proceed. Each
   command verifies the kit, requires typing **READY**, then arms for at most five
   minutes. The launcher checks that exactly this kit's app is running; it cannot
   inspect your selected controller or Rehearsal checkbox for you.

| Check | Rehearsal | Command / action |
|---|---|---|
| Suppression (T05) | ON | `pwsh -NoProfile -File .\Run-KeypadCheck.ps1 -Scenario rehearsal -Arm`; press/release keypad 1 once |
| Normal hold/repeat (T06) | OFF | `pwsh -NoProfile -File .\Run-KeypadCheck.ps1 -Scenario basic -Arm`; hold 1 through repeat, then release when prompted |
| Global emergency stop (T09) | OFF | `pwsh -NoProfile -File .\Run-KeypadCheck.ps1 -Scenario emergency-stop -Arm`; hold 1 through repeat, invoke **Pause/Break** on the primary keyboard before releasing 1 |
| Held-unplug (T10) | OFF | `pwsh -NoProfile -File .\Run-KeypadCheck.ps1 -Scenario held-unplug -Arm`; wait for the unplug prompt, unplug the pad while holding 1, and keep it held until the result |

The current emergency shortcut is **Pause/Break** (press Pause alone, without Ctrl, Shift, Alt or Fn).
Older frozen kits retain their original shortcut; do not pair a new launcher
with an older app or modify a frozen kit. Use the complete matching updated kit.
Another application can reserve the shortcut; if Tappy reports registration
failure, stop and review it. Mouse and tray Emergency stop remain available.

First confirm neutral input, including End. Stop if any key remains down.
Before the first held-output emergency test on a new setup, check the shortcut
with **both pads in Rehearsal, all keys released, and a blank Notepad window
focused on TESTBED**. Press it on TESTBED's typing keyboard without holding a
controller key. Remote access must remain connected, Notepad must keep focus,
and Tappy must disarm (inspect it with the mouse only after checking focus).
Record that observation separately, then deliberately re-identify the stopped
pad before an output witness. A registration warning, disconnection or focus
change blocks the held-output test. Do not retry the old Ctrl+Alt+Esc chord:
it conflicts with Chrome Remote Desktop's disconnect shortcut.

Keep the witness console focused and do not type unrelated input. Ctrl+C aborts
the witness but does **not** release Tappy-owned output. Use Tappy's emergency
key or mouse/tray Emergency stop for stuck output. Restore Rehearsal ON after
each check. A failed/aborted check stays failed/aborted; stop for review.

## What gets saved, and what still needs you

Every armed launcher creates a unique
`artifacts/operator-runs/<id>/launch-result.json` containing the exit code,
checkpoint, app/tool/manifest hashes and links/hashes for the new aggregate witness
report. It records an incomplete start before capture, so a closed/crashed console
is not mistaken for success. The window also waits after completion; you do not
need to remember an exit code. Raw reports remain in
`artifacts/hil/<id>/output-witness.tappy-hil.json`. There is no general-key log or
console transcript. Do not run concurrent witnesses.

The launcher validates a matching report and all required assertions; it cannot
prove device attribution, that USB was physically removed, emergency-key
ordering, UI appearance, or profile restoration. Copy `RECORD_TEMPLATE.md` into
an `artifacts` subfolder and record those observations. Do not edit the template
into a pass or paste macro bodies/raw device paths.

The remaining visual/manual checklist is in `OPERATOR_RUN.md` (in source:
`FIRST_MILESTONE_OPERATOR_RUN.md`): deliberate identification and other-device
rejection, physical make/break and simultaneous input, honest pass-through, saved
profile reload, mouse/tray escape, same-pad reconnect in Rehearsal, Emergency-stop
revocation, and final released state/privacy closeout. These are specific
keyboard-path checks, not a request to retest every controller or redo G13.

After held-unplug, confirm the disconnected pad's tab/photo/grid disappear. Replug
the same pad; its saved layout may return after neutral input, but macro output
must remain in Rehearsal. Emergency stop must prevent automatic reactivation until
deliberate identification. Preserve all other assignments and leave Rehearsal ON
at closeout. Physical results remain pending until an attended run actually occurs.
