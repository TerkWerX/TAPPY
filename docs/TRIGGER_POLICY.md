# Gestures and sequences · December 26, 2026

## Using the local build

1. Confirm a controller in Rehearsal. Map the actions you want to use in the active bank.
2. Select a physical control and open **Gestures and sequences**. Opening the editor puts all tabs in Rehearsal and leaves them there. Release held controls before saving.
3. Choose the trigger and an existing action control or temporary bank. For a cross-device pair, confirm the other controller first. For a leader, choose the ordered steps. Select **Add rule**. Remove a saved rule to change it.
4. Check the rules before enabling output. Windows still receives pass-through input.

For example, map three buttons to three actions. On the first, add **Double tap** pointing to the second and **Long press** pointing to the third. A short solo tap keeps the first action. A toggle requires a held or repeating assignment. Press again to unlatch it before changing banks. Rehearsal and emergency stop clear latched output.

Temporary banks apply to ordinary mappings. The saved bank and its LEDs stay unchanged. The status line shows temporary routing. Bank navigation and existing same-device combinations keep their own handling. Cross-device rules currently pair one control on each of two devices. Members cannot overlap other chord rules in the same bank. An additive pair keeps both individual actions. A consuming pair delays ordinary dispatch by up to 60 ms of recognition time and suppresses both singles on a match. The chord action runs on the source device after final release. Both participants must be in the same output mode.

Rules reference assignments by device, bank and control. Editing or restoring a referenced assignment changes what the rule executes. Rules live in **device-tabs.json.gestures.json** beside workspace settings, outside individual profile history. Include that file in workspace backups. The file stores IDs and trigger choices, without captured typing or copied action payloads. If it cannot be read, preserve it and restore a known good copy before enabling output.

## Timing and scope

M009 supplied the reference model. The engine now uses monotonic time and an on-demand timer for pending actions. The thresholds below are recognition rules. Scheduling and device latency can add time. Cross-device overlap is limited to pairs. Larger same-device groups continue to use the existing combination engine.

## Priority and timing

1. Stop, disconnect of any participant, loss of capture, lock, sleep or session replacement wins even at an exact deadline. Drop pending work, release owned holds and restore any temporary layer. Never replay a canceled tap. Freeze the source session generation, layer and binding at first press. Ignore repeats.
2. A dedicated leader consumes only explicitly opted-in control IDs. Accept the next matching token strictly before 750 ms from leader release. Use at most four tokens total with a single deadline. Reject ambiguous prefixes at edit time. Timeout or mismatch cancels without replay. Do not store raw typing or payloads.
3. Existing same-device combinations retain release-based resolution. Largest complete match wins, tied largest matches cancel. A consuming cross-device chord reserves its members for up to 60 ms from first down. All must overlap before that deadline. Resolve the largest recorded match on final release. A tie cancels. With no overlap, resume individual recognition using original timestamps. Additive chords do not delay or retract individual actions.
4. Dual role uses a temporary layer at 200 ms of continuous hold or on an earlier non-chord partner press. Apply it before routing the partner and unwind on release. An early solo release produces a tap. Do not mix dual role with double or long on the same trigger.
5. A long press commits once at 500 ms, including release exactly at threshold. A shorter release is a tap. If double is enabled, defer that tap for 250 ms from release. A second press strictly before expiry claims it. Emit double on the second short release. A long second hold instead emits only long. At expiry emit the first tap and treat a later press independently.
6. Ordinary bindings have zero extra delay. Unrelated controls bypass pending recognition. A consuming chord window and hold thresholds run from the same first press and never stack. On release before the chord deadline without overlap, the key can no longer complete a chord. Resolve it immediately through its individual rule.

Use monotonic elapsed time. Process cancellations first, then elapsed deadlines, then the event at that timestamp. In the editor show consuming delays and conflicting assignments before activation. Physical latency, device routing and manual editor acceptance remain open.
