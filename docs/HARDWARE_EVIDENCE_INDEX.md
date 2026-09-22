# Hardware evidence carried forward

Reconciled 2026-09-22 from the preserved TESTBED records and owner observations.
This index credits completed tests without turning an application check into
driver certification or a complete model-wide Controller Passport.

## G13 — completed checks, not a request to start over

The September 16 recovery session and September 17 sleep-resume follow-up contain
both attended observations and focused-console output reports. The latter's JSON
deliberately has `deviceSourceAttribution: none`; the accompanying attended record
supplies the physical G13/G1 attribution. Neither source should be ignored.

| Check | Evidence and result | Scope |
|---|---|---|
| Input-functional sweep | September 7 finite verifier: 39 controls, balanced cycles, simultaneous sets and stick checks passed | Exact G13 and recorded build; not output or latency evidence |
| Normal mapped output | September 17 G1 held-F24 run `ad497aae4e0641f2ae5645026a8cee3d`: Passed, one down/up, all assertions true | Attended G13/G1 output check |
| Unplug while holding mapped output | September 17 run `73d27bb301de4a09aa63d16ad9ad6b52`: Passed, one F24 down/up, 2,006 ms quiet window, no final held output | Physical held-G1 unplug attested by owner; output release instrumented |
| Replug recovery | Owner explicitly confirmed photograph/layout returned, Rehearsal was checked, and no repeated identification was needed | Completed attended reconnect observation |
| Emergency-stop recovery interlock | Owner confirmed Emergency stop followed by unplug/replug left G13 unconfirmed | Completed attended activation check; not a separate instrumented release measurement |
| Sleep/wake presentation | Owner woke TESTBED with the touchpad and confirmed the controller stayed in place | Completed attended presentation check; G13-triggered wake was explicitly deferred |

Preserved local records (ignored, not automatically published):

- `artifacts/testbed-resume-20260916/SESSION.md` includes the earlier normal-output
  and held-unplug results, the initial ambiguity and its operator clarification.
- `artifacts/packages-20260916-sleep-resume/TESTBED-HANDOFF.md` explicitly records
  the later normal-output, held-unplug, reconnect and Emergency-stop observations.
- That follow-up's tested `Tappy.exe` SHA-256 is
  `D2FD0164271E44CBB02118BA1911D97097E6E596E8317F2FDCF0332997704319`.
- Normal-output JSON SHA-256:
  `E7B4B3FB44ABFAB6F8D9DE9B2DB1E9AA620E7352DA41B178C7F766179E3CA737`.
- Held-unplug JSON SHA-256:
  `1255037113B64E97E9C75B5B7C7F1DF2316140C8D0538215C79582050614149A`.

The directory name is September 16; its follow-up observations occurred September
17 local time and the retrieved JSON timestamps fall on September 18 UTC. These
are the same recorded runs, not three independent repetitions.

## Remaining first-milestone input path

The kickoff requires one spare Raw Input keyboard/numpad. The G13 uses the separate
`LogitechG13InputProvider`; standard keypads use `RawInputKeyboardProvider`. Existing
G13 results prove their stated G13 behavior, not the keyboard provider's complete
physical vertical slice. One Targus PAUK10U is the chosen representative; neither
both identical Targus units nor every supported controller is a first-milestone
prerequisite. The owner recalls that the previous held-unplug runs may have been
G13-only; no new Targus pass is inferred from that recollection.

Existing Targus visual/layout, Num Lock and two-device observations remain useful.
The missing focused normal-output/held-unplug evidence and other unrecorded
keyboard-slice observations must be established on the reviewed candidate. Use the
[keypad quick start](KEYPAD_VERIFICATION_QUICK_START.md), with the detailed
[operator procedure](FIRST_MILESTONE_OPERATOR_RUN.md) as the acceptance reference.

## Carry-forward and retest policy

- Do not overwrite historical records, turn pending rows into passes, or erase
  successful observations because another checklist is incomplete.
- Keep each result's device, build, scenario and attribution limits explicit.
  Linking reports to their attended notes closes a documentation gap, not a new
  physical test.
- A new photo, document, packaging manifest or commit hash does not by itself
  justify repeating every hardware test. Review changes to the relevant input,
  ownership, activation and cleanup paths before choosing regression checks.
- A changed provider, disconnect/cleanup behavior or driver merits targeted tests
  of that affected path. Historical passes still stand for their recorded build;
  they are not silently relabeled as new-build results.
- Preserve unrelated successful G13 work. A representative keypad check does not
  certify every keyboard, Bluetooth transport, MIDI controller or filter driver.
