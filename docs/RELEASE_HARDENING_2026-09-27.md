# Local release-hardening review — September 27, 2026

The owner requested a review of code that behaves like a prototype despite a
finished-looking interface, and fixes rather than a feature expansion. This pass
prioritized shutdown safety, truthful recovery, preservation of user work, corrupt
settings, and stale UI claims. It is not an exhaustive security audit or a release
approval.

Follow-up: the owner subsequently authorized a local commit and clean-checkout
build. The [new checkpoint report](LOCAL_CHECKPOINT_2026-09-27.md) identifies the
committed candidate and unarmed kit. The worktree audit below remains its original
historical evidence; its manifests are not relabeled.

## Problems corrected

| Finding | Correction |
|---|---|
| A pending zoom save could deadlock the UI during Windows session ending; output cleanup waited behind that save. | Both exit paths stop output before persistence. The final profile save includes the latest in-memory zoom without awaiting a dispatcher-bound layout save. |
| A failed profile save could be swallowed and still produce a clean-exit marker. | Profile, window and animation save results participate in shutdown success. A normal exit defaults to keeping the app open if persistence or output release failed. Continuing anyway preserves the recovery marker. |
| One failed device tab could prevent the remaining tabs from stopping, saving or disposing. | Each tab is attempted independently, shared resources are still disposed, and failed output cleanup interlocks normal output with a persistent warning. |
| The recovery warning promised no automatic activation, but startup still restored saved confirmation after an unclean session. | Recovery launches and last-known-good profile recovery require deliberate identification/confirmation. Assignments are retained. Healthy startup/reconnect and the existing sleep policy are unchanged. |
| Manual profile saves and animation autosaves could throw into the UI. | Expected save failures are shown as unsaved changes; open edits are retained. The animation editor offers a default-No discard confirmation on close. |
| Saving a recovered animation library could copy a corrupt primary over the good backup. | Only a validated primary can replace the backup. If neither saved copy is readable, saving refuses to overwrite them. Temporary save files are cleaned up on failure. |
| Syntactically valid but malformed window settings could prevent startup. | Null dictionaries/entries, invalid dimensions, nonfinite positions and unknown modes fall back to usable defaults. Loading alone does not rewrite the file. |
| The Fire OLED diagnostic still claimed it had never been tried on hardware. | The label and confirmation now acknowledge attended spot checks while explicitly withholding a complete certification claim. |

Existing JSON `null` session markers now count as unclean, and the current
assembly supplies the marker's version instead of a hardcoded value. The animation
editor also releases its device-tab subscription on close. CI now checks formatting
explicitly, in addition to verifying that the build did not modify tracked source.

The shutdown change removes a dispatcher deadlock; it does not promise a hard
deadline for an arbitrarily stalled disk or hardware call. An incomplete save or
unconfirmed output release is never promoted to a clean result.

## Verification

- Release solution build: zero warnings and zero errors.
- **958 .NET tests pass**, none failed or skipped: Core 151, Windows 279,
  App 425, Input Broker 16, G13 HIL tool 25, Output Witness 62. This adds 33
  regression cases to the previous 925-test checkpoint.
- Seven portable build-input checks and twelve unarmed keypad-kit checks pass
  separately from the .NET total.
- The actual published app and a fresh ZIP extraction pass `controller-registry`,
  `profile-round-trip`, `rehearsal-no-output`, and `tappy-doctor`, each reporting
  `injectedInputCount: 0`.
- `dotnet format Tappy.slnx --verify-no-changes --no-restore` and
  `git diff --check` pass. Existing local CRLF files were mechanically normalized
  using the formatter to match the already-committed LF policy; this adds no
  unrelated source diff.

The tests include the actual headless WPF session-ending path with pending zoom
and an asynchronous save, save-failure marker retention, nonpumping dispatcher
completion, independent multi-tab cleanup, recovery identity gating, malformed
window settings, and animation backup/error handling. A new editor test caught a
missing `InvalidDataException` handler; it was fixed before the final passing run.
No normal UI, input capture or real output was started. Dialog appearance and
attended controller behavior are not established by these headless tests.

## Local artifacts and boundaries

The package and its provenance manifest are retained under
`artifacts/release-hardening-20260927/package-verified/`. They are unsigned local artifacts,
not downloads or a new public release. The manifest correctly records
`source.dirty: true`: this is an uncommitted worktree audit on top of
`e13f23e16377c7881049ad2d9a460edb84ba57da`, not a new clean-checkout or GitHub CI pass.
Test results are in `tests/<suite>/TestResults/tappy-tests.trx`; retained readiness
reports are `published-readiness.json` and `archive-readiness.json` under
`artifacts/staging/tappy-portable-2e714057db194bdeac404a881bcbff95/`.

The final ZIP's SHA-256 is
`C5A043984EC1AF006BDA87448A1549A7490E5043A9F0E7624F43E9D1E38B7F07`;
the manifest's is
`74BD308A60BC5E5F38F186B28BAE0B5017EA6BEE4F029EC22CB9F0F2716B0FB9`.
The three published payload files were rehashed against that manifest. These
hashes identify the local artifacts; they are not publisher signatures. Earlier
attempts under the same audit root were retained, not overwritten.

The frozen [September 22 kit](LOCAL_CHECKPOINT_2026-09-22.md) is unchanged and
does **not** contain these application fixes. Select and freeze a new reviewed
candidate before claiming that a future attended run verifies today's changes;
do not silently replace files inside the old kit.

Remaining release gates include the representative Raw Input keypad acceptance
record, signing/distribution and clean-machine acceptance, accessibility and
physical performance evidence, and the separately scoped driver/security/
anti-cheat work. Historical G13 results remain credited at their original scope.
No TESTBED access, SSH transfer, device/driver change, Git commit or push, website
deployment, or Tippy modification was performed in this pass.
