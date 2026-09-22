# Privacy and security

Tappy is local-only by default: no account, cloud dependency, analytics, automatic
telemetry, hidden device inventory, or background upload.

## Controller-data boundary

Windows must deliver Raw Input broadly enough to enumerate keyboard-class devices,
and the model-specific G13 provider must receive its vendor-HID collection, but
Tappy discards events unless their session belongs to a controller the user is
actively identifying or has confirmed (including guarded remembered recovery).
Each confirmed tab has independent routing. Unselected input is not converted to text,
added to control state, published to WPF, counted per control, or retained.

For a selected controller, the implemented ordinary diagnostics retain only
aggregate press, release, repeat, current-held, and disconnect counts per sanitized
persistent controller identifier. Timing percentiles, rollover summaries, and
synthetic-release totals are future diagnostics, not version 0.1.0 claims. A
chronological scan-code list can reconstruct typing. The separate keypad-capture
diagnostic therefore requires an explicit, finite selected-device capture; its
local diagnostic evidence is not ordinary support output or public release data.
Tappy never uses
keyboard-layout APIs to translate observed input into typed characters.

The G13 provider validates each vendor-HID report at the Windows boundary and emits
only normalized control transitions plus provider-local X/Y state. Ordinary
diagnostics and profiles do not persist or serialize raw G13 reports, analog samples,
or a chronological control stream. Explicit G13 lighting sync sends only the
implemented whole-device RGB report to the exact confirmed physical interface,
not a vendor-wide Logitech broadcast. Model-specific lighting/OLED operations
are separate from macro output: Rehearsal suppresses assignments, not a user's
explicit lighting or display-preview commands.

## Identity and reports

Raw device paths remain inside the Windows provider. Persistent profiles contain a
one-way instance fingerprint, sanitized VID/PID/usage metadata, confidence, and the
user's alias—not the raw path. Standard support/debug output excludes:

- user and computer names;
- raw or reversible device paths;
- chronological key codes and typed text;
- profiles, mappings, macro/text bodies, variables, clipboard, arguments, and
  PowerShell content;
- documents, window content, browser history, and application data;
- tokens, credentials, private keys, and environment secrets.

Version 0.1.0 has aggregate local diagnostics and no upload or telemetry path. Any
future report must be written locally for review and never submitted automatically.

The schema-3 descriptor probe performs enumeration only: it registers no input and
opens no reports. The separate G13 input verifier performs no enumeration or capture
without the exact `--arm` flag, stops after a finite timeout, and writes only an
aggregate local result under a random run directory. It excludes raw reports,
device paths, ContainerIds, control chronology, typed text, mappings, and profiles.
A finite G13 physical input run has passed; its narrow evidence is recorded in
`LOGITECH_G13.md`. Verifier tests establish the privacy/refusal contract and cannot
by themselves establish hardware behavior or attribution for the output witness.

## Output and recursion safety

Every keyboard, text, mouse, and held MIDI output is owned by an execution lease;
synthetic Windows input is injected with Tappy's nonzero marker.
Matching/device-less input is rejected. Shared output keys use
reference counts so one controller cannot release another controller's still-held
modifier. Depth and output-rate limits contain cycles such as `A -> B`, `B -> A`.
Emergency stop, unplug, source/backend failure, lock, suspend, profile swap, and an
orderly exit cancel work and release owned outputs. A previous-session marker warns
at the next launch after an unclean exit; a hard process or OS failure cannot execute
in-process cleanup and is not claimed as a successful release path.

SendInput neither elevates nor bypasses Windows policy. It may fail in elevated,
secure-desktop, exclusive-input, remote-session, accessibility, or anti-cheat
contexts. Tappy does not weaken AppLocker, WDAC, Constrained Language Mode, execution
policy, or application/game rules.

MIDI output is local through the Windows multimedia API. OSC is the only current
network output: it sends a UDP packet solely to the host and port explicitly stored
in that assignment, with no discovery, telemetry, response collection, or retry loop.
Program launch uses the current user token. PowerShell permits only the built-in 5.1
host or `pwsh`, and always uses `-NoLogo -NoProfile -NonInteractive -Command`; Tappy
does not request elevation or add an execution-policy bypass.

## Imports and future active content

The current editor creates active steps without executing them; Rehearsal Mode remains
the review boundary, and no controller is armed without the normal identify/confirm
flow. Future profile/package import must use an inert preview before active steps can
be enabled. Future support packs accept declared bounded JSON/PNG/CSV
data only, reject traversal/symlinks/duplicates/unknown types/oversize and archive
bombs, verify per-file SHA-256, require a trusted publisher signature for catalog
delivery, and reject downgrades. No pack may introduce executable code.

## Exclusive input

No filter driver, global keyboard hook, HidHide, Interception, or comparable system
component is currently installed or enabled. The owner approved development of a
separate opt-in Tappy filter subsystem on 2026-09-04; approval to develop it is not
approval to silently install or enable a development build.

The accepted activation policy is implemented as a deterministic Core gate before
driver work begins. It requires a distinct stable primary keyboard that remains
pass-through, a stable selected secondary keyboard, authenticated broker and driver
role acknowledgements, a current fail-open heartbeat, mouse/tray and primary-keyboard
recovery, explicit administrator consent, HVCI evidence, and the required signing
trust. Production mode rejects test-signing, kernel debugging, protected-application
activity, attestation-only builds, ambiguous identities, stale heartbeats, and every
partial configuration. The driver must independently revert to pass-through when the
heartbeat expires; it cannot rely on WPF cleanup for recovery.

The binary protocol uses bounded fixed-purpose operations and batches, not arbitrary
kernel memory access or executable payloads. Only the service identity may open its
control interface. Captured input remains local, is forwarded only for the explicitly
armed secondary instance, and is subject to the same no-text/no-chronology diagnostic
rules as Raw Input. See [exclusive keyboard input](EXCLUSIVE_KEYBOARD_INPUT.md),
[driver signing and release](DRIVER_SIGNING_AND_RELEASE.md), and
[anti-cheat compatibility](ANTI_CHEAT_COMPATIBILITY.md).

## Vulnerability posture for 0.1.0

The local bootstrap is not a security boundary against a malicious local user. The
milestone's security purpose is to avoid accidental observation, identity leakage,
input storms, stranded output, unsafe imports, and misleading suppression claims.
Public threat modeling, dependency review, signing, and disclosure policy are release
gates, not completed claims.
