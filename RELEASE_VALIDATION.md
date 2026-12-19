# Inhabitable Isles release validation

## v0.9.29 island convoy candidate

On December 19, 2026, the exact Bannerlord 1.5.7 / War Sails 1.3.7 build, static and fleet checks, and all 103 compatibility assertions passed. The convoy probes exercised native order setters with map and campaign-time fixtures. They covered inbound and outbound port orders, refusal of a synthetic route when sea pathfinding fails, preservation of a valid selected port, and stalled-route retry and rejection.

The verified ZIP hash is `3BAA911367BA355146ACB098D6A4BD40F82EBD029E5F67871EEEE24F20E77684`. The module DLL hash is `F96520A42A6CD36F9BBF1DB9E9CF790DF5E241BDAB63B59BB0FBDF78D955DFFD`.

The affected save and incident logs were unavailable. Confirming live arrival, departure and recovery of the existing convoy pile remains a campaign test.

Steam accepted v0.9.29 on Workshop item **3767263102** at 11:35 a.m. Eastern on December 19, 2026. The submitted update showed manifest **7534883767553554389** awaiting moderation. A fresh Steam download returned last-approved v0.9.26, manifest **7357249617665249551**, with all five files matching the saved rollback copy. The submitted title, tags, preview, and required items were verified.

Nexus Mods listed v0.9.29 as the primary download for mod **14504**, file **77230**, with v0.9.28 under Old files. The public description and changelog reflect the convoy update. The file was undergoing Nexus scanning when checked.

The annotated GitHub tag `v0.9.29` identifies the source used for the verified package at commit `620342d4a1652b668eaebc7d5cf612e4c9fae1bd`.

## v0.9.28 companion patrol update

On December 13, 2026, the exact Bannerlord 1.5.7 / War Sails 1.3.7 build, static and fleet checks, and all 76 compatibility assertions passed. The patrol probe reproduced the native exception before patching, verified delegation to the base radius, checked threat scaling for a patrol with a target, and confirmed that a settlement patrol keeps its town and port through the captured and resumed order. The in-game companion patrol retest is pending.

The verified ZIP hash is `DFE49FD4265BF08C66741E6E2B90EECA5B9072691A062A7E5669B1B192A081F4`. The module DLL hash is `A8BE8FAB4D427949FDD97338FB915DD4601DBD8CF11D3A9BA2B40D963B2A170F`.

Steam accepted v0.9.28 on Workshop item **3767263102** at 6:15 p.m. Eastern on December 13. The submitted update showed manifest **5166183523136047710** awaiting moderation. Steam's last approved revision was v0.9.26, and all five files delivered by Steam matched that revision. The title, tags, preview and required items were verified against the prior submission. Verified rollback copies of v0.9.26 and v0.9.27 were retained.

Nexus Mods listed v0.9.28 as the primary download for mod **14504**, file **76606**. The v0.9.27 file remains under Old files. Nexus began scanning the new archive after upload.

## v0.9.27 port arrival hotfix

On December 10, 2026, the exact Bannerlord 1.5.7 / War Sails 1.3.7 build, static and fleet checks, and all 68 compatibility probe assertions passed. The ZIP hash is `D9D01F0ACF3962545601CA9249ED8D3EFC2F1630CCC34AD8698CACD9504C944B`. Its DLL hash is `4B3AD4135967C711D72D6EF36E96D2F9986D6FBA2B231AA6DCDC021072AD97BB`. The port entry and Manage Garrison sequence still needs an in-game retest.

Steam accepted the v0.9.27 update to existing item **3767263102** at 8:24 p.m. Eastern on December 10. The owner page identifies manifest **4420934430626652183** as awaiting moderator approval. The last approved revision is v0.9.26 and the Steam client still downloaded its five verified files. The new description, title, tags, preview and required items were verified on the submitted update. The five previous payload files and their metadata were retained for rollback.

Nexus Mods added the verified v0.9.27 ZIP as primary file **76135** on the existing mod **14504**. The public Files page showed the new version and listed v0.9.26 under Old files. Nexus was still scanning the new archive when checked.

## v0.9.26 validation record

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

Main Workshop publication completed on **3 December 2026**, using the official uploader to update existing item **3767263102**. Fresh Steam SDK queries confirmed public visibility, the unchanged main title, the 1.5.7 tag, the v0.9.26 description and required items **Player Settlement 3720376888** and **Harmony 2859188632**.
Local engine_config.txt was backed up and only `cheat_mode = 0` was changed to `cheat_mode = 1`. The before/after comparison confirms every other setting is preserved. LauncherData.xml remains unchanged. Evidence and original files are under the local `isles157-release-20261111/rollback` artifact folder.

The November Steam sign-in blocker was resolved before publication. The old live payload and full listing metadata were downloaded and hash-verified for rollback. The live old DLL differed from the separately preserved local 1.5.2 build; both were retained rather than assuming the local build was identical to the previous upload.

The 3 December revalidation repeated both verifiers successfully, including all **68 assertions**. Installed dependencies remained PS 7.5.0 / Fixes 1.0.0.0, Harmony 2.4.2.0 and ButterLib 2.12.0 / UIExtenderEx 3.0.3; MCM had updated to **5.13.1**, and the probes passed with that version.

The public main item was subscribed/downloaded through Steam. All **five** downloaded payload files matched the staged release by relative path, byte count and SHA-256, including DLL `EF0D1F49BF55278B4C2E824903DC311A3EBE0C43A54AA2C1F57CF27B76545EA5`. An initial low-priority request returned cached old content; the final subscribed download and independent verifier confirmed the current artifact.

Only the main item is now subscribed for local Isles testing. Inactive legacy files were preserved outside the game's module search paths; exactly one discoverable `BLWarsailsInhabitableIslands` module remains, at Workshop item 3767263102, selected in the launcher. Cheats remain enabled. No game or campaign was launched as part of this publication.

The official uploader reads `XmlDocument.FirstChild` instead of `DocumentElement`, so task XML must omit the XML declaration. The first attempt executed no tasks and left the live item unchanged; the corrected task completed successfully. Its final `Console.ReadKey` wait was closed only after the upload-complete log and fresh public metadata were verified. Local task generation now omits the declaration.

## Hands-on campaign checks — pending

Startup and `blwii.compat`; ordinary sailing/landing, walk/re-embark/port return; town/castle/village construction; crafting orders in new and existing custom towns; first hourly/daily ticks; trade and fishing; visitor/ferry recovery; Have Fleet off/on; hideout lifecycle; raids, sieges, native ferries/blockades; save/reload and several campaign days; repeated critical checks using the downloaded main artifact.

See BETA_TEST_MATRIX.md for reproducible rows. Teleportation prepares a test location but cannot establish that real shoreline transitions work.
