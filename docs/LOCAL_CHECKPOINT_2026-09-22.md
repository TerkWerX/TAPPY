# Local verification checkpoint — 2026-09-22

## Outcome

The owner-approved local work is complete: historical G13 evidence is reconciled,
the changes are saved in local Git commits, a fresh local checkout passes software
and package checks, and an unarmed one-keypad verification kit is prepared.

**This does not complete the physical first milestone or driver certification.**
No TESTBED/SSH access, hardware capture, input injection, driver action, GitHub push,
website deployment or Tippy change occurred. Existing controller assignments were
not modified. The kit is unsigned and has not been run interactively on TESTBED.

## Exact candidate and verification

Candidate: `a681a640411f142eca0ede981d5163b492caf151`.
The package and kit both record `source.dirty: false`. The candidate was built in
a new detached local clone created with `--no-hardlinks --no-checkout`; no previous
checkout's build output was copied into it. The clone remained clean after all
checks. A later documentation-only commit records these results; it does not
change the tested candidate or relabel its manifests.

| Check | Result |
|---|---|
| Locked restore and Release solution build | Passed; 0 warnings, 0 errors |
| Six .NET test suites | 925 passed; 0 failed, 0 skipped: Core 151, Windows 279, App 392, Input Broker 16, G13 HIL 25, Output Witness 62 |
| Package-provenance script checks | 7 passed; separate from the .NET total |
| Keypad-kit safeguard script checks | 12 passed using inert fixtures; no physical capture/output |
| Clean-checkout `dotnet format --verify-no-changes --no-restore` | Passed |
| Actual published and freshly extracted portable application | Both passed registry, profile round-trip, Rehearsal-no-output and Doctor readiness checks; `injectedInputCount: 0` |
| Manifest build inputs and dependencies | All recorded hashes match; exactly 15 declared project lock files, no scratch-project locks |
| Self-contained witness and descriptor probe | Locked publishing and `--help` passed; no device enumeration or capture invoked |
| Actual kit integrity | All 12 static payload files match the manifest; exactly 13 files including the manifest, no extra files |
| All four launcher scenarios without `-Arm`, from outside the kit folder | Exit 0, integrity checks only; no physical-results `artifacts` folder created |

Toolchain recorded by the package: .NET SDK `10.0.401`, PowerShell `7.6.6`, Windows
`10.0.26200`, target `win-x64`. GitHub CI was not triggered for these local commits.
The prior published checkpoint's CI result is separate evidence.

## Corrections exposed by the clean-checkout work

- Package provenance now follows the solution's declared projects instead of
  including ignored scratch dependencies.
- The descriptor probe and output witness now declare and lock their own
  self-contained Windows publishing settings. The first kit attempt was refused
  by locked restore; locked restore was not bypassed to make it succeed.
- `.editorconfig` now matches the existing LF C# policy in `.gitattributes`.
  The initial working folder had mixed line endings that masked a formatter
  discrepancy exposed by a clean checkout. No C# logic or application behavior was
  changed by these corrections.
- The kit launcher saves an incomplete start, exit code and validated aggregate
  evidence references for each future armed check. It does not convert missing,
  failed, mismatched or interrupted evidence into a pass. It cannot independently
  prove physical device identity or the operator's actions.

The initial `local-checkpoint-20260922` attempt and the intermediate
`local-checkpoint-20260922-final` folder are retained as superseded local evidence.
Use **`local-checkpoint-20260922-verified`** below for the prepared kit.

## Local artifacts and integrity

All artifacts below are ignored local files, not published release downloads.

- Root: `F:\TAPPY\artifacts\local-checkpoint-20260922-verified`.
- Fresh checkout: `source`; the six TRX files are under
  `source\tests\<suite>\TestResults\tappy-tests.trx`.
- App package: `package\Tappy-0.1.0-Portable-x64.zip` (77,461,313 bytes).
- Kit: `keypad-kit`; start with its `README.md` when preparing the later attended run.
- Readiness reports: `source\artifacts\staging\tappy-portable-f25e42876176437ba54b0f01b9287d94\published-readiness.json`
  and `archive-readiness.json` in the same directory.

| Artifact | SHA-256 |
|---|---|
| App ZIP | `0431EBEC1029F253B509A4C8BC70B5E9F1A08FBAE9A497348B10138BED41DCFC` |
| Portable manifest | `9DA82F7567A39744885B15669F554EECD05B50BA87703F5C1F805B663E96635F` |
| Kit manifest | `56D67CF2B742BD6F144A45DDE6C54C0749E673DCF5431D99B1BD4393B2DCE0C6` |
| Kit `app/Tappy.exe` | `5B00BB9659BD93EB0F91F9DF69DCFEA23127364B546D454A62A72B9201BF6F74` |
| Kit `witness/Tappy.OutputWitness.exe` | `6943A31D7E9AAA28F8C8C8D4FBEF95F1FE9947D1499DDD111FFD1DF12F6F7422` |
| Kit `probe/Tappy.DeviceProbe.exe` | `9CCF504B5221517243259B695D59D82025972993DBA84DE9787F5C372F76AC54` |
| Either readiness JSON | `5E5C62EFB2BCBB372765FA3A943C877BB3533FA63641A91FA647E3801DE145CC` |

Hashes identify these particular files; they are not publisher signatures.
Earlier candidate binaries have different hashes and are not silently substituted.

## Remaining attended work — not a G13 restart

The [hardware evidence index](HARDWARE_EVIDENCE_INDEX.md) credits the completed G13
input, normal output, held-unplug, reconnect, Emergency-stop recovery and sleep
presentation results with their original scope and tested binary. A new document
or commit hash alone is not a reason to repeat them.

One Targus PAUK10U is the chosen representative for the separate Raw Input keypad
path. The prepared [quick start](KEYPAD_VERIFICATION_QUICK_START.md) covers focused
Rehearsal, normal hold/repeat, emergency-stop and held-unplug checks, with the
[operator procedure](FIRST_MILESTONE_OPERATOR_RUN.md) and
[record template](FIRST_MILESTONE_RECORD_TEMPLATE.md) covering the remaining
visual, identification, isolation, reload, recovery and privacy observations.
Neither both identical Targus pads nor every supported controller must be retested
to finish this first milestone.

The app and diagnostic tools are self-contained, but the launcher needs PowerShell
7.2+ (`pwsh`); that prerequisite has not been checked on TESTBED in this session.
No protection or execution-policy bypass is included. If Windows blocks the
unsigned kit, stop and review that before any physical testing. Preserve existing
profiles, explicitly arm one check at a time, and leave Rehearsal enabled afterward.
