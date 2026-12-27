# Logitech G13 support boundary

> Status: code-supported with a passing finite input-functional record, attended
> all-control visual response, and exact-target RGB lighting spot checks
>
> Exact physical identity: USB `046D:C21C`, Raw Input `RIM_TYPEHID`, usage
> page/usage `FF00:0000`

Tappy has a dedicated input provider for the physical Logitech G13 vendor-HID
collection. This is a narrow, model-specific implementation—not generic learned HID
support and not a claim that every Logitech gaming device uses the same protocol.

## Identity and implemented scope

The schema-3 descriptor probe observes exactly one G13 logical controller, grouped
by its authoritative Windows ContainerId, with one Raw Input interface in the
current hardware session. The provider requires all of `046D:C21C`, `RIM_TYPEHID`,
and `FF00:0000`. Logitech G HUB's separate `046D:C232` virtual keyboard is explicitly
excluded from both physical-keyboard selection and G13 identity.

The accepted input shape is one eight-byte report with report ID `01`, two joystick
bytes, and five button bytes. Tappy exposes 39 code-defined controls in a stable
code-rendered tile grid:

- G1–G22;
- five LCD/menu buttons;
- M1, M2, M3, and MR;
- joystick left-side, bottom-side, and press controls;
- the Lights button; and
- four discrete stick directions derived from X/Y with conservative hysteresis.

The raw X/Y state remains provider-specific; profiles currently map the four
direction controls, not arbitrary analog values. Tappy controls only the G13's one
whole-device RGB backlight zone through a direct five-byte `0x07, R, G, B, 0`
feature report sent to the confirmed physical `046D:C21C` interface. Report `0x05`
belongs to the M-key indicators. Tappy does not provide per-key RGB, LCD control, or
memory-indicator programming.

The G13 follows the same explicit-selection safety contract as keyboard controllers:
enumeration never arms it; selection must observe a well-formed neutral frame plus a
complete press/release before confirmation; Rehearsal Mode produces no output; and
unplug, lifecycle, fault, or emergency cleanup synthesizes releases for state Tappy
owns. Profiles preserve the provider-specific control identities and the 39-control
layout.

## Evidence boundary

Deterministic Windows and App tests cover report validation, all defined button
bits, joystick direction thresholds, simultaneous transitions, exact device
identity, `C232` exclusion, deliberate confirmation, mapping/profile round-trip,
and cleanup. Another 25 deterministic tests cover the finite verifier's state
machine, exact-device/explicit-arm refusal, interruption handling, and aggregate
evidence contract. During the final accessibility-build preflight, the operator
selected, identified, and confirmed the attached G13 with Rehearsal Mode checked,
then reported that every G13 control responded visually in Tappy. On 2026-09-07 the
same exact physical controller completed the explicitly armed finite verifier. All
39 code-defined controls passed two balanced cycles; all four stick directions,
all three simultaneous sets, the held-G1 duplicate-suppression sweep, exact identity,
cleanup, and every runtime assertion passed with zero unexpected, duplicate,
unbalanced, disconnect, provider-fault, or lifecycle events. The aggregate record's
SHA-256 is `54CE558B9180D541E647D745C214CA778882D0B8C03815B7ED751AB7EE023A86`.
The input record is input-functional only. A separate mapped-output record now
proves one G1-to-F24 hold-until-release path through the real application. Later
September 17 normal-output and held-unplug records in the September 16 test-build
folder also passed. The accompanying attended TESTBED notes identify G13/G1 and
explicitly confirm automatic reconnect in Rehearsal and Emergency-stop revocation
of reconnect. These are completed checks, not pending work; see the
[hardware evidence index](HARDWARE_EVIDENCE_INDEX.md). The output-only JSON has no
intrinsic source attribution, so retain the attended notes alongside it. Broader
pass-through, hardware-repeat, latency and full Controller Passport evidence is
not established by these narrow checks, and no whole-model tier is promoted.

The finite Output Witness includes a `controller-basic` scenario designed for
vendor-HID and MIDI controls that do not emit an ordinary console source key. It
requires exactly one balanced F13-F24 output cycle plus a two-second duplicate/late
output quiet window and records no device-attribution or compatibility-tier claim.
On 2026-09-07 the operator confirmed the exact G13, mapped G1 to hold F24 until
release, verified G1 tile/photo response in Rehearsal, switched deliberately to
normal output, and operated only physical G1 during the armed witness. The record
passed every assertion with one F24 down/up, zero selected NumPad guard events,
zero duplicate or unbalanced output, final output released, a completed 2,012 ms
quiet window, no reader fault, and completed console cleanup. Its SHA-256 is
`8D1AA1A6F25A5FC197A5D9FA79007C81017453D6B0B2CDED15323CAF60F5E84A`.
The JSON correctly retains `deviceSourceAttribution: none`; the attended operator
record supplies the narrow G13/G1 attribution and does not establish pass-through.

On 2026-09-04 an initial broad Logitech lighting path was rejected after it changed
the owner's protected G910 rather than the G13. Tappy removed that path. The owner
then confirmed that the exact-interface `0x07` implementation changed the physical
G13 to purple and left the G910 under its normal lighting control. This proves the
targeting correction and single-zone RGB report on the attached unit, but does not
replace other scenarios. Subsequent finite input/output, held-unplug and reconnect
passes are credited separately above; the lighting result does not prove them.

The finite verifier and its safeguards are described in
[`HARDWARE_TEST_STATION.md`](HARDWARE_TEST_STATION.md). Its passing narrow record does
not substitute for the remaining promotion gates; “code-supported” is still the
strongest accurate label.

## Primary protocol and platform sources

- Microsoft's [`RID_DEVICE_INFO`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rid_device_info)
  distinguishes `RIM_TYPEHID` from keyboard and mouse input, while
  [`RID_DEVICE_INFO_HID`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rid_device_info_hid)
  exposes VID, PID, usage page, and usage for the top-level collection.
- Microsoft's [`RAWHID`](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-rawhid)
  defines the size/count/raw-data envelope delivered through Raw Input.
- Microsoft's [`DEVPKEY_Device_ContainerId`](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/devpkey-device-containerid)
  documents the physical-device grouping evidence used by Tappy; matching VID/PID
  alone is never used to merge interfaces.
- The upstream Linux HID identifiers list the G13 as product `C21C` in
  [`hid-ids.h`](https://github.com/torvalds/linux/blob/940de590b839f71d6dc846160534bf202401b8b7/drivers/hid/hid-ids.h#L938),
  and the upstream G13 driver documents the report ID/joystick/button shape and
  event interpretation in
  [`hid-lg-g15.c`](https://github.com/torvalds/linux/blob/940de590b839f71d6dc846160534bf202401b8b7/drivers/hid/hid-lg-g15.c#L65-L69)
  and its
  [G13 event path](https://github.com/torvalds/linux/blob/940de590b839f71d6dc846160534bf202401b8b7/drivers/hid/hid-lg-g15.c#L691-L734).

Tappy's implementation was independently written from these public platform and
protocol facts; Linux implementation code was not copied. An owner-authorized
internal donor audit found no reusable G13 or SpacePilot implementation, and no
donor code, repository history, or logs were copied into Tappy.

The 3Dconnexion SpacePilot Pro is a separate vendor-HID candidate. It can eventually
reuse Raw Input transport, explicit selection, identity, lifecycle, and cleanup
concepts, but it does not share the G13 report protocol or decoder.
