# Tippy-to-Tappy parity matrix

Status values are `Implemented`, `First-slice`, `Code-supported`, `Planned`,
`Deferred`, or `Hardware evidence required`. "Source" records conceptual
provenance, not a runtime dependency; Tappy does not reference the Tippy working
tree.

Evidence snapshot (2026-09-21): the Release solution build has zero warnings/errors and all 925
current automated tests pass (Core 151, Windows 279, App 392, Input Broker 16, G13
HIL tool 25, Output Witness 62). The
last clean-source portable checkpoint includes the Akai Fire/APC MINI providers, the
Fire OLED and bank-LED indicator, and multi-device shared-canvas LED animations, and
passes both published/extracted readiness audits. Exact evidence boundaries are in
[`TESTING.md`](TESTING.md).
The complete Targus first-milestone record remains pending. Historical G13 evidence
includes finite input, normal output, and held-unplug output witnesses, without
promoting the full device or proving the current Raw Input numpad slice. See the
[requirement-by-requirement audit](FIRST_MILESTONE_AUDIT.md).
The finite attended run and its narrow-versus-promotion boundary are defined in
[`FIRST_MILESTONE_OPERATOR_RUN.md`](FIRST_MILESTONE_OPERATOR_RUN.md); publishing the
procedure does not advance any hardware tier.

| Capability | Status | Source / Tappy adaptation | Automated evidence | Remaining evidence or work |
|---|---|---|---|---|
| Multiple physical controllers | First-slice | Independent tabs, confirmed per-device sessions, shared owned output, remembered reconnect, protected typing keyboard | `MultiDeviceWorkspaceTests`, `StartupWorkspaceTests`, `RememberedReconnectTests`, `TypingKeyboardProtectionTests` | Attended Targus/two-Fire use is recorded; complete finite identical-device/rebind and Passport evidence remains open |
| Configurable independent layers | First-slice | Variable-length schema; bank picker and fixed/next/previous/toggle commands, including explicit target tabs | `BankControlTests`, `CrossControllerBankTests`, `RazerTartarusTests` | Portable layer preview and momentary/one-shot layers |
| Portable layer save/load/copy | Planned | ControlId compatibility rather than control count | Compatibility validator planned | Preview UI and differing-layout tests |
| Keyboard keys and chords | First-slice | Native searchable editor with named Windows actions, direct keys, media/browser keys, and generated modifier combinations | More than 1,500 catalog choices validated against the complete Windows output translation contract; balanced chord engine tests | Physical output-witness checks and future locale/scan-code choice refinements |
| Keyboard sequences/text/timed recording | First-slice | Ordered steps, Unicode output, reopen/edit/apply without losing the existing assignment | Immutable snapshot, ordered routing, `KeyboardAssignmentEditorTests`, bounded-execution tests | Timed input recorder |
| Mouse/program outputs | First-slice | Marked mouse injection and current-user shell launch | Schema/editor validation plus owned scheduler cleanup | Physical output checks and richer drag/path picker UI |
| PowerShell 5.1/7 output | First-slice | Hidden `-NoProfile -NonInteractive`; no elevation or policy bypass | Host/sequence validation and bounded scheduler | Physical command test in a disposable target and captured stdout/error UX |
| MIDI/OSC output and presets | First-slice | WinMM short messages and model-specific SysEx lighting/OLED transport; typed OSC/UDP packets | MIDI range/packing/SysEx buffer lifetime, OSC encoding, editor and routing tests | Complete endpoint HIL, reusable presets, and general test-send UI |
| Virtual Xbox output | Deferred | Optional adapter, never bundled driver | None | Driver review and real output evidence |
| Variables and previews | Planned | `{control}`/`{layer}` native vocabulary | Parser tests planned | Manager UI |
| Press/release/run-once/hold | First-slice | Frozen execution leases and held ledger; editor exposes press/release/held behavior for all current step types | Press/release/chord/action-sequence/cleanup plus editor-projection tests | One-dialog independent press and release sequence editing |
| Repeat/toggle/tap/double/long | First-slice | Bounded repeat-while-held exists; gesture engine remains planned | Repeat classification and sequence routing tests | Toggle/double/long gesture/conflict UI and timing tests |
| Momentary/one-shot layers, dual role | Planned | Bank set/next/previous/toggle is already implemented; temporary layer ownership remains separate | Bank-control tests do not establish momentary/dual-role behavior | Engine/UI/conflict tests for temporary layers and dual role |
| Cross-device chords | Planned | Explicit additive/consuming policy | Model tests planned | Visible consuming delay and HIL |
| Same-controller input combinations | First-slice | Selected physical controls create consuming combination assignments; combinations can target another controller's banks | `CombinationTests`, `ControllerCombinationTests`; attended numpad-to-Tartarus bank use | Chord members spanning separate physical controllers remain planned |
| Ordered/leader sequences | Planned | Stable ControlId histories, bounded/opt-in only | None | Privacy-safe capture and engine |
| Reference-counted shared held output | First-slice | Keyboard ledger plus action-execution ownership | Shared-owner and release tests; held MIDI notes synthesize note-off | Cross-sequence mouse/MIDI reference counts and gamepad expansion |
| Cleanup on unplug/lifecycle/emergency | First-slice | One owner-release path for keyboard and action scheduler | Disconnect/profile/emergency/action-sequence tests | Physical lock/suspend/unplug HIL |
| Freeze key-down context through release | First-slice | New immutable execution lease | Mid-hold profile/layer tests | Application-scene coverage |
| Foreground application scenes | Planned | Resolve only on input, no polling | Interface/model tests planned | Full scene editor and Windows tests |
| Permission-gated application discovery | Planned | Local installed/Start Menu/visible process review | None | Implement; no documents/history/data |
| Windows/application catalogs | First-slice | Native searchable Windows/key catalog with virtualized results and more than 1,500 choices; Tippy's catalog organization was deliberately adapted | Catalog count/category/key-contract/search UI tests | Port and review the 557-command application-specific catalog |
| MIDI/OSC setup and variable manager | First-slice | Per-assignment MIDI device and OSC endpoint fields | Enumeration/parser/packet/editor tests | Reusable named presets, test-send controls, and variables |
| Rehearsal Mode | First-slice | Mapping path runs with output suppressed | Core/App tests plus current published/extracted-package smoke with zero injected input | Physical visual check |
| Emergency stop and output bounds | First-slice | Unique hotkey plus mouse/tray commands; depth/rate, 500-step, 30-second, and 20-second-repeat limits | Safety and action-routing tests | Native-output race fixture plus hotkey conflict/physical recovery test |
| Tray/background/startup | First-slice | Unique tray identity and recovery; startup deferred | App compiles; no automated tray interaction test | Tray/background manual test; startup settings UI |
| Themes and responsive modes | First-slice | Family tokens plus owner-approved Tappy brand assets in the Tippy header/splash/About scheme | App tests cover mode minimums, live automation names, branding resources, icon frames, and high-contrast theme precedence; WPF resources compile | Manual light/dark/high-contrast, DPI, icon, and layout-mode accessibility checks |
| Backups/rollback/portable/recovery | First-slice | Atomic profile, LKG/quarantine; isolated smoke root | Store tests plus published/extracted profile round-trip smoke | Full UI and crash-recovery workflow |
| Updates without telemetry | Deferred | Future Tappy-only opt-in endpoint | None | Public release authorization |
| Immutable snapshots/migrations | First-slice | Versioned immutable profiles with legacy normalization and model-layout migrations | Deep action-sequence/combination snapshots, round-trip, corrupt isolation and layout migration tests | Explicit migration fixtures for future versions |
| Live diagnostics/overlay | First-slice | Aggregate selected-device state with ordered bounded visual delivery | Redaction/state, quick-tap pulse, FIFO, and backlog-compaction tests | Overlay and bounded armed samples |
| Tappy Doctor | First-slice | Headless readiness runner implemented | Current clean post-provider published-directory and fresh-ZIP runs passed all four checks with zero injected inputs | Full interactive Doctor |
| Controller Passport/HIL | Hardware evidence required | General station plan, finite G13 input verifier, and focused-console output witness, including controller-output and controller-held-unplug scenarios | 25 G13-verifier plus 62 output-witness state-machine/refusal/evidence tests; passing physical G13 input-functional and one-control mapped-output records | Attended G13 recovery checks, Targus milestone record, and full controller Passport/pass-through/latency HIL |
| Signed data-only controller packs | Planned | New extension/schema/trust store | Fixture only | Auth/sign/install/catalog implementation |
| Raw keyboard provider | First-slice | Scan/E0/E1/device identity, dedicated message thread, ContainerId grouping, exact keypad models and Num Lock variants | Normalizer/provider contracts, `TargusLayoutTests`, `MicrosoftNumberPadRuntimeTests`, `RazerTartarusTests` | Complete finite per-device make/break, rollover, pass-through, reconnect, and cleanup record; spot checks are not a Passport |
| Logitech G13 vendor-HID provider | Hardware evidence required | Exact `046D:C21C`, `FF00:0000` provider; `C232` excluded; fixed 39-control model, stable tile grid, and separate live photo locator | Decoder/provider/App tests, exact 39-hotspot catalog and shared-state tests, 25 finite-verifier tests, a passing physical 39-control input-functional record, and a passing G1-to-F24 output witness | Complete attended unplug/reconnect/emergency/lifecycle and broader Passport/pass-through HIL; the narrow records alone are not a promotion pass |
| Learned raw-HID provider | Planned | Core has a discrete provider seam with no fixed 32-control cap; App composes keyboard, G13 and WinMM MIDI, not a general HID plug-in | Interface and exact-provider composition tests | Generic identity, learner, report schema and real-device tests |
| MIDI/encoder/joystick triggers | First-slice | WinMM notes/programs/CC directions and Fire relative/touch encoders enter the ordinary assignment engine; model-specific visual calibration is saved | Provider/runtime/calibration tests and attended APC MINI/Fire checks | Finite per-device HIL; general analog output transforms, SysEx input/clock and joystick providers |
| Data-driven controller layouts | First-slice | Generic learned grid and exact-model G13, APC MINI, Fire, Targus, Microsoft and Tartarus layouts; freeform positions, dimensions, group movement, zoom, Fit/Fill and saved photo-pane width | Profile round-trip above 100 controls, model identity/hotspot tests, layout persistence, group movement and bulk resize tests | Additional reviewed models, physical Passports, and broader responsive/DPI verification |
| Batch/drag/compare/learn-all/search | First-slice | Marquee/check-box selection, group movement/resizing/coloring, assignment reopening, searchable action catalog | Main view-model and assignment-editor tests | General batch mapping, layer comparison and guided all-control learning |
| Source behavior/rollover/conflict pages | First-slice | Pass-through truth and live simultaneous state | State/repeat/simultaneous tests | Dedicated rollover/conflict screens and HIL |
| Signed per-device keyboard suppression | Planned | Owner-approved optional KMDF filter plus restricted LocalSystem broker; primary-keyboard protection UI exists, but current behavior remains pass-through | Deterministic policy, wire/grouped-coordinator, status-only broker/IPC and typing-protection tests; unsigned scaffold builds | Stable filter binding, signed-client verification, broker control commands, dedicated-host HVCI/Verifier/HLK, Microsoft signing, recovery and anti-cheat matrices |
| Usage heatmaps | Deferred | Local-only ControlId counts, disabled by default | None | Privacy review and opt-in UI |
| Tappy branding/artwork | First-slice | Owner-approved tattooed-hand brand set and selected model-specific locators; September 21 approval covers named newer controller derivatives | Exact brand hashes, icon frames, embedded-resource/model/hotspot tests; raw `PAD IMAGES` remains excluded | Broad DPI/theme review and approval/evidence for any additional art; photos never establish hardware compatibility |
