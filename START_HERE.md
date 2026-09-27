# Tappy project-start package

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
The latest September 27 local Release verification is 966 passing tests (Core 151, Windows 280,
App 432, Input Broker 16, G13 HIL tool 25, Output Witness 62). The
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
the local build/package checks. Check it with all
controllers in Rehearsal and no held keys before another output witness. Earlier
attended results remain scoped to their original candidate; no physical shortcut
pass is claimed for the replacement yet.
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
