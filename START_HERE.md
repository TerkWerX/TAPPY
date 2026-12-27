# Tappy project-start package

[Tappy master checklist](docs/TAPPY_MASTER_CHECKLIST.html) · December 27, 2026 · [Studio guide](docs/STUDIO.md) · 1,261 passing tests. Phases 7–12 have local implementations. [Joyride rehearsal guide](docs/JOYRIDE.md) covers phases 13–24. [Steam MIDI and surface rehearsal](docs/WORKBENCH.md) covers phases 25–36. [Wired Steam MIDI](docs/STEAM_USB.md) covers phases 37–42. Attended verification remains open.

[Bank tools and recovery](docs/BANK_TOOLS.md) covers bank transfer, batch edits, guided learning, slot backups and Tappy Doctor.

[Gestures and sequences](docs/TRIGGER_POLICY.md) covers opt-in timing, toggle cleanup, temporary banks, two-device chords and leader rules.

Tappy is an early-development TerkWerX sister application to Tippy. It turns dedicated
USB numpads, compact keyboards, gaming keypads, macro pads, and—when deliberately
selected—even a full keyboard into a programmable hand-operated control surface.

This folder is intentionally separate from `F:\TIPPY`. Starting Tappy must not
modify Tippy, reuse Tippy's application identity, or place build output inside a
website synchronization folder.

## Files in this package

- [`_PROMPT.md`](./_PROMPT.md) — the original bootstrap brief, retained as historical
  input; later owner decisions are recorded in the living decision and release docs.
- [`docs/PROJECT_TEMPLATE.md`](./docs/PROJECT_TEMPLATE.md) — the living product,
  architecture, safety, testing, and release specification.
- [`docs/TIPPY_REUSE_MAP.md`](./docs/TIPPY_REUSE_MAP.md) — a component-by-component
  guide to what should be reused, generalized, adapted, or replaced.
- [`docs/ASSET_INVENTORY.md`](./docs/ASSET_INVENTORY.md) — the protected source-image
  inventory, completed derivative handoff record, and rules for future use.
- [`docs/TESTING.md`](./docs/TESTING.md) — exact automated, package, descriptor, and
  physical-evidence boundaries.
- [`docs/LOGITECH_G13.md`](./docs/LOGITECH_G13.md) — exact G13 identity, implemented
  protocol boundary, public sources, and uncompleted HIL gate.

## Current bootstrap checkpoint

The local repository, architecture, decision record, test projects, Raw Input
keyboard slice, K15 ContainerId grouping, and dedicated G13 provider are established.
The latest September 28 local Release verification is 989 passing tests (Core 151, Windows 301,
App 434, Input Broker 16, G13 HIL tool 25, Output Witness 62). The
[identification-feedback checkpoint](docs/IDENTIFICATION_FEEDBACK_CHECKPOINT_2026-09-28.md)
names the Windows-held key blocking capture, without changing the neutral guard
or clearing keys automatically. This patch is local only; TESTBED's frozen
September 27 candidate remains unchanged and has its own 966-test record. The
[release-hardening review](docs/RELEASE_HARDENING_2026-09-27.md) records local shutdown,
recovery and save-reliability fixes without promoting a public binary release.
Those changes are now committed locally and verified from a fresh checkout; the
[September 27 checkpoint](docs/LOCAL_CHECKPOINT_2026-09-27.md) identifies the new
unarmed kit and the remaining attended checks. It supersedes the older kit for
testing this behavior, without overwriting that historical evidence.
The later [Ctrl+Alt+Esc checkpoint](docs/EMERGENCY_SHORTCUT_CHECKPOINT_2026-09-27.md)
failed the attended shortcut check because of a Chrome Remote Desktop conflict.
The owner selected **Ctrl+Shift+Backspace** instead (D-046); its
[replacement checkpoint](docs/BACKSPACE_SHORTCUT_CHECKPOINT_2026-09-27.md) passes
the local build/package checks. Its attended Rehearsal-only/no-held-output
shortcut precheck also passed: the owner confirmed that Chrome Remote Desktop
stayed connected, Notepad retained focus and Tappy disarmed in the background.
The held-F24 emergency-stop check also passed with matched saved evidence and
the owner's confirmation of held-key shortcut ordering and restored Rehearsal.
Later interactive diagnostics found Windows still reporting End held, blocking
re-identification. The NumPad1/F24 witness does not monitor that alias, so overall
shortcut acceptance remains blocked despite its narrow F24 result.
An earlier manual-recovery snapshot reports all keys released; the owner then
confirmed both pads could be re-added with their assignments intact. Recovery
is verified. An attended comparison then reproduced End-down after adding and
releasing Shift while 1 stayed held, with Tappy closed; holding 1 alone ended
neutral. The trigger can occur independently of Tappy, but the responsible
input-stack component and a safe mitigation remain unverified. That comparison
ended non-neutral; recovery after it is not yet confirmed. D-048 selects **Pause/Break** alone for the current local source.
Older kits are unchanged. Attended verification remains open under H002.
Targus held-unplug and the complete mouse/tray recovery checklist remain separate
gates. A recovered re-identification issue remains open for diagnosis. Earlier
attended results remain scoped to their original candidate.
Multi-device tabs,
remembered reconnect, model-specific numpad/Tartarus layouts, MIDI/Fire input,
lighting, OLED modes, bank routing, combinations, and layout tools have since
extended the first slice. The
[first-milestone audit](docs/FIRST_MILESTONE_AUDIT.md) separates passing software
and historical hardware evidence from the incomplete attended Raw Input numpad gate;
keep `F:\TIPPY` read-only and consult the living docs before changing scope.

The prompt deliberately treats per-device keyboard suppression as a separate,
security-sensitive engineering decision. Device-specific Raw Input can identify a
keyboard, but it cannot by itself prevent that keyboard's original keystrokes from
reaching every other application. The owner approved the optional signed-filter track
on 2026-09-04. Its deterministic activation gate, versioned protocol, unsigned KMDF
lab scaffold, tested managed wire client, and status-only broker service scaffold are
present. The driver and service have never been installed or loaded; no installer
feature or exclusive UI is enabled, and the broker has no command that can arm
suppression. Tappy must never pretend otherwise.
