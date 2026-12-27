# Tappy architecture

> Status: first-milestone contract for version 0.1.0
>
> Platform: Windows 11 x64, .NET 8, WPF
>
> Reference baseline: Tippy v0.7.0 (`642a4ff`), inspected read-only

## Outcomes and boundaries

Tappy's domain is physical controllers, stable controls, configurable layers, input
gestures, and output actions. The core does not reference WPF, Win32 handles, registry
types, or Windows key classes. Platform services implement narrow interfaces and the
WPF application is only a composition and presentation layer.

```text
Raw Input message-only window OR selected WinMM MIDI input port
    -> keyboard packets, exact Logitech G13 vendor-HID reports, or MIDI short messages
    -> authoritative ContainerId grouping or sanitized provider identity
    -> provider-native physical control signal
    -> selected-controller/identification gate
    -> state tracker (press, release, repeat, simultaneous set)
    -> mapping engine (frozen key-down execution context + safety guards)
       -> Rehearsal: record aggregate outcome only
       -> Normal: IKeyboardOutput -> tagged Windows SendInput
       -> Normal: IControllerActionOutput -> cancellable action scheduler
          -> keyboard/text/mouse | process/PowerShell | MIDI | OSC
    -> bounded ordered WPF visual drain (presentation work never blocks routing)
```

Hot-unplug, session lock, suspend, profile replacement, emergency stop, and shutdown
all converge on the same owner-release path. Failure is fail-open with respect to the
physical keyboard: Tappy stops output and releases owned state; it never claims that
the original key was blocked.

### Optional exclusive-keyboard boundary

The owner approved a separate signed-driver track on 2026-09-04. It is not part of the
current runtime or installer. The accepted design uses a KMDF upper device filter to
copy scan packets from one exact secondary keyboard into a bounded nonpaged ring and,
only while a short kernel watchdog lease is healthy, omit those packets from the
KbdClass callback. A distinct exact primary keyboard is always passed through. An
authenticated LocalSystem broker owns the restricted device handle and forwards
sanitized events to the non-administrative WPF process over local IPC.

The kernel defaults to pass-through and restores it without WPF cooperation on stale
heartbeat, broker/app exit, invalid protocol data, overflow, PnP/power change, or any
role mismatch. Production activation additionally requires an HLK-certified
Microsoft-signed build, HVCI evidence, normal boot configuration, mouse/tray and
primary-keyboard recovery, and no protected application. The deterministic gate,
matching native/managed protocol, unsigned KMDF lab scaffold, and LocalSystem-capable
broker scaffold compile today. The broker accepts only a locally ACL-authorized,
HMAC-authenticated status client and has no suppression command. The driver and
service are not installed or loaded, stable filter-to-Raw-Input device binding and
signed-client verification are unfinished, and no activation UI is claimed.
The managed coordinator already treats a multi-interface ContainerId group as one
physical role: every primary interface must acknowledge pass-through before any
secondary interface may suppress, and shutdown fails open the entire secondary group
first.
See [exclusive keyboard input](EXCLUSIVE_KEYBOARD_INPUT.md).

## Projects

### `Tappy.Core`

Contains immutable/snapshot-oriented models and deterministic engines:

- `ControlId` derives from provider and physical scan/usage identity; it is a stable
  string and is never an array index or bit mask.
- `ControlSignal` carries controller session, provider-native `ControlId`,
  press/release/repeat kind, injection metadata, and a monotonic timestamp. Keyboard
  `ControlId` values encode scan code and E0/E1; G13 values encode report/button or
  thresholded stick-direction identity; MIDI values encode channel plus note,
  program, or CC direction.
- `ControllerInputStateTracker` keeps independent sets for every session and derives a
  repeat only when a second make arrives while the same control is down.
- `ControllerActivationGate` requires an explicit target, a clean released state, a
  make/break identification sample, and a separate confirmation. No "first device"
  fallback exists.
- `MappingEngine` accepts only the confirmed persistent controller, rejects
  self-injected/device-less signals, freezes binding/layer/source/release data at
  key-down, reference-counts held output, and applies depth/rate limits.
- Controller bindings can also hold immutable press/release action sequences. The
  engine schedules them without blocking the input thread and retains ownership for
  held output until physical release or global cleanup.
- Profile and controller layout schemas support arbitrary control counts and an
  arbitrary positive number of layers; three starter layers are a UI default only.
- Platform interfaces include input provider, output, clock, profile store,
  foreground context, diagnostics, and controller registry seams.

### `Tappy.Windows`

- `RawInputKeyboardProvider` owns a dedicated native/background message thread and a
  message-only window. It registers Generic Desktop/Keyboard with
  `RIDEV_INPUTSINK | RIDEV_DEVNOTIFY`, enumerates keyboard handles, parses
  `WM_INPUT`, and emits hot-plug removal.

- Raw device paths exist only inside this process boundary. A SHA-256-based
  persistent instance fingerprint and a short display fingerprint are exposed;
  profiles and diagnostics never receive the path.
- `KeyboardPacketNormalizer` retains scan code, E0/E1, make/break, virtual-key
  display metadata, and `ExtraInformation`. Scan identity distinguishes top-row and
  numpad keys, navigation versus numpad variants, left/right modifiers, and numpad
  Enter where Raw Input reports the documented distinctions.
- Physical keyboard interfaces are merged into one logical controller only when
  Windows supplies the same authoritative
  [`DEVPKEY_Device_ContainerId`](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/devpkey-device-containerid).
  The attached K15 is one `1A2C:2D43` group with four interfaces; matching VID/PID
  without ContainerId evidence never causes a merge.
- `LogitechG13InputProvider` handles only the physical `046D:C21C`, `FF00:0000`
  vendor-HID collection. It validates the eight-byte report, exposes 39 code-defined
  controls, and excludes the `046D:C232` G HUB virtual keyboard. See the
  [G13 support boundary](LOGITECH_G13.md).
- `WinMmMidiInputProvider` enumerates Windows MIDI input ports without a third-party
  dependency and opens only the explicitly selected port. Note-on/note-off become
  ordinary held controls. Note-on with velocity zero becomes note-off. Program
  changes and CC increase/decrease movements become balanced press/release pulses,
  so a fader cannot remain stuck in the keyboard state tracker.
- `SendInputKeyboardOutput` tags every `SendInput` record with a process-specific
  Tappy marker and balances every owned press with a release.
- `WindowsControllerActionOutput` runs bounded sequences away from the Raw Input
  thread. It emits marked Unicode and mouse input, safe process/PowerShell starts,
  `winmm` MIDI short messages, and typed OSC/UDP packets. Its dispatch gate makes
  cleanup wait behind an in-flight output and prevents a cancelled task from emitting
  after emergency stop returns.
- `AtomicProfileStore` snapshots before serialization, writes a temporary file in
  the destination directory, atomically replaces where supported, retains a
  last-known-good copy, and quarantines corrupt input.
- Windows lifecycle and hotkey adapters call the engine's single cleanup API.

### `Tappy.InputBroker`

- Hosts the future privileged boundary using the supported .NET Windows-service
  lifetime. Its pipe admits only LocalSystem and one installer-selected user SID,
  rejects remote computers, accepts one client at a time, and uses a bounded,
  versioned HMAC frame with strict per-direction sequences.
- The current command surface is intentionally status-only. It reports that stable
  device association and signed-client verification are incomplete; no message can
  open a filter endpoint, assign keyboard roles, heartbeat suppression, or forward
  captured events.

### `Tappy.App`

The WPF shell explicitly composes the keyboard, G13, and MIDI providers, displays source
truth prominently, lets the user choose/identify/confirm each device in independent
controller tabs, renders a
data-driven key grid, drains visual transitions in order, provides
mapping and Rehearsal controls, and preserves mouse-accessible emergency recovery.
The assignment editor builds and reorders keyboard, text, delay, mouse, program,
PowerShell, MIDI, and OSC steps without producing output while it is open. Existing
steps can be reopened and edited without replacing the whole assignment. Bank
commands may target the source controller or another confirmed tab; consuming
same-controller combinations have their own assignment tiles.
The visual buffer preserves press/release ordering, compacts only after a bounded
backlog, and keeps physical `IsPressed` state separate from a minimum-duration
illumination pulse so a quick tap is visible without delaying input or output.
For the exact G13 identity and exact-name APC MINI v1 model, each photo hotspot
references the same `ControlTileViewModel` used by the assignment grid. Grid
selection and physical input illumination therefore cannot drift, while each photo
remains non-interactive and simultaneous held controls can glow together. Exact
Targus, Microsoft Number Pad, Tartarus, and Fire models also have reviewed physical
layouts and photo coordinates. Faders/encoders use model-specific animated
indicators and saved calibration. Unknown
identities receive no photo rather than guessed artwork.
During identification it marks WPF key events handled so the candidate press cannot
activate Tappy's own focused controls; this is local UI protection, not system-wide
suppression of the original key.
The UI never mutates the live profile while it is being serialized: it publishes a
new immutable snapshot to the engine and store.

First use remains an explicit identify/confirm flow. Remembered recovery is a
separate identity-checked path: restart/USB reconnect restores only a previously
confirmed stable identity, waits for neutral input, and leaves macro output in
Rehearsal. Sleep recovery may restore the previous mode after unlock/resume and
neutral-state checks. Emergency stop, provider/output faults, ambiguous identity,
or a protected typing keyboard prevent recovery. See `RememberedReconnectTests`,
`SleepResumeTests`, and `TypingKeyboardProtectionTests`; these are software
contracts, not universal physical reconnect evidence.

### Evidence tools

Evidence executables stay outside the application runtime and require deliberate,
finite operator action:

- `Tappy.DeviceProbe` is descriptor-only and never arms input capture.
- `Tappy.OutputWitness` observes only an explicitly focused console after three
  acknowledgments. It records aggregate selected-key/output counts without
  chronology, typed content, device identifiers, or source-device attribution.
- `Tappy.G13Hil` is an explicitly armed, finite aggregate verifier scoped only to
  the exact supported G13 vendor-HID collection.

These tools provide bounded evidence; they do not promote a controller to verified
status by themselves. The attended operator record remains authoritative for focus,
physical source attribution, unplug/reconnect behavior, and the visible UI state.

## Physical and persistent identity

Identity has four deliberately separate scopes:

| Scope | Purpose | Lifetime |
|---|---|---|
| Session handle | Route one live `WM_INPUT` source | Until device removal/restart |
| Model identity | VID/PID, usage/capability fingerprint | Across units of a model |
| Instance identity | serial when available; otherwise hashed port/path fingerprint | Reconnect where Windows is stable |
| Profile identity | user-owned controller record and alias | Until user removes/rebinds it |

Confidence is recorded as `SerialExact`, `PortBound`, `Ambiguous`, or `SessionOnly`.
When identical serial-less devices cannot be distinguished, Tappy requires the user
to identify/rebind by pressing the intended device rather than guessing.

Composite collections are grouped only on the same authoritative Windows
ContainerId plus compatible provider identity. Without that evidence, interfaces
remain separate. A provider-scoped deduplication key prevents one report from being
published twice; visual similarity or VID/PID alone never justifies a merge.

## Concurrency and performance

Normal input is message/event driven. There is no keyboard polling loop and no
foreground-application polling loop. Native parsing and the small core route do not
enter the WPF dispatcher. Presentation transitions retain FIFO order behind one
pending dispatcher operation and a bounded buffer; overflow compaction keeps the
latest physical state plus a press pulse for each affected control. Action-sequence
work is cancellable, limited to 500 steps and 30 seconds per pass, and
repeat-while-held is limited to 20 seconds. Mapping recursion remains bounded by
nesting and keyboard output-rate limits. If any future bounded queue overflows,
Tappy enters Needs attention, cancels output, and releases all owned state rather
than dropping a release invisibly.

The software timestamp boundary is Raw Input receipt immediately after parsing to
output dispatch immediately after `SendInput` returns. Median-under-1-ms and
p99-under-5-ms are targets, not claims until physical evidence is captured.

## Extension providers

`IInputDeviceProvider` is a real Core seam for discrete press/release/repeat signals
with provider-native `ControlId` values. The application now explicitly composes
`RawInputKeyboardProvider`, the model-specific `LogitechG13InputProvider`, and
`WinMmMidiInputProvider`; that is
not yet a general plug-in or cross-provider composite-identity system. The G13
provider publishes raw X/Y through a provider-specific event and maps conservative
thresholds to four discrete direction controls. Generic analog profile values,
deadzones, and user-configurable thresholds remain future schema work. Generic
learned raw-HID buttons, generic encoders, and joystick providers still require their
own identity, selection, UI, and test integration. Generic MIDI absolute-value
mapping, velocity thresholds, SysEx input, and clock remain future work. Raw values
already drive model-specific visual faders/encoders and user calibration; CC
direction assignments retain discrete mapping semantics. Output SysEx supports
Fire RGB/OLED, and explicit model-specific adapters handle APC MINI palettes,
Tartarus bank indicators, and exact-target G13 whole-device RGB. These do not imply
generic vendor lighting support. Signed data-only support-pack installation is
still planned; the shipped registry/trust fixtures do not implement it.

## Reuse provenance

Tippy concepts reused deliberately are reference-counted held ownership, immutable
profile serialization intent, event-driven input, foreground resolution on input,
layout fit helpers, and fail-safe lifecycle cleanup. Tippy's path-only Raw Input
identity, virtual-key-only event, WPF-window registration, three-switch masks,
pedal decoders, product identities, and untagged `SendInput` implementation are not
copied.

An owner-authorized internal donor audit found no reusable G13 or SpacePilot
implementation. Tappy copied no donor code, repository history, or logs; the G13
provider was independently implemented from public platform/protocol sources and
project-owned design. See [`LOGITECH_G13.md`](LOGITECH_G13.md).
