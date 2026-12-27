# Ctrl+Alt+Esc checkpoint — September 27, 2026

**Superseded after an unsuccessful attended check.** The following preparation
record describes the original f74b697 candidate, not the current shortcut.
The operator's emergency-stop attempt exited 5. The witness recorded two F24
downs, one up and one duplicate down; both final held flags were false. The
operator reported Chrome Remote Desktop disconnection and focus moving to
Tappy, despite using TESTBED's physical keyboard. This is not an emergency-stop
pass, independent proof of the stop callback, or a diagnosis of the duplicate
event. Original reports and kit are preserved. D-046 replaces this chord with
the owner-selected **Ctrl+Shift+Backspace**, requiring a no-held-output precheck.

## Outcome

At the owner's request, **Ctrl+Alt+Esc** replaces Ctrl+Alt+Shift+F12 for Tappy's
global emergency stop. This avoids the TESTBED keyboard's Fn layer. Registration,
status, tooltip, accessibility and tray text share the product-identity definition.
The current launcher and runbooks use the new chord. Mouse/tray stop and the
all-controller stop/release behavior remain unchanged. Registration failure still
produces a warning; the new shortcut is not guaranteed free of other applications'
conflicts. See D-045 in [DECISIONS.md](DECISIONS.md).

Candidate **`f74b697767f7e0488c2e92eea877fe9b024b7e05`** is committed locally and
verified from a fresh detached clone. The complete matching kit was copied to a
new TESTBED folder after the owner closed Tappy and the waiting console. Eleven
saved data files were backed up and hash-verified; live profiles were not edited.
The older September 27 kit and its attended results remain intact.

No new physical emergency-stop result is claimed. No driver, Windows security
setting, GitHub content, website or Tippy file was changed. Executables remain
unsigned local test builds, not certified releases.

## Verification

- Locked restore and Release solution build: zero warnings/errors.
- **966 .NET tests passed**, none failed/skipped: Core 151, Windows 280,
  App 432, Input Broker 16, G13 HIL 25, Output Witness 62.
- Eight added tests cover canonical shortcut metadata, the accessible UI hint,
  no-repeat registration, unavailable handles, failed registration/retry,
  message routing, re-registration and disposed callbacks. Native registration
  is faked; windows stay hidden. These tests capture/inject no physical input.
- Seven build-input checks and twelve unarmed kit checks passed separately.
- Fresh-checkout formatting and source/diff checks passed.
- Published and freshly extracted app both passed all four readiness checks
  with `injectedInputCount: 0`.
- All seven recorded build inputs and fifteen declared project locks rehashed.
- Same-revision witness/probe locked publishing and `--help` passed.
- Both manifests record clean source; the detached checkout stayed clean.
- All twelve static kit files verified, thirteen including the manifest.
- All four launcher scenarios without `-Arm` passed locally and on TESTBED,
  with no physical-results folder created. No app/witness was launched there.

## Retained artifacts

Local root: `artifacts/local-checkpoint-20260927-ctrl-alt-esc/`.
It contains `source/`, `package/`, `keypad-kit/`, build logs and private TESTBED
preparation notes. Six TRX reports are under the clone's test-suite directories.
Both readiness reports are under its
`artifacts/staging/tappy-portable-ef979623f9ad48a284aedc2221cf51a9/`.

| Artifact | SHA-256 |
|---|---|
| Portable ZIP | `9A8F42B0268DD5F119EDA7F301B38D9C6254D259F276335358A5724D5B3C4D24` |
| Portable manifest | `538E0145BC048554F6FF38CCF8E55CFD86ED83D8D5C9B31C6752DC6446EC798B` |
| Kit manifest | `80D26A43CC08060CCCFF5DA14B74165BFE97BCE64BDF509DC3C19E590C5699AC` |
| App | `7B01C3FC32C417FBFE1C59E08E24AB0AC742858164078CD4536B06AB18BE5C26` |
| Output witness | `C2168A3486C5C826DD7984F8019516B3F5F1650A5ED93D05225007A3E22354D1` |
| Descriptor probe | `4E285C9177E09F8E1C65289E6E598D3DD332514CE799649ABE2F8DE108EE956D` |
| Launcher | `1B501C0C23446E1E6F1AE8D0D7B515DA443074919606BABFA7E2FA887EC4B6B4` |

TESTBED root: `C:\TappyLab\20260927-hotkey-f74b697`. New desktop shortcuts:
**Tappy - Ctrl Alt Esc test** and **Tappy - Ctrl Alt Esc console**.
The console reuses the previously approved portable PowerShell 7.6.6; no new
installation or policy change was needed. Old shortcuts remain unchanged.

## Original attended instructions (historical — do not retry this chord)

Open the new app manually, verify the saved two-pad workspace and left NumPad1
F24 hold binding, and keep both pads in Rehearsal until instructed. Check that
the emergency tooltip shows Ctrl+Alt+Esc and no hotkey-registration warning is
present. The launcher still requires a deliberate `READY` acknowledgment.

For the emergency-stop check, the left pad alone uses normal output. With the
witness focused, hold its numeric 1 through repeat; press Ctrl+Alt+Esc on the
typing keyboard **before** releasing keypad 1. A helper may operate the shortcut.
Then release the chord and keypad key. Separately record the physical ordering
and Tappy's disarmed/Rehearsal state: the aggregate witness cannot establish
those facts or independent device attribution. Stop and review any failed or
aborted result. Do not substitute old-build passes for this new shortcut check.
