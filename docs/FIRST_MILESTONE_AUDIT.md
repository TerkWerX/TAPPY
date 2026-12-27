# First-milestone evidence audit — 2026-09-21, updated 2026-09-22

For the later shutdown/recovery/save-hardening build, use the
[September 27 clean checkpoint](LOCAL_CHECKPOINT_2026-09-27.md). It passes 958 tests
and has a new same-revision unarmed kit. The older checkpoint identities and
physical evidence below remain historical, not evidence for the newer executable.
The subsequent [Ctrl+Alt+Esc checkpoint](EMERGENCY_SHORTCUT_CHECKPOINT_2026-09-27.md)
has 966 passing tests, but its attended shortcut attempt failed amid a Chrome
Remote Desktop conflict. D-046 replaces the chord with Ctrl+Shift+Backspace;
this historical audit does not prefill a physical result for the replacement.
The later [Backspace checkpoint](BACKSPACE_SHORTCUT_CHECKPOINT_2026-09-27.md) now
records the actually completed Rehearsal-only shortcut precheck and held-F24
global shortcut result with matching evidence and operator observations. It does
not close Targus held-unplug, every independent mouse/tray recovery step, or the
recovered re-identification issue. The original audit rows below remain historical.

## Outcome

**The first milestone is not yet complete.** The current application passes its
automated and portable-readiness checks, but the reviewed records do not contain
one completed, attributable Raw Input numpad run covering the physical acceptance
gates. The owner asked to finish local checks and defer physical testing. No new
input capture, normal-output witness, driver action, or hardware change was made.

This audit uses the original [kickoff definition of done](../_PROMPT.md) and
[living specification, section 15](PROJECT_TEMPLATE.md#15-definition-of-done-for-the-first-milestone).
It does not replace physical evidence with unit tests, require every eventual Tippy
parity feature for this milestone, or treat driver certification as finished.
Later owner-approved behavior takes precedence over old procedure details:
remembered device restoration, separate Targus Num Lock variants, multiple tabs,
and explicit source/website publication are preserved.

The September 22 [hardware evidence reconciliation](HARDWARE_EVIDENCE_INDEX.md)
also reviews the attended notes accompanying the G13 JSON. They explicitly record
successful held-unplug/reconnect and Emergency-stop recovery. The JSON's lack of
intrinsic device attribution does not negate the associated attended G13 result.
The keyboard/numpad provider's missing evidence remains a separate gap.

## September 22 clean local checkpoint

The approved follow-up is complete at local candidate
`a681a640411f142eca0ede981d5163b492caf151`. A fresh detached local checkout passed
locked restore, Release build with zero warnings/errors, all 925 .NET tests,
seven package-provenance checks, twelve kit-safeguard checks, formatting, and both
published/extracted portable readiness audits with zero injected input. The
same-revision self-contained keypad kit is prepared and unarmed. Both manifests
record clean source; no new GitHub CI run or publication is claimed.

See the [local checkpoint report](LOCAL_CHECKPOINT_2026-09-22.md) for exact hashes,
artifact paths, the diagnostic packaging/line-ending corrections and remaining
physical scope. The September 21 records below remain historical, not current
uncommitted-work instructions.

## September 21 software/package checkpoint

- Clean source checkpoint: `47c3e925f739afeb434bfd3b2b8478186f8a764e`.
- [Windows CI 35658363668](https://github.com/TerkWerX/TAPPY/actions/runs/35658363668)
  completed successfully at that exact revision. Its workflow restores locked
  dependencies, builds/tests, audits published and extracted payloads, and checks
  that tracked source is unchanged. It does not distribute a binary release.
- This audit's local `Build-Portable.ps1` run also passed: Release build, **0
  warnings / 0 errors**, **925 tests** (Core 151, Windows 279, App 392, Input Broker
  16, G13 HIL 25, Output Witness 62), no failures or skips.
- **Seven additional PowerShell checks** exercise package-provenance isolation:
  exclude scratch locks; sort/deduplicate declared locks; verify hashes; reject
  escaped project paths, missing projects, missing locks, empty solutions and
  missing project paths. These are not added to the 925 .NET count.
- Both actual executable readiness runs passed `controller-registry`,
  `profile-round-trip`, `rehearsal-no-output`, and `tappy-doctor`, with
  `injectedInputCount: 0`. This is a harmless headless application-entry-point
  check, not a visual/physical WPF or driver-certification result.
- The three application payload files are **byte-identical** to the clean
  publication checkpoint. Audit changes affect documentation, CI and package
  provenance only; no application/runtime code was changed.

Local evidence locations (ignored, not part of the website or source publication):

| Artifact | Location / identity |
|---|---|
| Clean baseline package | `artifacts/site-sync-20260921/package-audit/`; manifest records `source.dirty: false` |
| Corrected-provenance package | `artifacts/milestone-audit-20260921/package/Tappy-0.1.0-Portable-x64.zip` |
| Corrected package SHA-256 | `7F6225F394F5351D37CDA8B08E1FEAA35161BF59D6E1CDB81ADD7B865E02D9F9` |
| Corrected manifest SHA-256 | `A16EE4D7A44107E38032DEFB4FAEB6233D17BCD40ACEC990DBD87F0750DF7A42` |
| Tappy.exe SHA-256 (both payloads) | `8D76A39EDA8D662DB9AEDA771407BC604AD1413598B2B309FA2BF5307CFFF5B6` |
| Retained publish/extraction audit | `artifacts/staging/tappy-portable-13132ecd2db244dfae2a378ee327f3aa/`; includes `published-readiness.json` and `archive-readiness.json` |

The September 21 corrected manifest explicitly says `source.dirty: true`, because
that follow-up was uncommitted when built. Its manifest remains unchanged; the
September 22 checkpoint above supersedes it. Do not describe this historical run
as a new clean-checkout CI result. Its archive hash differs because ZIP metadata may differ; compare the
manifest's individual payload hashes when checking application equivalence.

## Requirement-by-requirement decision

"Software proved; physical pending" is not a completed hardware acceptance gate.
Test names below refer to current checked-in suites, all exercised by the local run.

| Kickoff gate | Evidence inspected | Decision / remaining work |
|---|---|---|
| 1. Clean checkout builds and all automated tests pass | September 21 exact-revision CI; September 22 fresh local clone at `a681a64`, 925 tests and 19 script checks; clean package and kit manifests | **Proved for the recorded checkpoints.** Follow-up committed and clean-checkout tested locally; no new GitHub CI run claimed. |
| 2. No Tippy executable/data/installer/profile/mutex/startup/URL/branding identity | `eng/product-identity.json`, `ProductIdentity.cs`, `ProductIdentityTests`, `Tappy.App.csproj`, `installer/Tappy.iss`, approved hand assets; runtime/installer/identity scan has no Tippy or pedal-decoder matches | **Software identity proved.** No Tippy file was modified or executed in this audit; installing both products together remains a later release check. |
| 3. Deliberate spare Raw Input device identification and confirmation | `ControllerActivationGate`, selected-target rejection in `RawInputKeyboardProvider`, activation/runtime tests and `TypingKeyboardProtectionTests` | **Software proved; attended first-identification record pending.** Guarded restoration of a previously confirmed identity is not first-device auto-selection; D-018 and owner instructions govern it. |
| 4. Physical scan/extended/make-break identity, not characters | `KeyboardPacketNormalizer`, `ControlId`, `KeyboardPacketNormalizerTests.PreservesLeftRightAndExtendedIdentity`, `.PreservesE1BreakAndRepeatShapeInCoreSignal`, numpad/navigation fixtures | **Software proved.** Packet fields retain device, scan, E0/E1 and transition. Record the numpad's actual aliases rather than inventing unreported controls. |
| 5. Accurate press/release/repeat/simultaneous illumination | `MainViewModelTests` physical-press, repeat, FIFO/pulse and simultaneous-state cases; provider/state-tracker tests | **Software proved; complete current numpad T02–T03 record pending.** Earlier visual spot checks do not establish every physical state/rollover case. |
| 6. Harmless mapping in Rehearsal and normal mode without recursion | `MappingEngineTests.RehearsalRecognizesPressAndReleaseWithoutOutput`, self-marker/device-less rejection, repeat/shared-owner/ancestry/rate tests; readiness smoke | **Software proved; numpad T04–T06 pending.** G13 normal-output witnesses are useful but do not replace the Raw Input numpad case. |
| 7. Accurate original-input pass-through label and behavior | Source-mode model and banner; provider registers observational input, not a suppressing hook/filter; original-input witness contract | **Code/label proved; attributable numpad T07 pending.** No claim of exclusive remapping. |
| 8. Held-unplug releases output owned by that key | `MappingEngineTests.DisconnectReleasesOnlyThatControllersOwnedOutputs`, runtime/provider disconnect and shared-output tests; historical G13 held-unplug JSON with attended source/action notes | **Software proved; G13 attended result credited; current Raw Input numpad T10 pending.** The JSON alone has no intrinsic source attribution; the associated notes supply its narrow G13/G1 scope. |
| 9. Profile reload preserves identity/layout/layer/binding | `AtomicProfileStoreTests`, profile snapshots, runtime reload tests, `RememberedReconnectTests`, and published/extracted profile-round-trip smoke | **Software/package proved; attended T08 pending.** Startup/reconnect can restore eligible confirmation but leaves macro output in Rehearsal. |
| 10. Emergency stop and independent mouse/tray escape | Unique global hotkey constants, runtime/engine stop tests, window and tray composition; output-release failure interlock | **Software paths exist; complete attended T09 pending.** A fake output or compile does not prove physical hotkey registration and tray reachability. |
| 11. No typed content/raw device path in support/debug output | Provider rejects unselected packets before tracking; `InputDiagnosticAggregate` stores counts only; `SnapshotContainsCountsButNoKeySequenceOrRawPath`; redaction and bounded-witness tests; package text/privacy checks | **Implemented diagnostic/package boundaries proved.** Separately armed keypad captures remain local diagnostic evidence; the final physical bundle still needs its privacy closeout. |
| 12. Actual published portable artifact starts/loads data/passes harmless readiness | Builder reads allowed payload, validates registry/trust/PE identity, launches actual publish and fresh-extracted Tappy.exe against isolated data roots, compares hashes | **Proved**, with four checks passing in both runs and zero injected input. No GUI interaction, active hardware capture, or signed release is inferred. |
| 13. Documentation reflects reality | README, START_HERE, architecture, parity, privacy, compatibility, releasing, decisions, testing, operator procedure and record template reviewed/corrected in this audit | **Updated locally.** Historical records remain historical; next verification/deployment must use the actual source/package state, not this report as blanket certification. |

## Bootstrap architecture and deliverables

- Required README, Unreleased changelog, architecture, decisions, parity, privacy,
  compatibility, hardware station, release notes and `.gitignore` are present.
  `_PROMPT.md`, original reference-art inventory and raw source-art folders are
  preserved. Architecture/provenance records describe the documentation-first
  bootstrap; Git's initial snapshot alone cannot independently reconstruct every
  pre-commit editing step, and this audit does not claim to do so.
- `Tappy.slnx` declares 15 separate source/test/tool projects. Product targets are
  .NET 8; WPF composition is in App and Windows-native operations stay outside
  Core. `RawInputMessageHost` creates a dedicated background thread/message-only
  window; selected input routes independently of the bounded WPF visual drain.
- Provider, output, clock/store and related boundaries are testable. Core tests
  exercise physical-state tracking, frozen key-down context, shared held ownership,
  recursion/rate limits and cleanup. Scan/extended/modifier/numpad/repeat,
  multi-device grouping and immutable profile isolation are covered separately.
- Identity confidence and authoritative ContainerId grouping remain explicit.
  A same-model name alone does not justify merging interfaces or restoring a
  different device. Ordinary unselected typing is rejected before diagnostic state.
- The local portable builder uses fresh allowlisted staging and rejects unexpected
  files. Package-provenance correction is D-041; a local experiment is no longer
  recorded as a product dependency. All 15 declared package locks were verified
  against the corrected manifest.
- Original requirements about future parity, generic HID/joystick providers,
  external latency measurements, full Controller Passports, signed support packs,
  an installer release, driver signing/HLK and anti-cheat review remain explicitly
  outside the completed first slice. They are not silently advertised as done.

## Historical hardware evidence retained, not re-run

The reviewed September 3 Targus attended records are preflights or failed/pending
T01 attempts, not a completed T01–T12 pass. Later owner-reported Targus/Microsoft/
Tartarus behavior and model-specific fixes are valid spot-check evidence, but do
not supply all missing first-milestone witness/closeout fields on one attributable
package. No good physical result was traced again during this local audit.

Two later JSON records under `artifacts/packages-20260916-sleep-resume/` were
inspected and hashed:

| Scenario | SHA-256 | Reviewed result |
|---|---|---|
| `controller-basic` | `E7B4B3FB44ABFAB6F8D9DE9B2DB1E9AA620E7352DA41B178C7F766179E3CA737` | Passed; all assertions true; F24 down/up 1/1; guard events 0; final output released |
| `controller-held-unplug` | `1255037113B64E97E9C75B5B7C7F1DF2316140C8D0538215C79582050614149A` | Passed; all assertions true; F24 down/up 1/1; 2,006 ms quiet window; final output released |

Both retain `deviceSourceAttribution: none` and `compatibilityTierClaimed: none`.
The accompanying `TESTBED-HANDOFF.md` supplies attended G13/G1 attribution and the
tested executable hash, and records successful reconnect in Rehearsal and
Emergency-stop revocation. Credit that combined evidence at its actual scope;
do not describe G13 reconnect as untested. It does not establish a newer executable
or the separate Raw Input keyboard/Num Lock path. See the
[reconciled index](HARDWARE_EVIDENCE_INDEX.md) and `LOGITECH_G13.md`.

## Next action and boundaries

When the owner is ready, run the finite [Targus procedure](FIRST_MILESTONE_OPERATOR_RUN.md)
on one reviewed package with the operator physically present. Save the filled
[record](FIRST_MILESTONE_RECORD_TEMPLATE.md), focused output witnesses and required
hashes; stop at any unsafe/ambiguous result. Preserve existing mappings, leave
Rehearsal on at closeout, and verify no output is held. Do not promote 000 or other
device-local/unreported controls, and do not undo the owner's remembered-reconnect
behavior just to satisfy an obsolete runbook line.

The earlier authorized GitHub/website sync is finished. This audit performs no
additional push, site sync, signing, installation, driver change or Tippy mutation.
Until the physical record closes the remaining gates, the full milestone stays
open; local build success is not a completion verdict.
