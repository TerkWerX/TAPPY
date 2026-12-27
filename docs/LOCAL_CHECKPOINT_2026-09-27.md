# Clean hardening checkpoint — September 27, 2026

## Outcome

The owner approved saving the reviewed hardening changes and preparing a new local
verification kit. Candidate **`09f3c95349fed067e886d2f85aa19037d43624f9`** is committed
locally, rebuilt from a fresh detached clone, and packaged with same-revision
diagnostic tools. Both the portable and kit manifests record `source.dirty: false`.

This completes local preparation, not physical acceptance or driver certification.
Nothing was transferred to TESTBED, armed for input capture, installed as a driver,
pushed to GitHub, or deployed to the website. Existing profiles and Tippy were not
modified. The app and tools remain unsigned.

## Verification

The fresh clone was created from the local repository using `--no-local`,
`--no-hardlinks` and `--no-checkout`, then detached at the exact candidate. No
working-folder source, local profiles, previous build output or private handoff
was copied into it. It remained clean after the complete build and tool publishing.
A subsequent documentation-only commit records the result without changing the
candidate, kit contents or their manifests.

| Check | Observed result |
|---|---|
| Locked restore and Release solution build | Passed; zero warnings and errors |
| Six .NET test suites | 958 passed, zero failed/skipped: Core 151, Windows 279, App 425, Input Broker 16, G13 HIL 25, Output Witness 62 |
| Package build-input checks | 7 passed |
| Unarmed kit-safeguard checks | 12 passed with inert fixtures; no physical capture/output |
| Clean-checkout formatting | `dotnet format Tappy.slnx --verify-no-changes --no-restore` passed |
| Actual published and freshly extracted app | Both passed registry, profile round-trip, Rehearsal-no-output and Doctor readiness; `injectedInputCount: 0` |
| Manifest provenance | Source revision/clean state match; every recorded build input and all 15 declared project locks rehashed successfully |
| Witness and descriptor probe | Locked self-contained publishing and `--help` passed; no descriptor enumeration or input capture |
| Final kit | All 12 static files match the manifest; exactly 13 files including the manifest |
| Four real launcher scenarios without `-Arm` | All exit 0 from outside the kit folder; no physical-results `artifacts` folder created |

Toolchain: .NET SDK `10.0.401`, PowerShell `7.6.6`, Windows `10.0.26200`, targeting
`win-x64`. These are local checks, not a new GitHub Actions result. The 19 script
checks are separate from the 958 .NET tests.

## Retained local artifacts

Root: `F:\TAPPY\artifacts\local-checkpoint-20260927-verified`.

- `source/` — exact clean candidate; six TRX files under
  `tests/<suite>/TestResults/tappy-tests.trx`.
- `package/` — audited portable ZIP (77,479,135 bytes) and its manifest.
- `keypad-kit/` — same-revision app, witness, probe, launcher and operator documents.
  Read its `README.md` before any future attended run.
- Readiness reports: `published-readiness.json` and `archive-readiness.json` under
  `source/artifacts/staging/tappy-portable-a0d12ef0a7984252b8de1307a53ceaad/`.

| Artifact | SHA-256 |
|---|---|
| Portable ZIP | `40125BBD36BD0A230719CD318DF327576F8E28AC1209E5E0308861A4EAE66B3B` |
| Portable manifest | `2D591B91692422C674CEB652776786564A85915188760B5C0A862F4873A33B77` |
| Kit manifest | `3B0EA38E295FF3E2C0F00FABAC9067C90C3FD9C10AC7194589F1D6DBD882B3A5` |
| Kit `app/Tappy.exe` | `2EEE9946FAA66CBC82EB14C11DF28E755BDB2A0A333CC6EA0D6CE12F669798C7` |
| Kit witness | `C1642B79885B734F84DA3EDFBDA0C728CBAA823871E2363A934D3C5FC85D65CB` |
| Kit descriptor probe | `D23BA74F1DEA8A1CD703D33F5B773BEB2954D6ED8C84D6505504CB081C16AD1D` |

Hashes identify these particular artifacts; they are not publisher signatures.
The [September 22 kit](LOCAL_CHECKPOINT_2026-09-22.md) remains unchanged, with its
original manifest hash verified. It is historical and must not be substituted for
this candidate when checking the new shutdown/recovery/save behavior. Earlier
dirty-worktree packages from the [hardening review](RELEASE_HARDENING_2026-09-27.md)
are also retained and are not relabeled as clean builds.

## Next attended work — still pending

1. When the owner is ready, transfer this complete kit to a new TESTBED folder,
   preserve existing profiles, and run its integrity-only preflight. The launcher
   needs PowerShell 7.2+; no SDK is needed for these self-contained executables.
   Use the kit README's packaged-tool commands; `OPERATOR_RUN.md` also retains
   developer/source-checkout command examples. If Windows blocks the kit, stop
   for review; do not disable protection.
2. With Rehearsal on and all controls released, review assignment editing, saving,
   orderly tray exit/restart, preserved layout/zoom and readable warnings on this
   exact packaged app. Fault-injection or corrupt-data tests require a separately
   prepared disposable test account/profile; never corrupt live user data.
3. Use one deliberately identified Targus PAUK10U for the remaining finite
   [keyboard-path checks](KEYPAD_VERIFICATION_QUICK_START.md), one scenario at a
   time. Every armed check still needs an attended `READY` acknowledgment and its
   separate manual record. No physical outcome is prefilled by this build.
4. Preserve failed/aborted evidence, restore original assignments and Rehearsal,
   and confirm no held output at closeout. Review the record before any milestone
   or release promotion.

Historical G13 results remain credited at their original scope. This is not a
request to restart the entire G13 campaign or retest every controller. Signing,
clean-machine distribution acceptance and the separately scoped driver/security/
anti-cheat review remain open.
