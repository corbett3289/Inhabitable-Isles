# Inhabitable Isles v0.9.29 — release and campaign checks

Target: Bannerlord 1.5.7 / War Sails 1.3.7, Player Settlement 7.5.0 Steam fork. The maintainer requested main Workshop publication before hands-on testing. Record actual results in RELEASE_VALIDATION.md; publication does not turn remaining rows into passes.

## Before uploading

1. Verify complete game/DLC downloads and exact installed module versions. Record Steam build ID and dependency hashes.
2. Run BuildLocal.ps1 without mismatch overrides, VerifyBeta.ps1, and Verify157Compatibility.ps1. Require API/signature/identity checks, fleet fixtures, both crafting caller patches and the AI caller patch, negative gates, teardown and missing-patch readiness to pass.
3. Preserve module ID, launcher v0.9.15 and assembly 0.9.21.0. Release and file versions are 0.9.29 and 0.9.29.0.
4. Build the allowlisted package, reopen it and verify every entry hash. Preserve rollback copies of old main files; the 1.5.6 beta and deprecated 1.4.8 content stay unchanged.
5. Update Workshop item 3767263102, retaining Harmony and Player Settlement required-item links. Describe exact targets and outstanding gameplay checks.
6. Download the updated main item and verify payload hashes, public visibility, title/version and requirements. Source hashes alone do not prove the distributed payload.

## Maintainer cheat setup

1. Close Bannerlord. Back up engine_config.txt, change only cheat_mode from 0 to 1, and re-read it. Do not alter other settings.
2. Use a copied/disposable Sandbox save. Ctrl+Click empty land to reach test areas; avoid entity clicks used by native parley.
3. Teleport only to prepare tests. Validate actual landing through normal sailing and embark/disembark state changes.

## Hands-on campaign acceptance — record individually

- Run blwii.compat: supported versions, native-first profile, both crafting redirects and AI redirect active, no failed required patches, creation listener attached, expected 22 imported surfaces. Investigate baseline changes.
- Test paused/unpaused single/double-click landing, red-marker terrain, walking, island crossings, embarkation, native-port return, remote settlement clicks, mainland travel, follow modifiers and Ctrl+Click parley.
- Confirm town/castle/village construction; verify pre-save repair, first hourly/daily ticks, crafting orders, production, gates/ports, trade and fisherman output.
- Sail into a player-built island town through its port. Wait at the menu, go to the town center and keep, and open Manage Garrison. Verify that the party stays in town and can transfer troops, close the screen and depart normally. Repeat from the same town's land gate and a mainland port.
- Load a copied existing Player Settlement save including custom towns. Check crafting slots and menus without duplicate orders or removed-method errors.
- Save/reload after construction, island idle time, an NPC crossing and hideout-state changes. Preserve the original save.
- Observe villagers, caravans, convoys, companions, nobles and armies arriving/departing; respect Have Fleet off/on and retire only managed temporary ferries.
- Observe a sea-only trade convoy entering a player-built island town and leaving for another port. Verify that a valid relocated port persists through the daily tick and save/reload. On a copy of an affected save, watch stalled convoys resume their port approach or sail to another trade destination. Check that a blockade still stops port entry.
- Have a companion party patrol around a newly built island settlement. Observe its sea and land legs across a crossing and confirm it resumes the patrol around the same town and port without throwing in GetPatrolRadius.
- Discover/clear/revisit hideouts, occupancy suppression and the 30-day grace period. Test raids, native ferries, blockades and player-built island sieges.
- Check tree visuals across zoom, rotation, weather and day/night, including trees off/on.
- Run several campaign days. Inspect logs for unhandled exceptions, MissingMethodException, stuck parties, transition loops and crafting errors.
- Repeat critical cases with the downloaded main Workshop artifact. Publication before testing is not a waiver of evidence.
