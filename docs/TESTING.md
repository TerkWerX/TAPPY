# Testing and evidence record

[Tappy master checklist](TAPPY_MASTER_CHECKLIST.html) · December 27, 2026 · [Studio guide](STUDIO.md) · 1,261 passing tests. Phases 7–12 have local implementations. [Joyride rehearsal guide](JOYRIDE.md) covers phases 13–24. [Steam MIDI and surface rehearsal](WORKBENCH.md) covers phases 25–36. [Wired Steam MIDI](STEAM_USB.md) covers phases 37–42. Attended verification remains open.

## December 26 phases 7–12 • continuation

Joyride Release run passed 1,261 tests with zero skipped or failed. Core passed 297, Windows 360, App 501, Input Broker 16, G13 HIL tool 25 and Output Witness 62. The locked local cache and isolated SDK 10.0.112 staging tree were used because the pinned 10.0.400 SDK is unavailable. Release built with zero warnings and errors. Format verification, workspace recovery fixtures, seven portable input checks and twelve unarmed verification bundle checks passed.

Ten additional cases cover hold expiry, held conditions, absolute MIDI pickup, three overlap modes, virtual holds, spatial reference redaction, workspace identity checks and independent template layouts. No physical controller, real command, Windows focus transfer, live output, production workspace recall or print acceptance was exercised. A passing identity test does not establish transactional recall. The offline walkthrough projects stored steps and timing. It does not emulate an entire Windows session.

## December 26 phases 7–12 • initial development

Release built without warnings or errors in the isolated SDK 10.0.112 staging tree. All 1,127 tests passed with no skips. Core 206, Windows 324, App 494, Input Broker 16, G13 HIL tool 25 and Output Witness 62. New tests cover ambiguous MIDI output names, stored step projection after bank round trip and simulated pickup. Live and visual acceptance remain open.

## December 26 remote phases and engineering

Release build succeeded with zero warnings or errors. All 1,124 tests passed, with zero failed or skipped. Core passed 206, Windows 323, App 492, Input Broker 16, G13 HIL tool 25 and Output Witness 62. This adds 28 cases since the earlier 1,096-test run. The pinned SDK 10.0.400 was unavailable. The isolated ignored staging tree used SDK 10.0.112 and a locked restore from the local package cache. The project SDK pin is unchanged.

- Editor tests cover paired save, timed additions, context expansion and catalog key support. Scene tests cover explicit activation, replacing rules and changing foreground between press and release. No target applications were driven.
- Packet previews, synthetic HID reports, filter interruption and test-publisher verification ran without device access. Production trust remains empty. No driver was installed or armed.
- EngineSoakTests measured an isolated Release sample of 6.80 µs median, 10.90 µs p95 and 12.20 µs p99 per synthetic press/release pair. These include the recording sink and exclude physical input, UI and output-device latency. An isolated repeat run with TAPPY_SOAK_SECONDS=65 completed 238 simulated days (20,563,200 pairs) in 65.1 seconds. The process ended four handles and 325,264 managed bytes above baseline. A subsequent five-minute run completed 1,318 simulated days (113,875,200 pairs) and ended two handles and 555,520 managed bytes above baseline. These accelerated samples do not establish day-long desktop stability. The final full build ran after the repeat test released its assembly lock.
- TriggerSimulator tests exercise joystick hysteresis, clock transport and frame validation. The shortcut tests used a synthetic writer in temporary directories. No Windows startup setting was changed. Actual sign-in and tray behavior remain unverified.
- A separate EditorLifetimeRegression run with TAPPY_EDITOR_CYCLES=500 constructed, switched and closed 500 hidden WPF editors in nine seconds. Process handle growth stayed below 128. This exercises window lifetime without MIDI enumeration or a visible desktop.
- Formatting verification, seven portable input checks, twelve unarmed bundle checks and tools/Test-Workspace.ps1 passed. The workspace fixture covered a nested device profile, retained rollback and rejection of altered data. No real profile was restored.

Use [Studio guide](STUDIO.md) for controls and limitations. The checklist separates remaining remote work from attended checks.

## December 26 bank, recovery and Doctor checks · P003, P028, P030, P032 and P040

The local Release build had zero warnings or errors. All 1,096 tests passed with zero failed or skipped. Core passed 200, Windows 320, App 473, Input Broker 16, G13 HIL tool 25 and Output Witness 62. The 27 new cases comprise 12 BankToolsTests, nine MigrationTests and six AtomicProfileStoreTests cases. Formatting, seven portable input checks and twelve unarmed kit checks passed.

- P003 and P040 covered ID mismatches, retained mappings, held and stale targets, action validation, batch selection, learning and history. See [Bank tools](BANK_TOOLS.md).
- P028 covered failed replacement before commit, unchanged saves, damaged fallback copies, unsaved edits, recovery from older history and manual re-identification across restart. Interruption was simulated.
- P030 used sparse synthetic profiles tagged with versions 1 through 6. Newer schemas with unknown field types were preserved on load and save.
- P032 shared the four readiness checks with the interactive runner. A missing registry still allowed the independent profile and Rehearsal checks. The local self-contained Windows build and fresh ZIP extraction each returned exit code 0 with all four checks passing and zero injected input. Local reports are in the ignored staging folder under bank-smoke-20261226002259.

The isolated run used SDK 10.0.112 with locked local packages. H006 remains open for a clean candidate built with pinned SDK 10.0.400. No physical device operation or manual WPF acceptance was performed.

## December 26 gesture checks · P012, P013, P014 and P016

The local Release build passed all 1,069 tests with zero skipped or failed. Core passed 191, App 461, Windows 314, Input Broker 16, Output Witness 62 and G13 HIL tool 25. This adds 27 engine cases and three app integration cases to the previous 1,039. The isolated build used SDK 10.0.112 and local locked packages because pinned SDK 10.0.400 was unavailable. Zero build warnings or errors. Formatting, seven portable checks and twelve unarmed kit checks passed.

GestureTests uses simulated devices, a shared monotonic clock for pairs and recording outputs. GestureIntegrationTests covers local save, restart, removal, corrupt settings preservation and a delayed tap with a real timer and fake device. No native input, physical latency or manual WPF editor result is claimed. P014 stays attended until a physical pair is verified. See [trigger policy and operator steps](TRIGGER_POLICY.md).

## December 25 remote runtime checks · M004 through M009

The final isolated Release build used SDK 10.0.112 with locked local packages because the pinned SDK 10.0.400 was unavailable. Zero build warnings or errors. All 1,039 tests passed with zero skipped across Core (164), Windows (314), App (458), G13 HIL tool (25), Output Witness (62) and Input Broker (16). Seven portable checks and twelve unarmed kit checks passed.

| ID | Evidence and limits |
|---|---|
| M004 | Twenty rounds with three concurrent output scopes. One final release per keyboard, mouse and MIDI target, no pending owners or late presses. Separate runtime coverage for held bank refusal and unplug. |
| M005 | Simulated keyboard dispatch blocked during stop. Successful and rejected releases returned within one second after unblocking. A rejected release raised a fault, retained ownership and succeeded on retry. Native timing and focused witness remain open. |
| M006 | Reconnect during a blocked save preserves the original snapshot. Shutdown disarms and drains an in-progress restore. See [runtime transitions](RUNTIME_TRANSITIONS.md). |
| M007 | Full suite passed after session extraction, including protected typing, duplicate restoration and lifecycle cases. |
| M008 | Each persistence, bank and cleanup extraction passed the then-current 1,026 tests. |
| M009 | Thirteen [trigger policy](TRIGGER_POLICY.md) cases exercise proposed timing boundaries with a simulated clock. The reference model lives in tests only. |

No physical verification or deployment was performed. Earlier attended evidence stays scoped to its original build.

## December 25 Pause/Break checks · H001 and M001

The owner selected Pause/Break alone. The local Release build had zero warnings and errors. All 1,021 tests passed with zero skipped across App (456), Windows (311), Core (151), Output Witness (62), G13 HIL tool (25) and Input Broker (16). The isolated build used SDK 10.0.112 and locked local packages because pinned SDK 10.0.400 was unavailable. Seven portable input checks and twelve unarmed kit checks passed.

EmergencyHotkeyServiceTests cover VK_PAUSE with only MOD_NOREPEAT, registration failure, recovery hints, retry and disposal. PauseBreakDisarmsIdleRehearsalWithoutRealRegistration routes a simulated message to an idle confirmed workspace and checks disarm without output. ProductIdentityTests check the manifest and help text.

H002 and H004 remain attended. No real shortcut was registered in the new test. Existing profiles can emit Pause. Check for unintended stops and modifier interactions separately. Old kits and historical results retain their original shortcut.

## December 25 feature checks · F001–F004

The Release build had zero warnings and errors. All 1,020 tests passed with zero skipped. App passed 455 including eight new Feature_ tests, Core 151, Windows 311, Input Broker 16, G13 HIL tool 25 and Output Witness 62. Formatting, seven portable checks and twelve unarmed kit checks passed. The isolated build used SDK 10.0.112 and locked local packages because pinned SDK 10.0.400 was unavailable.

| ID | Tested behavior |
|---|---|
| F001 | Profile history retains up to 20 versions per slot, including private text and commands on disk. Restore preserves unsaved edits for recovery and requires fresh confirmation in Rehearsal. |
| F002 | Clear and undo stay within a bank. Held inputs and newer edits prevent unsafe changes. Saved changes survive reload. |
| F003 | The rehearsal timeline shows programmed offsets, combination precedence and bank overrides while hiding private payloads. |
| F004 | The readiness report reflects shortcut availability, tab reservations and disconnected devices without changing output mode. |

Manual checks remain open. With test profiles, review the history dialog, clear and undo across two banks, and inspect overlapping combinations in Rehearsal. Verify the readiness screen during physical disconnect and reconnect, and check the emergency shortcut separately.

## December 25 engineering checks · E001–E005

The local Release run passed 1,012 tests with zero skipped or failed. Core passed 151, Windows 311, App 447, Input Broker 16, G13 HIL tool 25 and Output Witness 62. This includes the original 13 assessment cases and ten new Engineering_ cases. The build had zero warnings and errors. The same isolated SDK and locked cache procedure described below was used. All seven portable input checks and twelve unarmed kit checks passed.

| ID | Behavior and evidence |
|---|---|
| E001 | Simulated program and PowerShell launches stalled while stop released a held key within the one-second test deadline. Once handed to Windows, a launch may still complete. Stop cancels subsequent steps. |
| E002 | Two assignments shared one mouse button. A click with a rejected up retained ownership for cleanup retry. |
| E003 | The shared action scheduler admits 64 workers and reserves 200 output units in a rolling second. Chords reserve two units per key, Unicode text two per UTF-16 unit, and a mouse click two. Direct key mappings retain their own guard. Owned releases bypass throttling. Tests cover cancellation, capacity rejection, paired releases, pacing recovery and text duration. The 30-second pass and 20-second repeat limits still apply during contention. |
| E004 | Independent simulated ports held the same note on A and B. Releasing B preserved A. Each selected destination keeps its own handle until disposal. |
| E005 | With duplicate remembered IDs, normal output is blocked. Use Emergency stop, choose the device, then Identify to pick a saved slot. Confirm and save. The restart test restored only slot 2 and verified both profiles retained their assignments. |

The output checks used fake backends. The picker logic was tested through the workspace. Physical devices, interactive picker use and live launch latency still require attended testing.

## December 25 local repair run

R001 through R012 in the checklist cover 13 passing Assessment_ cases. The saved repeat restriction has one test each for program and PowerShell actions. The regression fixtures use temporary profiles, simulated devices and recording outputs.

The full Release run passed Core 151, Windows 302, App 446, Input Broker 16, G13 HIL tool 25 and Output Witness 62 with zero skips. The build produced zero warnings or errors. Portable input checks passed 7 of 7 and unarmed kit checks passed 12 of 12.

The isolated build used installed SDK 10.0.112 with roll-forward disabled and a locked restore from the local cache. The repository SDK pin is unchanged. No physical test, driver operation, package release or deployment was performed. Earlier entries below describe their own checkpoints.

This record separates deterministic software evidence from packaged-artifact and
physical-hardware evidence. Passing automated tests does not certify a controller,
prove 6KRO/NKRO behavior, or establish physical latency.

## 2026-09-28 identification feedback (local worktree only)

The pre-arm keyboard-neutral check now names its first blocking Windows key and
provides manual recovery guidance. Its monitored-key predicate and refusal gate
are unchanged; there is no injected recovery or key-history storage. All **989
tests** pass (Core 151, Windows 301, App 434, Input Broker 16, G13 HIL 25, Output
Witness 62), with none failed or skipped. Formatting and diff checks pass. The
actual bound feedback fragment was rendered and inspected in Dark, Light and
HighContrast. See the [local checkpoint](IDENTIFICATION_FEEDBACK_CHECKPOINT_2026-09-28.md).

This patch has not been packaged or deployed. The frozen TESTBED candidate below,
profiles and emergency shortcut are unchanged. The Shift/NumPad1 root cause,
post-comparison recovery and a replacement shortcut remain unverified.

## 2026-09-27 Ctrl+Shift+Backspace replacement (deployed candidate; acceptance blocked)

Candidate `84c7e6dc3ce61344eae03110d8d64ba05f647398` replaces the conflicting
shortcut. A fresh detached clone passes the zero-warning/error Release build,
966 .NET tests, 7 provenance checks, 12 unarmed kit checks, formatting and both
zero-input readiness audits. The app/tools/instructions share one clean revision.
See [the replacement checkpoint](BACKSPACE_SHORTCUT_CHECKPOINT_2026-09-27.md) for
hashes and attended results. The no-held-output shortcut precheck passed. Two
matching emergency-stop/basic witness reports also passed all sixteen assertions
with one balanced F24 down/up each; the owner confirmed held-key shortcut ordering,
disarming and restored Rehearsal for the reported test. This credits the held-key
global shortcut check, not all T09 mouse/tray steps, Targus held-unplug, or driver
certification. A recovered re-identification issue remains open for diagnosis.
Subsequent interactive snapshots confirmed End (`VK_END`) remained down in
Windows, preventing fresh identification. The witness only counts NumPad1/F24,
not End; its narrow pass must not be promoted to a clean global-state or complete
shortcut-acceptance claim. A subsequent manual-recovery snapshot confirms all
keys released; the owner then confirmed both pads could be re-added with their
assignments intact. This verifies recovery, not a fix for the cause of End-down.
The subsequent Tappy-closed comparison ended neutral for held 1 alone, but
reported only End down after adding/releasing Shift while 1 stayed held. Both
trials began neutral, had no Tappy/witness process at either checkpoint, and
included operator confirmation. This reproduces the trigger independently of
Tappy, not a diagnosis of the responsible Windows/device/input-software component
or a permanent fix. See the checkpoint for the diagnostic evidence.
Held-unplug remains on hold.

## 2026-09-27 Ctrl+Alt+Esc follow-up (superseded after failed attended check)

The owner selected a one-handed emergency shortcut without Fn/F12. Candidate
`f74b697767f7e0488c2e92eea877fe9b024b7e05` passes a fresh-checkout Release build,
966 .NET tests, 7 provenance checks, 12 unarmed kit checks, formatting and both
zero-input portable readiness audits. A separate matching kit is on TESTBED;
the owner closed the app before profiles were backed up. All four unarmed
launcher checks passed there, without starting the app, witness or probe.
See [the shortcut checkpoint](EMERGENCY_SHORTCUT_CHECKPOINT_2026-09-27.md) for
exact hashes. The subsequent emergency-stop attempt exited 5: duplicate F24
down was observed, and the owner reported remote disconnection and focus loss.
It is not a pass or proof that Tappy's stop callback executed. D-046 replaces
the conflicting chord with Ctrl+Shift+Backspace; first verify it without held
output. Earlier
results retain their original scope; none is relabeled as a pass for this binary.

## 2026-09-27 clean hardening checkpoint (earlier candidate)

The owner-approved follow-up committed the hardening changes as
`09f3c95349fed067e886d2f85aa19037d43624f9`. A fresh detached local clone passed locked
restore, a zero-warning/error Release build, all **958 .NET tests**, **7 provenance
checks**, **12 kit checks**, formatting and both zero-input portable readiness
audits. Same-revision self-contained app/tools and a new unarmed keypad kit are
prepared. Both manifests record `source.dirty: false`; the source stayed clean.

All four actual kit launcher scenarios also passed without `-Arm`, from outside
the kit folder, without creating physical evidence. The new kit is in
`artifacts/local-checkpoint-20260927-verified/keypad-kit/`. Exact hashes and limits
are in [the clean checkpoint report](LOCAL_CHECKPOINT_2026-09-27.md). The old
September 22 kit remains unchanged. No TESTBED access, capture, driver action,
GitHub push or website deployment occurred.

## 2026-09-27 local release-hardening check (earlier worktree audit)

The earlier uncommitted source passed a zero-warning, zero-error Release build and
**958 .NET tests** (Core 151, Windows 279, App 425, Input Broker 16, G13 HIL 25,
Output Witness 62), with none failed or skipped. The 33 added cases cover shutdown
ordering/deadlock prevention, save/recovery failures, independent tab cleanup,
malformed settings and truthful OLED diagnostic copy. Seven package-provenance
checks and twelve unarmed kit checks pass separately.

Both the actual published app and fresh ZIP extraction pass all four readiness
checks with zero injected input. Formatting verification and `git diff --check`
pass. The unsigned package is retained in
`artifacts/release-hardening-20260927/package-verified/`; `source.dirty: true` truthfully
identifies a worktree audit, not a new clean-checkout or GitHub CI result.
See [the hardening review](RELEASE_HARDENING_2026-09-27.md) for fixes and limits.

No new physical-controller evidence was collected. The frozen September 22 kit
below is unchanged and predates these fixes; a future attended run of the new
behavior needs its own reviewed candidate and evidence identity.

## 2026-09-22 clean local checkpoint (historical candidate)

Candidate `a681a640411f142eca0ede981d5163b492caf151` passed from a fresh detached
local checkout: locked restore, Release build with zero warnings/errors, all
**925 .NET tests**, **7 package-provenance checks**, **12 kit-safeguard checks**,
and `dotnet format --verify-no-changes --no-restore`. The actual published and
freshly extracted app both passed all four readiness checks with zero injected
input. Package and keypad-kit manifests both record `source.dirty: false`.

The self-contained diagnostic tools passed locked publishing and `--help`. All
four actual kit launcher scenarios passed without `-Arm`, from outside the kit
folder, without creating physical evidence. The prepared kit requires PowerShell
7.2+ and has not been transferred to or run on TESTBED. Exact hashes, corrected
publishing/formatting settings, local artifact locations and limitations are in
[the checkpoint report](LOCAL_CHECKPOINT_2026-09-22.md).

Existing G13 results are credited in the [hardware evidence index](HARDWARE_EVIDENCE_INDEX.md).
The remaining representative Raw Input keypad checks are not replaced by these
software results. No new physical verification, GitHub push, website deployment,
driver action, or Tippy change occurred.

## 2026-09-21 source-tree verification (historical checkpoint)

The handoff baseline was independently rerun locally: `dotnet build Tappy.slnx
-c Debug --no-restore` completed with zero warnings/errors; `dotnet test
Tappy.slnx -c Debug --no-build --no-restore` passed all **925** tests (Core 151,
Windows 279, App 392, Input Broker 16, G13 HIL 25, Output Witness 62).
`dotnet format Tappy.slnx --verify-no-changes --no-restore` also passed.
This includes the frame editor, compact encoder clusters, layout lock, Fit/Fill,
and bulk resizing recorded in D-034–D-039. These are source-tree automated checks,
not a new physical-controller verification or a signed/certified release.

The first GitHub run of the publication checkpoint built successfully but exposed
a test-cleanup race in the Tartarus follow-bank checkbox UI test: reaching WPF
dispatcher idle did not mean the async selection handler had finished saving its
temporary profile. The test now observes each bank's completed-save status before
continuing or deleting its fixture directory. No application behavior was changed.
After this test-only correction, the Release solution also built with zero
warnings/errors and all 925 tests passed. The affected UI test passed 10 additional
consecutive Release runs, and the formatting check remained clean.

### First-milestone audit follow-up (local only)

The clean `47c3e925f739afeb434bfd3b2b8478186f8a764e` source checkpoint also passed
[Windows CI run 35658363668](https://github.com/TerkWerX/TAPPY/actions/runs/35658363668),
including restore/build/tests, publish and fresh-extraction readiness, and the
tracked-source cleanliness check. Its local package is retained under
`artifacts/site-sync-20260921/package-audit/` with `source.dirty: false`.

Audit found that the package manifest's recursive lock-file scan included an
ignored `tmp/TartarusIndicatorCheck` experiment. This was metadata contamination,
not an extra shipped executable: the payload allowlist still contained only
Tappy.exe and its two declared runtime JSON files. `PortableBuildInputs.ps1` now
limits lock provenance to the 15 projects declared in `Tappy.slnx`, rejects missing
projects/locks and out-of-repository paths, deduplicates and sorts the result, and
records the solution and packaging scripts as build inputs. Seven isolated
PowerShell regression checks pass; these are separate from the 925 .NET tests.

The corrected local packaging run again built with zero warnings/errors, passed
all 925 tests, and passed all four readiness checks in both the published directory
and fresh ZIP extraction with zero injected input. Its manifest is at
`artifacts/milestone-audit-20260921/package/`; it correctly says `source.dirty: true`
because this follow-up was uncommitted when built. It is superseded by the clean
September 22 local checkpoint above, not relabeled. All three historical payload hashes are
identical to the clean checkpoint above. No app behavior, hardware configuration,
hosted website, or Tippy file changed in this follow-up. Exact hashes and remaining
gates are summarized in [the milestone audit](FIRST_MILESTONE_AUDIT.md).

## 2026-09-20 source-tree verification (historical checkpoint)

Environment: Windows NT `10.0.26200.0`, x64, .NET SDK `10.0.401`; product projects
target .NET 8. The verification was run in Release configuration. This supersedes
the 2026-09-07 snapshot below, which predates the K15/Targus device-tab work, Akai
Fire support, the Fire OLED (logo/status/scrolling wordmark), the Fire Modes/Bank
LED indicator, LED animations (including the multi-device shared-canvas milestone),
and several theme-readability fixes — all added since.

| Check | Result | Evidence boundary |
|---|---:|---|
| `dotnet build Tappy.slnx -c Release` | Passed; 0 warnings, 0 errors | Current local source tree |
| `Tappy.Core.Tests` | 146 passed, 0 failed | Deterministic platform-neutral behavior, including exclusive-input safety policy, explicit cleanup-dispatch results, immutable action sequences, profile/layout round-trip, MIDI parsing, OSC encoding, action-output press/release/Rehearsal routing, Fire OLED font/logo/scroll rendering, and LED effect math |
| `Tappy.Windows.Tests` | 279 passed, 0 failed | Keyboard/G13/MIDI packet parsing and providers, exact G13 lighting isolation, duplicate-startup-arrival suppression, ContainerId grouping, output and lifecycle seams, Tartarus indicator sync, filter-protocol/device-session/grouped two-phase coordinator cases using deterministic/native-boundary fixtures |
| `Tappy.App.Tests` | 369 passed, 0 failed | Keyboard/G13/MIDI selection and routing, persistent freeform controller layouts, group selection/coloring, model-aware lighting palettes and photo locators, assignment editing, theme readability (including ComboBox item templates), profile round-trip, lifecycle/fault cleanup with fake providers/output, Fire OLED welcome-sequence/mode playback, Fire bank/LED-indicator sync, and multi-device shared-canvas LED animation playback |
| `Tappy.InputBroker.Tests` | 16 passed, 0 failed | Bootstrap SID/key refusal, protected pipe ACL, bounded HMAC framing, modification/key/replay/reserved/size rejection, real local named-pipe handshake, and status-only command boundary |
| `Tappy.G13Hil.Tests` | 25 passed, 0 failed | Finite state machine, retriable operator slips, physical-stick perpendicular crossings, explicit-arm/argument refusal, exact-device gating, interruption handling, and aggregate/redacted evidence contract |
| `Tappy.OutputWitness.Tests` | 62 passed, 0 failed | Exact-arm refusal, finite focused-console make/repeat/break, controller-output-only and controller-held-unplug state machines, quiet/post-release observation windows, aggregate-only evidence, cleanup, and privacy boundaries |
| Current automated total | 897 passed, 0 failed | Core 146 + Windows 279 + App 369 + Input Broker 16 + G13 HIL tool 25 + Output Witness 62 |
| `dotnet list Tappy.slnx package --vulnerable --include-transitive` | Exit 0; no known vulnerable packages reported in all 15 projects | Point-in-time NuGet advisory data from `nuget.org`; not a complete security audit |
| `dotnet format Tappy.slnx --verify-no-changes --no-restore` | Passed | 301 pre-existing whitespace-only violations (accumulated across the features listed above) were mechanically auto-fixed via `dotnet format Tappy.slnx --no-restore` first, then the full build/test suite above was re-run and stayed green before this verify-only pass was recorded |

### 2026-09-07 source-tree verification (superseded)

| Check | Result | Evidence boundary |
|---|---:|---|
| `dotnet build Tappy.slnx -c Release` | Passed; 0 warnings, 0 errors | Current local source tree |
| `Tappy.Core.Tests` | 58 passed, 0 failed | Deterministic platform-neutral behavior, including exclusive-input safety policy, explicit cleanup-dispatch results, immutable action sequences, profile/layout round-trip, MIDI parsing, OSC encoding, and action-output press/release/Rehearsal routing |
| `Tappy.Windows.Tests` | 135 passed, 0 failed | Keyboard/G13/MIDI packet parsing and providers, exact G13 lighting isolation, duplicate-startup-arrival suppression, ContainerId grouping, output and lifecycle seams, plus 20 filter-protocol, device-session, and grouped two-phase coordinator cases using deterministic/native-boundary fixtures |
| `Tappy.App.Tests` | 109 passed, 0 failed | Keyboard/G13/MIDI selection and routing, persistent freeform controller layouts, group selection/coloring, model-aware lighting palettes and photo locators, assignment editing, theme readability, profile round-trip, and lifecycle/fault cleanup with fake providers/output |
| `Tappy.InputBroker.Tests` | 16 passed, 0 failed | Bootstrap SID/key refusal, protected pipe ACL, bounded HMAC framing, modification/key/replay/reserved/size rejection, real local named-pipe handshake, and status-only command boundary |
| `Tappy.G13Hil.Tests` | 25 passed, 0 failed | Finite state machine, retriable operator slips, physical-stick perpendicular crossings, explicit-arm/argument refusal, exact-device gating, interruption handling, and aggregate/redacted evidence contract |
| `Tappy.OutputWitness.Tests` | 62 passed, 0 failed | Exact-arm refusal, finite focused-console make/repeat/break, controller-output-only and controller-held-unplug state machines, quiet/post-release observation windows, aggregate-only evidence, cleanup, and privacy boundaries |
| Current automated total | 405 passed, 0 failed | Core 58 + Windows 135 + App 109 + Input Broker 16 + G13 HIL tool 25 + Output Witness 62 |
| `dotnet list Tappy.slnx package --vulnerable --include-transitive` | Exit 0; no known vulnerable packages reported in all 14 projects | Point-in-time NuGet advisory data from `nuget.org`; not a complete security audit |
| `dotnet format Tappy.slnx --verify-no-changes --no-restore` | Passed | Current local source tree |

The automated slice covers explicit neutral-state gating plus
select/identify/release/confirm activation;
scan-code plus E0/E1 identity; make, break, repeat, simultaneous and multi-session
state; unselected and self-injected input rejection; reference-counted held output;
frozen release context; disconnect, lifecycle, profile-swap, and emergency cleanup;
truthful latching and re-arm refusal when an owned-output release is rejected;
bounded native message-host shutdown; optional G13-capability fault isolation;
serialized input/disposal and conservative unclean-session recovery;
recursion/depth/rate guards; immutable profile round-trip and isolation; raw-path
redaction; the app's safe F13-F24 milestone path; the searchable keyboard assignment
catalog with more than 1,500 direct/modifier choices; tap, held, and release-trigger
assignment projection; bounded multi-step action schema and MIDI/OSC syntax/packet
contracts; action-output press/release/Rehearsal routing; identification-time WPF key handling;
live automation names; ordered deferred visual transitions; a truthful quick-tap
illumination pulse; bounded backlog compaction with final-state preservation;
presentation-mode minimums; and high-contrast theme
precedence. Added coverage proves authoritative keyboard ContainerId grouping and
the dedicated G13 decoder/provider/App path, including exact identity, `C232`
exclusion, all code-defined controls, simultaneous state, profile round-trip, and
fail-safe cleanup. The G13 locator tests also prove that all 39 supported controls
have unique bounded hotspots, unknown identities receive no photo, and grid clicks
plus physical presses reference the same visual state. Those are code tests, not
physical G13 control or hotspot-alignment evidence.

The Output Witness tests cover its narrow allowlist, explicit acknowledgments,
aggregate-only evidence, exact selected-output cardinality, source repeat,
controller-output-only operation, negative source-key guarding, and post-condition
drains. They do not provide physical-device attribution or replace the attended
operator record.

The app suite also asserts that both standard theme palettes provide at least 4.5:1
ComboBox and disabled-button text/background contrast, that High Contrast uses
Windows system colors, that the device dropdown overrides the global TextBlock
foreground which made unselected device names unreadable during the first attended
T01 attempt, that the expanded assignment results are virtualized and searchable,
and that long control/Rehearsal labels wrap rather than clip. After the first
expanded-editor visual pass exposed pale inherited text on native white list and
selector surfaces, dedicated assignment-list resources were added: standard-theme
title, description, and selected-row pairs are now mechanically held to at least
7:1 contrast, while High Contrast routes through Windows system colors. The action
tabs now bind explicit header foreground/background brushes, and the tab content,
result count, and sequence list bind explicit dark-panel or assignment-list
surfaces rather than inheriting colors from native WPF controls.

The build above validates the current source tree. Source, documentation, and CI are
authorized for the public repository. Clean-checkout CI and every local package run
must generate their own revision/payload manifest; tracked docs intentionally do not
duplicate a commit ID that would become stale when the record itself is committed.

## September 20 local portable checkpoint (historical)

The 2026-09-20 checkpoint (`artifacts/packages-20260920-doc-sync/`) was built from
the current dirty local worktree (commit `c0cf135`, the tip at the time; `source.dirty:
true` since this session's changes are uncommitted). It ran all 897 tests, recorded
every package lock, verified the allowlisted payload, and executed both the actual
published `Tappy.exe` and a fresh copy extracted from the portable ZIP. Each
readiness run passed `controller-registry`, `profile-round-trip`,
`rehearsal-no-output`, `joyride-rehearsal`, and `tappy-doctor`, with `injectedInputCount: 0`.
`Tappy-0.1.0-Portable-x64.zip` SHA-256 `B6A6CB53D4E199888925043C334ED2631205212FA7A7BD8354DCB84CBF852D27`;
extracted `Tappy.exe` SHA-256
`E394A7F507916273814185D68EAC8E8D0323156620440E260290B929D05947ED` — identical to
the checkpoint built minutes earlier for the multi-Fire animations feature
(`artifacts/packages-20260920-multi-fire-animations/`), confirming the intervening
`dotnet format` whitespace pass touched only test/tool files, not the shipped
product assemblies.

The generated manifest is authoritative for the exact source revision, payload
paths/sizes/hashes, archive hash, toolchain, and unsigned status. A passing local
readiness artifact is not an authorized software release. This predates the
multi-Fire shared-canvas LED animation feature's own physical hardware confirmation,
which was performed against the earlier `20260920-multi-fire-animations` checkpoint
directly (see [D-032](DECISIONS.md#d-032--any-number-of-confirmed-led-grid-controllers-can-share-one-animations-canvas)),
not this later doc-sync rebuild.

## Physical and manual evidence

Completed G13 held-unplug, reconnect, Emergency-stop recovery and sleep-presentation
observations are reconciled in the [hardware evidence index](HARDWARE_EVIDENCE_INDEX.md).
The associated attended TESTBED record supplies the physical source attribution
that its output-only JSON intentionally cannot provide. Those successful tests
are retained; they are not scheduled again merely because a summary was stale.

The finite attended procedure is recorded in
[`FIRST_MILESTONE_OPERATOR_RUN.md`](FIRST_MILESTONE_OPERATOR_RUN.md). It separates
the binding one-Targus milestone witness from broader K15/Tartarus/G13 Passport and
HIL promotion. Copy the
[`attended evidence template`](FIRST_MILESTONE_RECORD_TEMPLATE.md) into the ignored
run directory; the procedure and blank template are not evidence that any step
passed.

No complete Controller Passport or Targus T01–T12 record was found in the reviewed
evidence. There are genuine attended device checks in the model-specific notes and
owner feedback; they must not be described as if no physical testing has happened.
The exact G13 has finite input and mapped-output records. Later September 16
`controller-basic` and `controller-held-unplug` JSON records both report Passed:
every assertion true, exactly one F24 down/up, zero guard-key events and final
output released. Their SHA-256 values are recorded in the milestone audit. They
explicitly claim **no device-source attribution**, so physical ordering/device
attribution still comes from attended observations, not the JSON alone.

These records do not promote an entire model or replace an attributable Raw Input
numpad run. The milestone still needs scoped keyboard-slice evidence for any
unrecorded make/break, simultaneous input, mapping, pass-through, profile reload,
emergency recovery and held-unplug requirements. The wider list below is the
eventual compatibility/release matrix, **not** an instruction to repeat completed
G13 work or make every release check a prerequisite for the first milestone:

- make/break illumination, OS repeat, rollover/ghosting, simultaneous-state truth,
  Num Lock variants, reconnect identity, and identical-device selection;
- original-key pass-through in a harmless target application;
- normal F13-F24 output beyond the passing G13 G1-to-F24 path, self-injection
  behavior, unplug-while-held release, the global emergency chord, and mouse/tray
  recovery;
- Windows lock/unlock, suspend/resume, orderly shutdown, multi-monitor/DPI behavior,
  theme/high-contrast accessibility, and input-to-output latency targets.

The historical September 2 schema-3 descriptor-only `Tappy.DeviceProbe` completed with exit code 0.
It reported eight logical controllers: seven keyboard groups and one
supported-controller group. The attached, user-identified Freewolf K15 candidate is one authoritative
ContainerId group at VID `1A2C`/PID `2D43`, with four Raw Input keyboard interfaces
and distinct reported total-key capabilities of 56 and 264. The user-identified
Targus numberpad candidate is one `05A4:9862` keyboard interface with reported total
264. Windows identifies the Razer Tartarus at `1532:0201`; Tappy groups its two Raw
Input keyboard interfaces and reports total 264. Windows exposes additional
Tartarus mouse, consumer-control, system-control, and vendor-HID collections outside
the current generic keyboard provider. The physical Logitech G13 is exactly one
`046D:C21C`, `FF00:0000` ContainerId group with one interface and 39 code-defined
controls. `046D:C232` does not appear because it is the excluded G HUB virtual
keyboard, not G13 identity.

The probe registered no input, opened no reports, captured no control activity, and
printed no raw paths or ContainerIds. These are Enumerated/code-supported facts only:
they establish neither K15/Targus/Tartarus key behavior nor G13 button/stick
behavior, mappings, unplug recovery, image identity, Functional status, or Verified
support. Follow
[`HARDWARE_TEST_STATION.md`](HARDWARE_TEST_STATION.md) before promotion.

`Tappy.G13Hil` now provides a finite, explicitly armed aggregate verifier for all 39
code-defined controls, simultaneous groups, transition balance, and duplicate
suppression. Its 25 deterministic tests pass. On 2026-09-07 the exact attached
`046D:C21C`, `FF00:0000` G13 completed the armed live run with all aggregate
assertions true, 78 completed control cycles, 95 balanced accepted presses/releases,
and zero unexpected, duplicate, unbalanced, disconnect, fault, or lifecycle events.
The evidence SHA-256 is
`54CE558B9180D541E647D745C214CA778882D0B8C03815B7ED751AB7EE023A86`.
This input-functional record does not advance the G13 beyond code-supported by
itself. See the
[G13 support boundary](LOGITECH_G13.md).

The separate schema-2 `controller-basic` Output Witness then exercised the real
Tappy application with confirmed physical G13 G1 mapped to hold F24 until release.
After the operator verified G1 tile/photo response in Rehearsal and deliberately
enabled normal output, the finite armed run passed every assertion: one F24 down/up,
zero NumPad1 guard events, zero duplicate/unbalanced output, final output released,
a completed 2,012 ms quiet window, no reader fault, and completed cleanup. The
evidence SHA-256 is
`8D1AA1A6F25A5FC197A5D9FA79007C81017453D6B0B2CDED15323CAF60F5E84A`.
The JSON claims no device-source attribution or compatibility tier; the operator
record supplies only the narrow G13/G1 attribution. Pass-through and recovery gates
remain pending.

## Static identity and privacy audit

A case-insensitive source-tree scan (excluding build output, artifacts, and the
separately managed `PAD IMAGES` tree) found no Tippy executable/data/profile/
installer identity, old installer GUID, old mutex, or old Tippy URL in Tappy runtime
or packaging values. The canonical Tappy values agree across
`eng/product-identity.json`, Windows constants, tests, and installer scaffolding.

Occurrences of `Tippy` or `pedal` are intentional and limited to the kickoff/source
specifications, the read-only reuse map and architecture provenance, coexistence or
non-reuse warnings, the README sister-project acknowledgement, and negative identity
assertions in tests. They are documentation/test context, not executable identity.
No identity correction was required.

The same audit found no telemetry or upload implementation. Normal diagnostics are
aggregate-only; raw device paths are converted to sanitized fingerprints at the
Windows boundary and are covered by redaction tests.

Repository visibility, approved in-app artwork and the September 21 Tappy website
deployment are authorized; no public software license has been granted. The old
September 2 website 404 result is historical: the live `/tappy/` payload was verified
at the publication checkpoint. Packaged release and signing remain separate owner
decisions, and that deployment grants no ongoing permission for unrelated hosting
changes.

An owner-authorized internal donor audit found no reusable G13 or SpacePilot
implementation. No donor code, repository history, or logs were copied. The Tappy
G13 path was independently implemented from the public sources recorded in
[`LOGITECH_G13.md`](LOGITECH_G13.md) and project-owned design.

## Optional exclusive-input evidence boundary

Twelve deterministic Core cases currently prove the accepted activation policy:
primary and secondary roles must be distinct and unambiguous; recovery paths,
administrator consent, HVCI, production trust, normal boot configuration, current
heartbeat, and both driver acknowledgements are mandatory; protected-application
activity refuses activation. Twenty Windows cases freeze unique read/write
buffered control codes, watchdog bounds, protocol versioning, wire layout, two-phase
multi-interface role acknowledgement, and ordered bounded event-batch rules. Sixteen broker cases
exercise user/key validation, pipe ACLs, HMAC/replay/size rejection, a real local
pipe exchange, and the status-only command boundary.

Those tests are contracts, not runtime driver evidence. An unsigned SYS/INF/CAT lab
scaffold now builds with WDK code analysis clean, but it has never been installed or
loaded. A status-only broker executable builds and self-tests, but no service,
installer feature, or exclusive-input UI is installed. No
test-signing, Driver Verifier, HVCI, HLK, anti-cheat, upgrade/rollback, Safe Mode, or
watchdog-kill physical run has occurred. The effective mode therefore remains
pass-through. The complete gates are in
[`EXCLUSIVE_KEYBOARD_INPUT.md`](EXCLUSIVE_KEYBOARD_INPUT.md) and
[`DRIVER_SIGNING_AND_RELEASE.md`](DRIVER_SIGNING_AND_RELEASE.md).

## Next milestone

Use the single-interface Targus numberpad as the simplest first Raw Input/manual
vertical-slice witness, then test the K15 and Tartarus through the same app workflow.
Preserve the existing passing G13 aggregate records; do not repeat a good physical
result merely to collect another trace.
Complete Controller Passport/HIL input and pass-through checks before promoting any
device. Re-run the
portable audit and clean-checkout CI after substantive runtime changes, and repeat
dependency advisory checks at release checkpoints. Use only the individually
approved model-specific assets in `ASSET_INVENTORY.md`; unreviewed references remain
excluded. The owner deferred physical testing during the September 21 audit, so no
new input capture or normal-output witness was armed. The next attended session
should follow the updated T01–T12 runbook, including remembered reconnect and the
Targus's real Num Lock limitations.
