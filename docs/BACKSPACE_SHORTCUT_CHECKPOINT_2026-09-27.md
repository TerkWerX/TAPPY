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
checks passed. The older kit also revalidated unchanged. Tappy was still running
at the final status check, so the profile snapshot and new shortcut handover
await normal operator exit. No replacement app was launched. Private preparation
notes retain that boundary. Do not
overwrite the older kits, mix their launchers/app versions, or remove the failed
reports. No app or witness is automatically launched by preparation.

## Required next check — no held output

First close the earlier app normally, back up its saved data, and open this
matching candidate. Keep all confirmed controllers in Rehearsal and release
every key. Focus blank Notepad on TESTBED; press Ctrl+Shift+Backspace on its
typing keyboard once. The remote session must remain connected, Notepad must
retain focus and Tappy must disarm. Inspect Tappy with the mouse only after
checking focus. A registration warning, disconnection or focus change blocks
the held-output test. If a controller must be identified to demonstrate disarming,
do so only with Rehearsal enabled.

Only after that observation is confirmed should the operator deliberately
re-identify the stopped pad and repeat the finite T09 witness. Both this new
shortcut check and the held-output result are still pending. Software/package
passes are not physical acceptance, a public release or driver certification.
