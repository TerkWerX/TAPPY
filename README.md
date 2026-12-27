# Tappy

[Tappy master checklist](docs/TAPPY_MASTER_CHECKLIST.html) · December 27, 2026 · [Studio guide](docs/STUDIO.md) · 1,261 passing tests. Phases 7–12 have local implementations. [Joyride rehearsal guide](docs/JOYRIDE.md) covers phases 13–24. [Steam MIDI and surface rehearsal](docs/WORKBENCH.md) covers phases 25–36. [Wired Steam MIDI](docs/STEAM_USB.md) covers phases 37–42. Attended verification remains open.

[Bank tools and recovery](docs/BANK_TOOLS.md) covers bank transfer, batch edits, guided learning, slot backups and Tappy Doctor.

[Gestures and sequences](docs/TRIGGER_POLICY.md) covers opt-in timing, toggle cleanup, temporary banks, two-device chords and leader rules.

[![Windows CI and portable audit](https://github.com/TerkWerX/TAPPY/actions/workflows/windows-ci.yml/badge.svg)](https://github.com/TerkWerX/TAPPY/actions/workflows/windows-ci.yml)

**Put every key to work.** *(provisional product line)*

Tappy is an early-development Windows 11 x64 utility for turning a deliberately
selected USB numpad or keyboard-style hand controller into a visual programmable
control surface. It is the hand-operated sister project to TerkWerX Tippy, with a
keyboard-native architecture rather than pedal concepts renamed.

## Current status

Version `0.1.0` is a public-source bootstrap, not a public packaged/binary release.
The source now implements the safe vertical slice for ContainerId-grouped Raw Input
keyboards, a dedicated Logitech G13 vendor-HID provider, and a native Windows MIDI
input provider. First use requires deliberate selection, press/release
identification, neutral state, and explicit confirmation. A previously confirmed
device with a matching, non-ambiguous saved identity can restore its layout and
confirmation after a healthy reconnect/restart; startup and USB reconnect keep macro output
in Rehearsal. An unclean previous session or recovery from a profile backup requires
deliberate identification/confirmation again. Emergency stop and faults revoke automatic recovery. Sleep recovery
can restore the prior mode after identity and neutral-state checks, as requested by
the owner. The UI shows press/release/repeat and simultaneous
state. Its searchable keyboard editor offers named Windows actions, direct keys,
media/browser keys, and more than 1,500 Ctrl/Alt/Shift/Win combinations with tap,
hold-until-release, or release-trigger behavior. A new bounded sequence editor can
combine keyboard chords, Unicode text, delays, mouse clicks/movement/scrolling,
program or document launch, non-interactive Windows PowerShell 5.1 or PowerShell 7,
Windows MIDI short messages, and typed OSC/UDP messages. The same complete assignment
builder is used whether the selected source is a keyboard key, G13 control, or MIDI
note/pad/CC direction/program change. Assignments can run once
on press or release, remain owned until release, or repeat while held. The milestone witness still uses
the deliberately harmless F24 mapping. The 2026-09-28 local Release test run passes
989 automated tests (Core 151, Windows 301, App 434, Input Broker 16, G13 HIL tool 25,
Output Witness 62). The local-only
[identification feedback patch](docs/IDENTIFICATION_FEEDBACK_CHECKPOINT_2026-09-28.md)
names the Windows-held key blocking capture without bypassing the neutral guard.
The local source uses **Pause/Break** alone for emergency stop (D-048).
Check Device readiness for registration. Mouse and tray recovery remain available.
Older kits keep their original shortcuts. The [Backspace checkpoint](docs/BACKSPACE_SHORTCUT_CHECKPOINT_2026-09-27.md)
records the earlier Shift/NumPad1 issue. Pause/Break still needs attended
verification on TESTBED. The
[release-hardening review](docs/RELEASE_HARDENING_2026-09-27.md) records the latest
shutdown, recovery and save-reliability fixes. Exact package and
physical evidence boundaries are in [testing](docs/TESTING.md). The attended
[first-milestone operator run](docs/FIRST_MILESTONE_OPERATOR_RUN.md) defines the
finite Targus witness; its
[fillable evidence record](docs/FIRST_MILESTONE_RECORD_TEMPLATE.md) keeps every
physical check pending until observed. Broader K15, Tartarus, and G13 promotion is
separate. The exact physical G13 has passing finite input and G1-to-F24 output
records, including a later held-unplug output witness. Those historical records
are not a complete Raw Input numpad milestone record or a whole-device Controller
Passport. See the [milestone audit](docs/FIRST_MILESTONE_AUDIT.md).

Historical descriptor-only evidence records the K15 as one four-interface
`1A2C:2D43` keyboard group, the user-identified Targus numberpad candidate as one
`05A4:9862` keyboard interface, and the Razer Tartarus as one two-interface
`1532:0201` keyboard group. The attached G13 is one single-interface `046D:C21C`,
`FF00:0000` group with 39 code-defined controls in a stable tile grid. For this exact
identity, the grid sits beside an owner-supplied G13 photo whose matching control
glows when its square is selected or its physical input is pressed.
No complete Controller Passport has been completed for these devices; all remain
below Functional/Verified. The G13 additionally has passing finite input-functional
and one-control mapped-output records. See the
[G13 support boundary](docs/LOGITECH_G13.md).

Windows enumeration and an attended APC MINI check exercised Tappy's native WinMM
provider and input-port opening. The spot check showed real
physical APC MINI note events selecting and illuminating persistent Tappy squares.
The exact `APC MINI` name now receives a fixed 99-direction assignment surface and
a separate live photo locator immediately on confirmation. MIDI note on/off,
note-on velocity zero, CC direction pulses, program-change pulses, port-open
failure, model-name isolation, and full action-pipeline routing are covered by
deterministic tests. The spot check is not a finite all-control HIL record, so the
device remains below Functional/Verified. See the
[APC MINI v1 support boundary](docs/AKAI_APC_MINI_V1.md).

Akai Fire support is code-supported with attended hardware spot checks (USB
`09E8:0043`, exact WinMM name `FL STUDIO FIRE`, recorded by enumeration). A
code-defined 99-control surface (20 buttons, the 64-pad
grid, and 5 touch/relative-rotation encoders) publishes immediately on
confirmation, with the encoders isolated on their own row above the pads and a
gap column separating Mute/Solo from the pad grid, and a processed photo locator
covering the buttons and pads, all covered by deterministic tests. The owner has
physically pressed/turned every button, pad, and encoder through Tappy's generic
MIDI learn path, independently confirming the researched note/CC numbers and the
encoders' relative-rotation behavior against real hardware. `WinMmMidiOutput` now
supports SysEx (not just short MIDI messages), with the native buffer-lifetime
handling isolated behind a testable backend; Fire pad RGB lighting is implemented
on top of it, offering both a curated starter palette and a full arbitrary-RGB
picker (hex entry and sliders) over the same SysEx encoder, both physically
confirmed working, including several custom colors across more than one pad.
A second, simultaneously-connected Fire is also recognized (its WinMM name
carries a leading-number prefix, confirmed against two real units), and a
longer-lived bug where a Fire confirmed before the encoder/pad-grid
separation kept its stale, scrambled layout forever has been fixed. The Modes/Bank
indicator follows Tappy's bank; the OLED offers live status, a Tappy logo, and a
scrolling wordmark. These have attended hardware confirmation. Other Fire
button/rectangle LED protocols remain unimplemented. LED animations include
procedural effects, painted frames, a saved library, adjustable speed, and a
shared canvas across confirmed Fire/APC MINI devices; attended hardware checks
are recorded in the model and animation notes, not a complete Controller Passport. See
[LED animations](docs/LED_ANIMATIONS.md). See the
[Fire support boundary](docs/AKAI_FIRE.md).

The owner has authorized the source, documentation, and CI configuration for the
public `TerkWerX/TAPPY` repository and approved the supplied tattooed-hand Tappy
brand set for the application header, splash, About surface, application icon, and
tray identity. On 2026-09-04 the owner also authorized engineering and certification
work for the optional signed exclusive-input subsystem. An unsigned KMDF lab scaffold,
managed wire client, and deliberately status-only LocalSystem broker scaffold now
build locally. The driver and service have never been signed, installed, loaded, or
approved for distribution. The owner separately authorized the September 21
source and Tappy website sync, including selected controller photos; see D-040 in
[decisions](docs/DECISIONS.md). The website is live at
[terkwerx.com/tappy](https://www.terkwerx.com/tappy/). This does not authorize a
packaged software release or imply certification. No public software license has been selected or granted;
all rights are reserved. Source visibility does not imply permission to use,
redistribute, or create derivative works from Tappy code or binaries. External
contributions should not be submitted or merged until the owner defines contribution
terms and adds an explicit license.

Tappy's initial source behavior is **Device-aware pass-through**. Windows Raw Input
can identify which physical source produced an event, but Tappy does not suppress
the source's ordinary Windows or vendor-software behavior. For keyboard-class
controllers, a mapped key may therefore run while the original key also reaches the
focused program. Tappy does not currently install a keyboard hook or filter driver
and does not yet claim exclusive per-device remapping. An owner-approved, separately
installed signed-filter track is now under development; its fail-open architecture,
release gates, and anti-cheat posture are documented in
[exclusive keyboard input](docs/EXCLUSIVE_KEYBOARD_INPUT.md).

## Safety and privacy

- Tappy never silently chooses the first controller. First use requires selection,
  a press-and-release check, and confirmation. Remembered restoration requires the
  same saved identity and neutral state; absent or ambiguous devices are not guessed.
- Events from unselected controllers are discarded before control tracking, mapping,
  diagnostics, or UI publication.
- Ordinary diagnostics retain aggregate counts and current state, not typed text or
  chronological key histories. Raw device paths are never saved in profiles or
  support output.
- Generated `SendInput` events carry a Tappy-specific marker and are rejected by the
  input path when Windows preserves that marker. Device-less injected input is also
  rejected, while core ancestry, depth, and rate guards bound feedback behavior.
- Rehearsal Mode runs recognition and visual feedback without output.
- Emergency stop immediately attempts to release every output Tappy owns. If Windows
  rejects a release, Tappy reports that it cannot confirm a safe output state, forces
  Rehearsal Mode, and refuses re-arming until restart. Mouse-accessible window and
  notification-area commands remain available.
- Action sequences are limited to 500 steps and 30 seconds per pass. Repeat-while-held
  stops after 20 seconds. Program and PowerShell launch cannot be placed in a repeating
  assignment; PowerShell runs hidden, non-interactive, without a profile, elevation,
  or an execution-policy bypass.
- SendInput is not firmware-level USB HID. Elevated, secure, exclusive-input, or
  anti-cheat-protected applications may reject it, and application/game rules win.

See [architecture](docs/ARCHITECTURE.md), [decisions](docs/DECISIONS.md),
[privacy and security](docs/PRIVACY_AND_SECURITY.md), and the
[parity matrix](docs/PARITY_MATRIX.md) for the implementation contract and honest
feature status. Exact automated, package, and physical evidence boundaries are in
[testing](docs/TESTING.md).

## Build locally

Requirements: Windows 11 x64 and an SDK capable of targeting .NET 8. The repository
records the tested SDK in `global.json` while all product projects target .NET 8.

```powershell
dotnet restore Tappy.slnx
dotnet build Tappy.slnx -c Release --no-restore
dotnet test Tappy.slnx -c Release --no-build
```

Create and audit a local portable build:

```powershell
pwsh -File tools/Build-Portable.ps1
```

That script publishes to a fresh allowlisted staging directory, checks the declared
payload, launches the published and extracted `Tappy.exe` in readiness-smoke mode,
and writes a SHA-256 manifest. The generated manifest, rather than tracked prose, is
the authority for the exact source revision, payload sizes, and hashes of each local
artifact. The script does not publish a release, push source, or change a website.

## Repository layout

```text
src/Tappy.Core/          Platform-neutral input, profiles, layers, safety, layouts
src/Tappy.Windows/       Keyboard/G13/MIDI providers, SendInput, storage, lifecycle
src/Tappy.InputBroker/   Status-only privileged-service and authenticated IPC scaffold
src/Tappy.App/           WPF interface and composition root
tests/                   Deterministic core, Windows, app, and finite-witness tests
tools/                   Device probe, focused output/G13 witnesses, pack signer, portable audit
controller-packs/        Data-only layout registry and trust metadata
docs/                    Architecture, decisions, security, evidence, release notes
installer/               Unique per-user Inno Setup definition
```

The raw and processed files under `PAD IMAGES` are separately managed reference
artwork. They are preserved but not shipped or treated as hardware/protocol evidence
until source rights, exact models, and reviewer approval are recorded. The tracked
controller derivatives have individually recorded integration/approval scopes in
[the asset inventory](docs/ASSET_INVENTORY.md), including the owner-created G13
photo and the September 21 Targus, Microsoft, Tartarus, and Fire publication approval.
This is not blanket permission to ship the raw reference collection.

## Non-goals for this milestone

Global blocking, per-device exclusive input, generic learned raw-HID support beyond
the dedicated G13 provider, absolute analog MIDI value mappings, MIDI SysEx input
and clock on real devices, joystick input providers, virtual-gamepad output,
G13 LCD/per-key
lighting output, complete Tippy parity, production controller pack publishers,
and public packaged/binary distribution remain future work. Fixed/next/previous
and toggle bank assignments, cross-controller bank targets, same-controller input
combinations, model-specific lighting, and approved branding already exist; the
[parity matrix](docs/PARITY_MATRIX.md) distinguishes their limits. Their extension
boundaries are documented; the UI and README do not advertise them as complete.
