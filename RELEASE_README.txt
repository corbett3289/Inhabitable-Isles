INHABITABLE ISLES v0.9.29
Bannerlord 1.5.7 / War Sails 1.3.7

Requires one compatible Harmony installation and Player Settlement 7.5.0,
GodlyAnnihilator's Steam fork 3720376888, with its required libraries.
Install dependencies separately; none of their files are bundled.

This release updates main Workshop item 3767263102. Separate 1.5.6 beta and
deprecated 1.4.8 downloads target their own game versions. Enable only ONE Isles
variant: all share module ID BLWarsailsInhabitableIslands.

v0.9.29 keeps sea-only trade convoys on native naval routes at island ports.
Isles preserves valid port coordinates and requires a real sailing path before
offering a fallback route. Stalled convoys can retry their orders or resume
normal trade destination selection. The offshore pileup needs a campaign retest.

v0.9.28 keeps the settlement and port target when a patrol resumes after an
island crossing. War Sails uses the base patrol radius when a sea point patrol
has no settlement target. The in-game retest is pending.

v0.9.27 prevents background route recovery from replaying an old port arrival
order while the player party is inside a settlement. This addresses a likely
cause of the reported port entry crash when opening Manage Garrison in a
player-built island town. The in-game retest is pending.

v0.9.26 retained the 1.5.6 island compatibility fixes and added
Player Settlement crafting caller redirects for the removed 1.5.7 order helper.
The siege-AI caller workaround is retained for the exact recognized dependency
binary. Run blwii.compat to inspect required patch status. Unknown dependency
binaries need review rather than bypassing validation.

Homesteads support is NOT included; it remains a separate development branch.
No new save schema or provider migration is added.

Extract Modules into the Bannerlord game directory, or use your mod manager.
Expected path: Modules/BLWarsailsInhabitableIslands/SubModule.xml
Disable duplicate Workshop/manual/Vortex Isles copies before enabling it.
Respect Harmony/framework, official campaign/War Sails and Player Settlement
dependency ordering, with Isles after its dependencies.

Back up saves and test copies rather than the only original or an ironman save.
The maintainer requested publication before hands-on campaign tests. Build and
headless compatibility checks do not establish gameplay stability; full campaign
validation remains pending unless separately recorded.

Diagnostics: blwii.compat, blwii.hideouts audit, blwii.ferries, blwii.trees status

For maintainer testing, cheat_mode = 1 is a LOCAL engine_config.txt setting,
not a mod feature or bundled config. Ctrl+Click empty land can position a party.
Native parley also uses Ctrl+Click on entities. Test actual sailing/landing
separately because teleportation skips those transitions.

Release 0.9.29, file 0.9.29.0. Launcher compatibility version v0.9.15 and
assembly identity 0.9.21.0 are intentionally preserved.

Main Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3767263102
Source: https://github.com/corbett3289/Inhabitable-Isles
Issues: https://github.com/corbett3289/Inhabitable-Isles/issues
