# Changelog

Notable changes to Tappy are documented here.

## Unreleased

### Fixed — local release hardening, September 27

- Stop outputs before exit persistence; remove the pending-zoom dispatcher deadlock
  on Windows shutdown and preserve recovery markers after failed saves/cleanup.
- Offer a default-safe cancel/retry choice when normal exit cannot save all edits
  or confirm output release. One failing tab no longer skips the remaining tabs.
- Require deliberate controller confirmation after an unclean session or recovered
  profile while retaining assignments and healthy reconnect behavior.
- Report manual profile/animation save failures without crashing the editor;
  preserve the good animation backup and refuse destructive saves when neither
  existing copy is readable. Validate malformed window settings before restoring.
- Correct stale Fire OLED diagnostic claims and add an explicit CI formatting gate.
  See [the review](docs/RELEASE_HARDENING_2026-09-27.md) for 958 passing tests and
  the unchanged hardware, signing and certification boundaries.

### Added

- A local-only, self-contained keypad verification kit with a hash-checking unarmed
  preflight, explicit attended arming, and automatic exit-code/evidence summaries.
  Preparing it does not start Tappy input, change profiles, or contact TESTBED.
- A reconciled hardware-evidence index credits completed G13 held-unplug,
  reconnect and Emergency-stop observations separately from the remaining
  representative Raw Input keypad checks.

- Initial local `0.1.0` architecture and first-milestone implementation work.
- Honest Device-aware pass-through Raw Input design with separate requested and
  effective source modes.
- Privacy-first physical controller identity and support-output rules.
- Platform-neutral controller, control, layer, binding, layout, state, safety, and
  profile boundaries.
- A first Raw Input keyboard vertical slice, Rehearsal Mode, tagged SendInput output,
  held-output cleanup, emergency stop, profile persistence, and portable smoke audit.
- Deterministic Core, Windows, and App suites pass with zero Release-build warnings
  or errors; exact checkpoint counts and package results live in the testing record.
- A testing/evidence record that keeps automated results separate from unverified
  physical hardware, accessibility, latency, and packaged-artifact claims.
- Authoritative Windows ContainerId grouping: the attached Freewolf K15 now appears
  as one four-interface `1A2C:2D43` logical keyboard controller instead of four
  selectable interfaces.
- Descriptor-only inventory for the attached, user-identified Targus numberpad
  candidate (`05A4:9862`, one keyboard interface) and Windows-identified Razer
  Tartarus (`1532:0201`, two grouped keyboard interfaces), without promoting either
  to a functional support tier.
- A dedicated Logitech G13 input path for the exact physical `046D:C21C`,
  `FF00:0000` vendor-HID collection, with strict report validation, 39 code-defined
  controls, a stable code-rendered tile grid, provider-specific profile round-trip, and safe
  lifecycle/unplug/fault cleanup. The `046D:C232` G HUB virtual keyboard is excluded.
- Schema-3 descriptor inventory and an explicitly armed, finite G13 HIL verifier.
- A bounded ordered visual-transition buffer plus a truthful, minimum-duration
  illumination pulse so a quick make/break cannot disappear before WPF renders;
  overflow compaction preserves final physical states without delaying input/output.
- A synchronized pre-arm keyboard-neutrality guard prevents a held key's autorepeat
  from masquerading as the deliberate identification press.
- Cleanup dispatch results are now explicit. A rejected owned-output release latches
  a truthful Needs-attention state, forces Rehearsal Mode, and blocks re-arming until
  restart instead of claiming cleanup succeeded.
- A finite, explicitly armed focused-console Output Witness records aggregate-only
  evidence for Rehearsal suppression, normal F13-F24 output, source pass-through,
  and held-controller unplug cleanup without claiming device attribution.
- An attended first-milestone operator runbook binds that witness to one deliberately
  identified Targus numberpad while keeping K15, Tartarus, and G13 promotion separate.
- A privacy-bounded attended-record template keeps T01-T12, package/profile hashes,
  witness attribution, recovery, and closeout evidence explicitly pending until a
  human performs and reviews the physical run.
- Raw Input startup/shutdown is serialized and bounded, optional G13 registration
  failure no longer poisons keyboard capture, G13 interface membership changes disarm
  visibly, and disposal cannot race a stale input into new output.
- Cleanup failure now preserves the unclean-session marker, global-hotkey conflicts
  survive later status updates, and a refused Normal-mode request snaps the UI back
  to the effective Rehearsal state.
- Controller and output-key ComboBoxes now use explicit theme-aware item text instead
  of inheriting light app text onto the native white dropdown surface. Dark/light
  contrast and High Contrast system-color routing have deterministic regression tests.
- A shared button template keeps disabled actions visibly labeled instead of
  rendering a blank white bar. Controller tiles are wider/taller with smaller,
  wrapped labels, and the safety-critical Rehearsal label now wraps instead of clipping.
- Current deterministic results: Core 31, Windows 99, App 55, G13 HIL tool 23,
  and Output Witness 53 tests pass (261 total) with a zero-warning, zero-error
  Release build.
- A locked restore, formatting verification, and all-project dependency advisory
  query pass; NuGet reports no known vulnerable packages in the current twelve-project
  solution. This is an advisory checkpoint, not a complete security audit.
- A clean committed-source portable audit passes the three-file payload allowlist,
  all 261 tests, published and freshly extracted readiness smoke checks, twelve package
  lock records, and zero injected input. The artifact remains an unsigned local
  checkpoint, not a public release.
- A controller-native action-sequence profile schema and editor now combine up to
  500 ordered keyboard, Unicode text, delay, mouse, launch, PowerShell, MIDI, and OSC
  steps. Sequences support press, release, held-cleanup, and bounded repeat behavior.
- Windows MIDI output uses the local `winmm` short-message API with explicit device
  selection and strict note/CC/program validation. OSC output builds padded, typed
  packets and sends only to the host and UDP port entered in the assignment.
- The background action scheduler never blocks Raw Input, tags its keyboard/text/mouse
  injection, caps a sequence pass at 30 seconds and repeating output at 20 seconds,
  and joins emergency, unplug, lifecycle, profile-change, and fault cleanup through
  the same owned-output boundary.
- Current deterministic results: Core 46, Windows 103, App 72, G13 HIL tool 23,
  and Output Witness 53 tests pass (297 total).
- Assignment-editor tab headers now use an explicit custom header template instead
  of relying on the native WPF tab renderer to inherit foreground colors. Selected,
  unselected, hovered, focused, disabled, and High Contrast labels retain readable
  foreground/background pairs. The tab content, result count, and sequence list also
  use explicit high-contrast surfaces.
- The G13 keeps its clean 39-control assignment grid beside a non-interactive,
  owner-supplied device photo. Selecting a grid square or pressing its physical
  control illuminates the same photo hotspot; simultaneous physical controls can
  illuminate together. Exact provider/VID/PID matching prevents artwork guessing.
- The owner-approved tattooed-hand Tappy brand set now follows the sister Tippy
  placement scheme: single-letter hand plus wordmark in the main header and the full
  Tappy hand on the splash and About surfaces.
- A reproducible multi-size Windows icon generated from the tattooed `T` hand now
  identifies the executable, application windows, taskbar, and notification area.
- Exact Logitech G13 lighting now writes the physical `046D:C21C` interface's
  five-byte `0x07` RGB feature report. The broad Logitech SDK path was removed after
  it recolored the protected G910; the owner then confirmed a purple G13 change while
  the G910 remained normal.
- The optional per-device exclusive-keyboard track now has a reproducible, unsigned
  x64 KMDF lab build using Microsoft's pinned WDK/SDK NuGet packages. Its SYSTEM-only
  single-client control child, authenticated lease, monotonically increasing policy,
  bounded packet ring, overflow/close/emergency fail-open paths, and 250–2,000 ms
  kernel watchdog compile with WDK code analysis clean. Matching managed wire-codec
  tests pass; nothing is installed, loaded, or enabled in the app.
- The owner-approved optional exclusive-keyboard track now has a deterministic
  fail-open activation policy, a frozen bounded version-1 driver/broker protocol,
  driver signing and recovery gates, an anti-cheat compatibility matrix, and a
  repeatable read-only toolchain audit. No driver or broker is installed or enabled.
- A LocalSystem-capable input-broker scaffold now accepts only one explicitly
  configured Windows user over a protected, local-computer-only named pipe. Bounded
  HMAC-authenticated frames reject modification, wrong keys, replay/order errors,
  invalid types, and oversized data. Its only command is status: stable device
  binding and signed-client verification must be completed before any suppression
  control is added. The broker self-test and a real local pipe exchange pass without
  installing or starting a service.
- The broker coordinator now treats every keyboard interface in a physically verified
  ContainerId group as one role. Every protected-primary interface must acknowledge
  pass-through before any secondary interface may suppress, all secondary leases are
  heartbeated, reads remain globally bounded, and stop releases every secondary
  before touching the protected group.
- Current deterministic results: Core 58, Windows 134, App 109, Input Broker 16,
  G13 HIL tool 23, and Output Witness 53 tests pass (393 total) in Release.

### Known limitations

- No physical controller is called verified until real Controller Passport and HIL
  evidence is captured.
- Windows cannot selectively suppress one keyboard through Raw Input; original keys
  remain pass-through until the optional KMDF filter, broker, certification, signing,
  recovery, and protected-application gates are completed.
- The attached G13 is descriptor-enumerated and code-supported, with operator-reported
  visual response for all controls, but no finite HIL/output/pass-through run has
  completed; it is not Functional or Verified.
- Virtual gamepad, variables, layer-control actions, gesture triggers, reusable MIDI/
  OSC preset managers, and full independent press/release sequence editing remain.
- Public license, packaged release, and website decisions remain open. Driver
  engineering/certification work is authorized, but certificate acquisition,
  Microsoft signing, distribution, and installation are not complete.
- Other processed controller images remain excluded pending provenance, usage
  rights, exact-model/protocol evidence, processing records, and explicit approval.
- Source/docs/CI publication and the supplied in-app brand set are authorized for the
  existing public `TerkWerX/TAPPY` repository; a packaged release, website, or hosting
  is not authorized or implied.
