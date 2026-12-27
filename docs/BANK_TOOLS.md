# Bank tools and recovery

## Compare, copy or move assignments

Confirm a controller and open **Bank tools**. This switches all tabs to Rehearsal. Choose a source and destination, then **Compare / copy**. Nothing changes until you confirm **Apply preview**.

- **Export** writes the source bank as a version 1 .tappy-bank.json file. It includes assignments and their text and commands. Store it privately.
- **Import** previews a trusted file against the destination. To copy across devices, export from the first tab, then open the file on the second.
- Matching uses exact control IDs. Equal control counts or similar printed labels do not establish compatibility. Unavailable controls, reserved bank buttons and incompatible assignments are skipped. Combination mappings require an existing matching combination.
- **Add**, **Replace**, **Same**, **Skip** and **Keep** describe the merge. Destination-only mappings, the bank name, layout, navigation, gesture rules and other banks stay in place. Search filters the report only. Apply includes every previewed change.
- The preview shows action types without displaying command contents. Import only files you trust. Gesture rules follow their referenced assignments. Review changes before enabling output.

## Batch changes and guided discovery

Group-select tiles on the main layout. Select a mapped template tile and open **Bank tools**. Choose its source bank and the destination bank. **Preview batch copy** clones the template assignment onto group-selected controls. **Preview batch clear** removes mappings from that selection only. Release controls before applying. A changed device, layout or destination requires a new preview.

**Learn controls** tracks unique presses on the confirmed controller while the walkthrough is open. Press and release the suggested controls, then try additional controls on learned layouts. The count covers known assignable controls. It cannot prove that every physical button has been discovered. Windows still receives pass-through input. Save the layout to retain learned controls. The walkthrough does not save an ordered input log.

## Back up and restore a device slot

Open **Profile history**, choose the slot and use **Back up slot**. A .tappy-slot.json file contains the editable slot, including unsaved changes, commands and private text. It excludes other slots, separate workspace gesture settings, animations and archive history. Keep separate copies of those files for a workspace backup.

Use **Restore backup** to review the counts and confirm replacement from a trusted file. Restoration preserves the current slot for recovery, clears automatic reconnect and requires fresh identification in Rehearsal. Bank changes also save a pre-change snapshot. If the final save fails, retry saving before exiting.

Startup checks the primary, last-known-good copy and up to 20 committed history files in descending order. Uncommitted temporary files are ignored. Damaged primary and fallback files are quarantined. Unsupported newer schemas stop loading without automatic downgrade. Use the corresponding newer Tappy build to open them. After recovery, review assignments and identify the device again.

## Tappy Doctor

Open **Device readiness → Run Tappy Doctor**. The four checks cover controller metadata, saving and reloading a synthetic profile, Rehearsal suppression and overall build readiness. They use a temporary folder and simulated output. Live devices and existing output modes remain unchanged. Physical routing, shortcut availability and disconnect behavior require separate checks.
