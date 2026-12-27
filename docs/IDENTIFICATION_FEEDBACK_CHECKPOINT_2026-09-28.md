# Identification refusal feedback — September 28, 2026

## Local implementation, not a deployed candidate

After the attended Shift/NumPad1 comparison reproduced Windows reporting End held
with Tappy closed, the owner asked to continue. This patch makes the existing
neutral-state refusal actionable; it does not claim to fix that input-stack
behavior. See the [comparison record](BACKSPACE_SHORTCUT_CHECKPOINT_2026-09-27.md).

The production keyboard provider now obtains a single release-state result for
each capture request. The result retains at most the first blocking virtual key
and supplies the refusal reason to the runtime. The monitored ranges and high-bit
test are unchanged. A blocked request still clears capture and cannot confirm a
controller. A successful retry removes the stale refusal reason but still
requires physical identification and explicit confirmation.

For example, the UI now says **Windows reports End as held**, explains that the
check covers all keyboards, and gives the previously successful manual recovery:
in blank Notepad, with no modifiers held, turn Num Lock off, tap and release
1/End, then turn Num Lock back on. It does not inject a release, ignore the
blocker, or promise that this procedure resolves every input-stack fault.
The feedback uses the theme's full-contrast text brush, wrapping and a polite
accessibility live region. No key history is recorded or persisted.

## Verification

The local Release test run passed **989 tests**, with zero failed or skipped:

| Project | Passed |
|---|---:|
| Core | 151 |
| Windows | 301 |
| App | 434 |
| Input Broker | 16 |
| G13 HIL tool | 25 |
| Output Witness | 62 |

Coverage includes the unchanged native-key predicate, first-blocker reporting,
same-snapshot refusal, missing-device distinction, refusal without capture or
output, and neutral retry. The existing boolean-reader test seam remains
supported; an unknown blocker is never presented as a known key.

The actual bound XAML feedback fragment was rendered and visually inspected in
Dark, Light and HighContrast at 300 DIP width. All text remained visible without
clipping. Automated checks verify wrapping, the accessibility live setting and
at least 7:1 text/panel contrast for Dark and Light. These are unshown WPF renders,
not a new attended TESTBED result or a full-window accessibility audit.

A separate Release solution build completed with zero warnings or errors.
Formatting verification and `git diff --check` pass. Local TRX evidence is in
`artifacts/identification-feedback-20260928/test-results-final/`; rendered images
are in the adjacent `renders/` directory. This is a worktree verification, not
fresh-checkout package provenance or a GitHub CI result.

## Remaining boundary

- TESTBED still has candidate `84c7e6dc3ce61344eae03110d8d64ba05f647398`.
  This patch has not been packaged, transferred or installed there.
- Profiles, assignments and the registered Ctrl+Shift+Backspace shortcut are
  unchanged. No replacement shortcut is selected or accepted yet. The owner was
  asked whether the physical typing keyboard has Pause/Break without Fn before
  choosing a Shift-free candidate; this is not a decision to use that key.
- The latest comparison ended non-neutral. Post-comparison manual recovery has
  not yet been confirmed. Do not repeat a held-output test while it is unresolved.
- The narrow held-F24 cleanup pass remains valid at its original scope. Overall
  shortcut acceptance, Targus held-unplug and complete mouse/tray recovery remain
  separate gates. The earlier candidate-capture WaitingForNeutral report is not
  proven fixed by this pre-arm feedback change.
- No driver, signing, Windows security, remote-access policy, GitHub or hosted
  website change was made.
