# Inhabitable Isles v0.9.26 validation

Target: **Bannerlord 1.5.7 / War Sails 1.3.7**, Player Settlement 7.5.0 Steam fork.
Destination: existing main Workshop item **3767263102**.

## Release decision and evidence boundary

On 11 November 2026 the maintainer explicitly requested the main Steam update be published **before** their hands-on tests. Build/static checks and actual caller-patch probes are required first. Landing, construction, siege, campaign soak and copied-save checks remain unperformed unless individually recorded below. A published artifact is not a passed campaign test.

This release derives from the 1.5.6 beta, not the untested Homesteads/provider development branch. Historical 1.5.6 Sandbox initialization evidence does not validate v0.9.26. The separate beta and deprecated 1.4.8 content packages are preserved.

## Change and compatibility findings

The [official 11 November release announcement](https://www.taleworlds.com/en/News/611) confirms 1.5.7/1.3.7 live on PC. The installed game was build **26566465**, with both downloads complete.

- Existing island/core API references resolve against 1.5.7; the general navigation and settlement patch signatures remain available.
- The old Player Settlement crafting helper references removed `CreateTownOrder(Hero,int)`. Its two exact load/construction callers now redirect to an Isles bridge using native `CreateTownOrder(Town,Hero,int)`.
- The bridge retains upstream registration ordering, six loop indices, slot availability checks, random-hero selection and partial failure state. It does not regenerate existing registered towns or run unrelated crafting work.
- The existing exact-binary Player Settlement Fixes siege-scoring redirect is retargeted to 1.5.7/1.3.7. Removed Objective and crafting tokens remain in untouched dependencies; validated caller redirects prevent their intended paths from calling them.
- No dependency binary is edited or redistributed. No new save keys, save-schema version or provider migration is introduced.

## Automated verification — passed 11 November 2026

Commands from the release worktree:

```powershell
.\BuildLocal.ps1
.\VerifyBeta.ps1
.\Verify157Compatibility.ps1
```

The exact-version build succeeded without a mismatch override. The legacy-named verifier passed game/DLC/PS manifests, Harmony dependency ordering, core API signatures, fleet optional-getter/version fixtures, removed-API checks and stable identity checks.

An independent native API audit resolved **122 type references and 309 member references**, with no Isles resolution failures or type-kind mismatches; **28 ordinary Harmony targets / 70 target-bound parameters** resolved. The three dependency caller redirects have separate real-runtime evidence below.

`Verify157Compatibility.ps1` compiled and ran the production logic against real dependencies in isolated **.NET Framework** processes: **68 assertions passed** (63 valid-fixture assertions, three changed-PS-file rejections, two changed-Fixes-file rejections).

- Both actual crafting callers receive exactly one owned transpiler; repeated installation adds no duplicate target.
- Removing either caller independently makes verification and release readiness fail. Reinstall restores both required redirects.
- A test-only injected failure during the second actual Harmony installation rolls back the first caller. No partial crafting patch set remains; a subsequent install succeeds.
- Repeated shutdown removes both crafting callers and readiness.
- The actual AI caller transpiler installs, verifies ownership, loses readiness after unpatching, and reinstalls successfully.
- Mismatched game/DLC and a missing core owner are rejected. Copies of the real PS and Fixes DLLs with altered bytes are rejected by their fingerprint gates without touching installed dependencies.
- The production generic registration loop passes target-town forwarding, all six iteration indices, availability gating, candidate-list/random-selector forwarding, chosen-hero preservation, existing-town idempotency, empty-hero handling, null/read errors and upstream partial dictionary/list failure semantics.

No crafting caller, campaign callback or game-engine entry point is invoked by the headless probe. These are actual patch-installation and algorithm results, not campaign execution results.

Verified candidate DLL SHA-256:
`EF0D1F49BF55278B4C2E824903DC311A3EBE0C43A54AA2C1F57CF27B76545EA5`.

## Tested dependency identities

- Player Settlement 7.5.0, Steam fork 3720376888: `74F9AB2EBC82BDC755886C6AD0802500C2DF89015D7C65CD5018C543DBF18119`.
- Player Settlement Fixes 1.0.0.0: `A74DD0ED13470240074DFE2A52295A33CB6235A1B6A0AE739FCD0B0D8DD8D1AC`.
- Game/DLC target: 1.5.7 / 1.3.7. Harmony baseline: core 2.4.2.0.
- Stable identity: module BLWarsailsInhabitableIslands, launcher v0.9.15, assembly 0.9.21.0. Release/file versions: 0.9.26 / 0.9.26.0.

## Packaging, publication and local cheat setup

`PackageRelease.ps1` allows only the five Isles payload files and README.txt, reopens the ZIP and checks each entry's SHA-256 against its source. Actual ZIP, upload, public visibility and downloaded-payload evidence must be recorded after those actions succeed; this document does not predeclare them passed.

Packaging was executed successfully. The archive contains exactly those six allowed entries and all source/ZIP entry hashes agree. Artifact: `Inhabitable_Isles_BL-1.5.7_WS-1.3.7_v0.9.26.zip`; ZIP SHA-256 `069612302A4BFFE2F111C603EECE7DF0271ADBBFD05F0F94CF38A7208E64389C`. Its side-by-side package-verification.json records individual payload hashes.

Main Workshop publication and post-download verification: **pending Steam sign-in refresh handoff**; no completed new main-item upload is recorded here.
Local engine_config.txt was backed up and only `cheat_mode = 0` was changed to `cheat_mode = 1`. The before/after comparison confirms every other setting is preserved. LauncherData.xml remains unchanged. Evidence and original files are under the local `isles157-release-20261111/rollback` artifact folder.

Steam opened a **Refresh Sign In** dialog stating that the account logged in on another computer. The SDK reports `BLoggedOn=False`; publication, exact live-payload backup and final downloaded-main test setup are waiting for the user to refresh Steam sign-in. No new main upload has been attempted.

## Hands-on campaign checks — pending

Startup and `blwii.compat`; ordinary sailing/landing, walk/re-embark/port return; town/castle/village construction; crafting orders in new and existing custom towns; first hourly/daily ticks; trade and fishing; visitor/ferry recovery; Have Fleet off/on; hideout lifecycle; raids, sieges, native ferries/blockades; save/reload and several campaign days; repeated critical checks using the downloaded main artifact.

See BETA_TEST_MATRIX.md for reproducible rows. Teleportation prepares a test location but cannot establish that real shoreline transitions work.
