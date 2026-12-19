# Inhabitable Isles — Bannerlord 1.5.7

Release **v0.9.29** targets exactly **Bannerlord 1.5.7 / War Sails 1.3.7**, with the tested Player Settlement 7.5.0 Steam fork. Download from the [main Steam Workshop item](https://steamcommunity.com/sharedfiles/filedetails/?id=3767263102) or [Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/14504?tab=files). The separate [1.5.6 beta](https://steamcommunity.com/sharedfiles/filedetails/?id=3833378968) and [deprecated 1.4.8 release](https://steamcommunity.com/sharedfiles/filedetails/?id=3799429144) retain their own game targets.

See [RELEASE_VALIDATION.md](RELEASE_VALIDATION.md) for build, publication and campaign test results.

## Requirements

- Bannerlord 1.5.7 and War Sails 1.3.7.
- One compatible Harmony installation, loaded first. Tested baseline: distribution 2.4.2.248 / core 2.4.2.0. The manifest requires identity and load order without a distribution-suffix pin.
- [Player Settlement 7.5.0, GodlyAnnihilator's Steam fork](https://steamcommunity.com/sharedfiles/filedetails/?id=3720376888), with its required ButterLib, UIExtenderEx and MCM libraries installed separately.

The original Nexus Player Settlement distribution is not established as interchangeable with the tested fork. Homesteads support remains a separate development branch and is **not included** in this main update. Install and enable only one Isles variant; every variant shares module ID `BLWarsailsInhabitableIslands`.

## Changes in v0.9.29

Sea-only trade convoys use native naval orders at player-built island towns. Isles preserves a selected port with a valid sea face. If the normal distance lookup fails, Isles requires a real sailing path before offering a fallback route. A convoy stalled on an island trade route can retry its port approach or return to normal trade destination selection. The reported offshore pileup still needs a campaign retest.

## Changes carried forward from v0.9.28

Companion parties keep their settlement and port target when Isles resumes a patrol after a crossing. If a lord party at sea is patrolling a point without a settlement target, the War Sails radius calculation uses the base model. The reported exception and the patrol order were tested against the installed game assemblies. The in-game retest is pending.

## Changes carried forward from v0.9.27

Isles now pauses background route recovery while the player party is inside a settlement. This prevents it from replaying an old port arrival order and pulling the party out while the town menu is open. The change addresses a likely cause of the reported Manage Garrison crash after entering a player-built island town through its port. The reported case still needs an in-game retest.

## Changes carried forward from v0.9.26

The update carries forward the 1.5.6 beta's native settlement-visibility API, imported-land click handling, native click-time controls, Ctrl+Click parley preservation, and confirmed-construction repair before Player Settlement's automatic save/reload.

Bannerlord 1.5.7 removes the old crafting-order population helper used by Player Settlement. Isles redirects its two verified load/construction callers to a targeted town-registration bridge using the current native per-town order API. It preserves the target town, available slot indices and random-hero selection without replacing unrelated crafting behavior. Game, dependency fingerprint and caller IL must be recognized.

The Player Settlement Fixes siege-scoring workaround is retargeted to the exact 1.5.7/1.3.7 pair with its existing binary/signature/IL checks and remaining eligibility filters. Dependency binaries are never edited or bundled. `blwii.compat` reports whether both crafting callers and the AI caller redirect are verified active. An unknown dependency or missing required redirect blocks release readiness.

Island navigation, ports, village logistics, emergency NPC ferries, hideouts, sieges and generated tree clearing retain existing behavior. Hero-led clan parties' **Have Fleet** toggle remains authoritative. Ordinary native ferry and port features remain native.

## Installation and testing

Back up saves and test copies. Disable duplicate Workshop/manual/Vortex Isles installations. Load Harmony and the provider's frameworks before the official campaign modules, Player Settlement and Isles, respecting framework requirements.

The launcher shows **v0.9.15** for save compatibility. The assembly version is **0.9.21.0** and the release file version is **0.9.29.0**.

Maintainer cheat setup changes only `cheat_mode = 1` in the existing `engine_config.txt`, after a backup and while the game is closed. Ctrl+Click on empty campaign-map land can position a test party quickly; entity clicks are also used by native parley. Teleportation does not validate sailing or landing: cross the shoreline normally from a ship, disembark, walk, re-embark and return to port.

Run `blwii.compat`, `blwii.hideouts audit` and `blwii.ferries`. Follow [BETA_TEST_MATRIX.md](BETA_TEST_MATRIX.md), whose filename is retained for continuity. Include diagnostics, game/dependency versions, affected island and reproduction steps with a bug report.

## Build and verification

```powershell
.\BuildLocal.ps1
.\VerifyBeta.ps1
.\Verify157Compatibility.ps1
.\PackageRelease.ps1 -OutputRoot 'C:\path\to\release-output'
```

The legacy verifier filename is retained. Scripts require Visual Studio 2022 Community Roslyn and .NET Framework 4.7.1 reference assemblies. Exact game/DLC/dependency validation must pass; do not use a mismatch override for release builds. Deployment requires an explicit destination.

The 1.5.7 verifier tests production crafting-registration logic and real dependency caller patches in isolated .NET Framework processes. It checks gating, duplicate installation, ownership, teardown, missing-patch readiness and rollback without starting a campaign. Passing those checks is not a gameplay result.

Package only the five Isles module payload files plus the installation README. Do not bundle dependency binaries/assets, saves, config files or local uploader tasks.

[Public source](https://github.com/corbett3289/Inhabitable-Isles) · [Issues](https://github.com/corbett3289/Inhabitable-Isles/issues) · [Official release announcement](https://www.taleworlds.com/en/News/611)
