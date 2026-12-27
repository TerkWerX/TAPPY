# Ctrl+Shift+Backspace checkpoint — September 27, 2026

## Outcome

The owner selected **Ctrl+Shift+Backspace** after Ctrl+Alt+Esc disconnected Chrome
Remote Desktop even when pressed on TESTBED's physical keyboard. Chromium's
Windows host code registers that earlier chord for disconnect; see D-046 in
[the decision record](DECISIONS.md). Tappy does not change or disable the remote
access program's escape route. The replacement avoids Esc, Alt and function keys,
but still requires runtime conflict detection and an attended check.

Candidate **`84c7e6dc3ce61344eae03110d8d64ba05f647398`** is committed locally and
verified from a fresh detached clone. The existing canonical identity supplies
the new native key/modifier values and all app shortcut text. Tests, manifest,
launcher and current runbooks match. Stop/release behavior, no-repeat handling
and mouse/tray recovery are unchanged. No driver, security-policy, Tippy,
GitHub or website change is part of this checkpoint.

The earlier kit and unsuccessful T09 reports are preserved. Exit code 5 and
duplicate F24 down are recorded as a failed check, not a successful stop. Focus
loss means the report cannot establish whether the stop callback ran or explain
the duplicate event. No witness assertion was relaxed.

## Local verification

- Fresh-checkout locked restore and Release build: zero warnings/errors.
- **966 .NET tests passed**, none failed/skipped: Core 151, Windows 280,
  App 432, Input Broker 16, G13 HIL 25, Output Witness 62.
- Seven provenance checks and twelve unarmed kit checks passed separately.
- Clean-checkout formatting passed; source remained clean.
- Published and freshly extracted app passed all four readiness checks with
  zero injected input. No ordinary UI or device-input listener was started.
- Seven build inputs and fifteen declared project locks were rehashed.
- Same-revision self-contained app, witness and probe were packaged. Tool
  `--help` passed; no capture or descriptor enumeration was armed.
- All four local launcher scenarios without `-Arm` passed without creating a
  physical-evidence directory. Kit has twelve static files plus its manifest.

## Retained artifacts

Root: `artifacts/local-checkpoint-20260927-ctrl-shift-backspace/`, containing
`source/`, `package/`, `keypad-kit/` and build logs. Six TRX reports remain in the
clone's test directories. Both readiness reports are under its
`artifacts/staging/tappy-portable-4bf026716d034c08be833839f46a5b23/`.

| Artifact | SHA-256 |
|---|---|
| Portable ZIP | `9E082E80D23E0C3BEB04E3096F2349594DF7ACEE6C4F8B30CC7F38D921229492` |
| Portable manifest | `2CBC6A223090B291BE9B1C50513AAF36F9F658B4DCCD1BE0B0CC2F72935606D7` |
| Kit manifest | `6F8BE2246DD530BF02F1739069512738CEB44018A6043F4B74F64B03C6F9FFE3` |
| App | `76A286A093A4B49CC947CECF0459958F6CF815CC7885360980E6755BF72964E5` |
| Output witness | `415BA471397013782881A684409D8EC3BBFF1CE02C0C4A5E77366911F48BFB91` |
| Descriptor probe | `019C28E84B6FBEDF1182F9913451867DB7F3D192D3097A27BE87EE42D0EAB12D` |
| Launcher | `4B8B882CFA55D1D9CD5839D4E01479C1BB60DEFE079F85CE948D4991335F3FCD` |

The new TESTBED destination is `C:\TappyLab\20260927-hotkey-84c7e6d`.
The complete kit was copied there; all file hashes and all four unarmed launcher
checks passed. The older kit also revalidated unchanged. After the owner reported
normal exit, process checks confirmed Tappy and the witness were both closed.
All eleven saved-data files were copied to this lab's `profiles-before/`; every
backup hash matched and the live source remained unchanged throughout the copy.
The kit revalidated against its pinned manifest and source revision. Two new
desktop shortcuts were created and their targets, arguments and working
directories verified: **Tappy - Ctrl Shift Backspace test** and
**Tappy - Ctrl Shift Backspace console**. The console is unarmed and uses the
already approved portable PowerShell 7. No older shortcut was overwritten.
No replacement app or witness was launched, and no physical-evidence folder
was created. Private preparation notes retain the handover details. Do not
overwrite the older kits, mix their launchers/app versions, or remove the failed
reports. No app or witness is automatically launched by preparation.

## Completed manual shortcut check — no held output

Normal exit and backup are complete. Open the new Backspace-test shortcut for
this matching candidate. Keep all confirmed controllers in Rehearsal and release
every key. Focus blank Notepad on TESTBED; press Ctrl+Shift+Backspace on its
typing keyboard once. The remote session must remain connected, Notepad must
retain focus and Tappy must disarm. Inspect Tappy with the mouse only after
checking focus. A registration warning, disconnection or focus change blocks
the held-output test. If a controller must be identified to demonstrate disarming,
do so only with Rehearsal enabled.

The owner has now reported that Notepad retained focus and Tappy released all
controllers in the background. A read-only TESTBED check verified one running
instance of this exact candidate, valid kit hashes, no running witness and no
saved launcher reports. These are manual no-held-output observations, not a
measured F24 release. The owner then explicitly confirmed that Chrome Remote
Desktop remained connected throughout. All three required manual observations
passed: remote connection retained, Notepad focus retained, and Tappy disarmed
in the background. The Rehearsal-only shortcut precheck is complete for this
candidate and setup.

The subsequent held-output procedure uses numeric 1 assigned to F24
hold-until-release, with the other pad remaining in Rehearsal. The operator must
keep the console focused and invoke Ctrl+Shift+Backspace on TESTBED's typing
keyboard while the source key is still held, before releasing that source key.
This order requires a separate operator observation; the basic witness cannot
prove it. The completed results are recorded below and do not establish a public
release, general controller compatibility or driver certification.

## Re-identification recovery — issue remains open

During T09 setup, the owner reported that Confirm did not complete. Their
screenshot showed identification waiting for neutral, with no controller
confirmed and Rehearsal enabled. After a mouse Emergency stop and a fresh
press/release identification, the owner reported the controllers were back and
the F24 assignment on numeric 1 was still present. This is a recovered setup,
not a reproduced or fixed root cause. Source review identified a possible stale
candidate-input-state path when restarting an incomplete identification; retain
it for regression investigation. No production code or frozen kit was changed,
and the later passing output witness does not close this re-identification issue.

The problem subsequently recurred after the passing witness: the owner reported
"identification could not be armed" despite mouse Emergency stop, Refresh,
reselection and exiting/restarting Tappy. This is an earlier failure stage than
the previous WaitingForNeutral screenshot. TESTBED still has one matching app
instance, no running witness, and two present/OK Targus keyboard-class PnP entries.
The held-unplug test is on hold while this is diagnosed. A separate, mouse-started
one-shot diagnostic has been prepared outside the frozen kit to inspect the same
global key-down gate from Tappy's interactive session and take a descriptor-only
inventory. Its completed findings are recorded below; no production fix is claimed.

### Pre-arm refusal diagnosed: Windows reports End held

Two user-triggered snapshots from Tappy's interactive session, at
2026-09-28T01:19:49.1004684Z and 01:20:20.7901338Z, both reported only
`VK_END` (`0x23`) down. Both also enumerated two distinct Targus PAUK10U
controllers, each grouped by Windows ContainerId with one Raw Input interface.
Thus the global neutral-state guard has a concrete reason to refuse capture;
this is not evidence of missing pads. Restarting Tappy cannot by itself clear
Windows' externally reported key state. Do not bypass that safety guard or
inject releases for keys Tappy does not own.

The Shift in the shortcut interacting with the held 1/End key is a plausible
origin, not established by these point-in-time snapshots. Microsoft documents
that [Shift overrides Num Lock](https://devblogs.microsoft.com/oldnewthing/20040906-00/?p=37953),
and that [GetAsyncKeyState's high bit reports a currently down key](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getasynckeystate).
The diagnostic checks that high bit, not the history/toggle bit. It does not
identify which physical device or component produced the stuck End state.

The earlier witness records remain valid for their allowlisted NumPad1/F24
transitions, but they do not monitor End. Therefore the balanced F24 results do
not establish a clean global keyboard state after the shortcut, and overall
shortcut/re-identification acceptance remains blocked. Recovery will be checked
by a manual End press/release into blank Notepad, using the first pad's 1/End key
with Num Lock OFF and no modifiers, then returning Num Lock ON and taking
another one-shot diagnostic. No new held-output or unplug test is armed.

### Manual neutral-state recovery and re-identification verified

After the manual recovery instructions, the owner reported "checked again."
Two additional user-triggered snapshots were retrieved and their SHA-256 hashes
verified against the TESTBED originals:

- 2026-09-28T01:37:42.2980082Z still reported only End (`0x23`) down.
- 2026-09-28T01:38:43.0223975Z reported `windowsReportsAllKeysReleased: true`
  with an empty held-key list.

Both were in Tappy's interactive session and enumerated the same two distinct
Targus controllers. Both report no keyboard history, injected input or profile
change. This verifies a clean current global key state after the recovery
sequence, not which intermediate action cleared End, the origin of the stuck
state, or a production fix.

After the fresh-identification instructions, the owner confirmed: "I was able
to readd them both and their assignments were intact." This supplies attended
confirmation of both Targus pads recovering without assignment loss. It does
not establish a repeatable fix for the stuck-End cause or certify the shortcut.
Overall shortcut acceptance and the held-unplug test remain on hold pending
diagnosis. No production code, profile, shortcut or guard was changed during
this recovery check.

## Held-F24 emergency shortcut — passed on TESTBED

Two completed `emergency-stop` launcher runs were found for this exact candidate.
Both use the existing `basic` focused-console witness. The pinned kit and payload
hashes revalidated; each launcher report's referenced evidence hash matched, and
all sixteen witness assertions passed. Both exited 0, recorded exactly one F24
down and one F24 up, no duplicate or unbalanced output, no reader fault, and both
source and output released at completion. No witness was still running.

| Launcher run | Local time on September 27 (UTC−04:00) | Source down / repeat / up | Duration |
|---|---|---|---|
| `0a0c19d93e734e5dab5c8c12a90bbd12` | 20:11:02–20:11:35 | 817 / 816 / 1 | 31,469 ms |
| `1505d15d2d784633b806d5a9c9fbc57a` | 20:12:03–20:12:46 | 1,059 / 1,058 / 1 | 42,050 ms |

For the reported completed test, the owner explicitly confirmed that keypad 1
stayed held during Ctrl+Shift+Backspace and Tappy ended disarmed with Rehearsal
restored. That attended observation supplies the shortcut ordering and UI state
the aggregate witness cannot encode. It supports the held-key global shortcut
portion of T09; it does not independently prove every mouse/tray recovery step,
Targus held-unplug T10, or device attribution for the other saved run.

Byte-identical copies of both launcher and witness reports are retained under
`artifacts/local-checkpoint-20260927-ctrl-shift-backspace/testbed-evidence/`, in
separate `emergency-stop-<launcher-run>/` folders. Remote originals and earlier
failed-candidate evidence are preserved.

| Run | Launcher report SHA-256 | Witness report SHA-256 |
|---|---|---|
| `0a0c19d93e734e5dab5c8c12a90bbd12` | `2D14257A74445896F2AFE0B9996C8465743A5991BDBCA8F62846376ACFCBF1A6` | `3A4BF8E08BDC2D2737C62E3160AD196D3935193CD1119D8674E142349BCE3807` |
| `1505d15d2d784633b806d5a9c9fbc57a` | `71D47C0FEF444FD6155CAB30AE11BC71168227C3E401CA3906191D446C36FA01` | `8094C2E99D7295F98A2F39C21D1479A9F5A649983C1C25FC7F243BF81BF5139B` |

## Stuck-End investigation — reproduced with Tappy closed

After both pads were recovered, the owner asked to investigate the cause.
Source inspection found that the F24 output translates to `VK_F24` (`0x87`),
not End. The emergency-stop path releases owned outputs and clears internal
input/capture state; it does not inject an unconditional End release. Keyboard
Raw Input registration uses `RIDEV_INPUTSINK | RIDEV_DEVNOTIFY`, without
`RIDEV_NOLEGACY`. The hotkey service handles its registered `WM_HOTKEY`; source
review found no low-level keyboard hook or global-key-state setter in this path.
These findings constrain possible causes, not prove the absence of a runtime bug.

Targeted local tests passed without physical input or native output injection:
25 provider/normalizer tests, 18 mapping-engine tests, 6 emergency-hotkey tests
and 6 injection-marker/output tests (55 total). No production code was changed.

A separate read-only helper, **Tappy - Shift comparison**, was prepared outside
the frozen kit on TESTBED. It refuses checkpoints while Tappy or the output
witness is running, and records mouse-triggered before/after snapshots for:

1. Holding and releasing the first pad's 1 key without modifiers.
2. Holding 1, adding Left Shift, releasing Shift first, then releasing 1.

Both trials use Num Lock ON and blank Notepad; no Ctrl, Alt, Backspace, emergency
shortcut or Tappy output is involved. Trial 2 is offered only after a clean
Trial 1. Each trial requires an initially neutral keyboard, the same two Targus
identities at both checkpoints, operator confirmation and completion within
three minutes. The helper checks process absence only at checkpoints, not
continuously. It does not measure physical event order or attribute a held VK
to a device; those boundaries are explicit in its reports. A reproduction with
Tappy closed would show the symptom can occur independently of Tappy, not yet
distinguish keypad firmware, Windows or other running input software.

Local and remote validation loaded declarations without native reads or input;
the unshown UI preview was inspected for readable text and unclipped steps.
The desktop shortcut and transferred script hash were verified. Preparation did
not launch the helper, close Tappy, alter profiles, change a shortcut/security
setting, or produce a physical test result. The later attended results follow.

### Attended comparison results

The owner reported "done." Comparison `1e1f534baf1d4b40a316e1def4e3b1e0`
contains both completed trials with operator confirmation of the specified
physical sequence and keeping Tappy closed. Both trials started with all keys
released; both before/after checkpoints found zero Tappy and witness processes
and the same two Targus identities. Four report files were copied unchanged and
their SHA-256 hashes verified against TESTBED originals.

| Trial | UTC checkpoints on September 28 | Final Windows key state |
|---|---|---|
| Hold/release 1, no modifiers | 02:23:05.3763798–02:23:28.7852984 | All released |
| Hold 1, add Shift, release Shift first, then 1 | 02:24:38.3131791–02:25:19.1238667 | Only End (`0x23`) reported down |

The intervals were within the three-minute bound (22,766 and 40,828 elapsed
milliseconds recorded after baseline inventory). This is an attended reproduction
of the same global End-down symptom without Tappy running or its emergency chord
being invoked. It shows the Shift/NumPad1 release sequence can trigger the issue
independently of Tappy's mapping and stop code. It does not identify whether
keypad firmware, Windows translation, a driver or another input application is
responsible. There is no packet-level trace or continuous process monitoring.

Do not mark the chosen Shift-containing emergency shortcut accepted on this setup
merely because F24 was released. The global neutral guard correctly refuses a
subsequent identification while Windows reports End down; bypassing that guard
or injecting a release for an unowned key is not an approved fix. Recommended
follow-up is clear stuck-key feedback and a separately verified stop method that
does not provoke this interaction. No production fix or shortcut change was made.

The final recorded state is non-neutral. Before reopening/re-identifying, use the
previously successful manual recovery in blank Notepad: first pad Num Lock OFF,
press/release 1/End with no modifiers, then Num Lock ON. Do not repeat the Shift
trial as part of recovery. Recovery after this comparison is not yet verified.
