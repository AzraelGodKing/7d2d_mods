# Drone Loot Filter

Companion for **Drone Automation** by tehAon (it must be installed). Lets every player choose which items their Auto-Loot drone leaves alone. Applies to loot bags, containers and loose ground items. Server-side: players install nothing, unless they want the optional storage light and Drone window (see below).

Commands (chat, private to you, saved with the world):

- `/dai` - help
- `/dai last` - the last things your drone took, numbered; `/dai skip <n>` ignores that kind from now on
- `/dai add <name>` - ignore an item by internal or in-game name; `*` is a wildcard (`/dai add ammo*`); `/dai add held` ignores what you are holding
- `/dai remove <n|name>` - stop ignoring
- `/dai list` - your ignore list
- `/dai find <text>` - look up item names
- `/dai clear` - empty your list
- `/dai storage` - how full your drone is
- `/dai alerts on|off` - storage alerts for you (saved with the world)
- `/dai ui` - open the Drone window; `/dai ui light on|off`, `/dai ui label on|off` (client part only, see below)

A container or bag holding only ignored items is left alone completely (the drone doesn't keep re-opening it). Anything that isn't on your list is looted as before. Optional `DroneLootFilter.cfg` in the mod folder: `Prefix=/dai`, `DefaultIgnore=a,b*` (applied to everyone).

Build: `.\build.ps1 -Only DroneLootFilter -Install`

**Guards (1.1.0):** checked against Drone Automation 0.11.0. At startup every hook is verified; if tehAon's update renames or changes something, the server log gets a `[DroneLootFilter] BROKEN: ...` error naming what failed, a version mismatch with all hooks intact logs a warning, and players who use `/dai` see a red warning in chat. Hooks that throw at runtime are logged as errors too (throttled) instead of failing silently.

**Locked containers (1.2.0):** the drone leaves locked containers alone, even ones its owner has access to. Set `SkipLocked=false` in `DroneLootFilter.cfg` to go back to the old behaviour. This adds one more hook (`TEFeatureLockable.IsUserAllowed`), verified at startup like the others.

**Storage alerts (1.3.0):** the server checks every drone's storage every 2 seconds and tells its owner when it crosses an alert level: a toast at 75% and 90%, and at full a toast with a sound plus a chat line. Each level alerts once and is armed again when the storage drops back below it. A drone that is already full when the server starts (or when it loads) doesn't alert until it has been emptied below a level. Full means every slot is used (the game's own count). Players turn their alerts off with `/dai alerts off`. In `DroneLootFilter.cfg`: `StorageAlerts=75,90,100` (empty turns alerts off for everyone), `StorageAlertSound=ui_denied` (played at full; empty for none), `StorageCheckSeconds=2`.

**Quieter alerts (1.3.1):** storage alerts only go to owners whose drone has Drone Automation's Auto-Loot module fitted. A plain drone, or one with only other modules, stays quiet; `/dai storage` still lists it and says it gets no alerts. The module is recognised by its item name: `AutoLootModule=*loot*` (comma separated, `*` wildcard; empty = every drone, as in 1.3.0). Alerts also stop repeating: a level is armed again only once the storage drops 15 points below it (`StorageRearmBelow`), and the same level of one drone alerts at most once every 5 minutes (`StorageAlertCooldown=300`). A higher level still alerts, so 75% and then full shortly after both show.

**Optional client UI (1.3.0), same mod:** a player who also copies the mod into their own `Mods` folder (EasyAntiCheat off, like Bait UI) gets:

- a **storage light** just right of the toolbelt: one dot per drone with its percentage, green, yellow from 75%, red from 90%, blinking red when full
- a **label over the drone**: `32/48` and a bar in the same colours, while the drone is on screen and within 30 m (off by default)
- the **Drone window** (End key, or `/dai ui`): Storage, Ignore list (add by name or held item, remove, clear), Recently taken (one click to ignore) and Settings (alerts, light, label, label distance, light position, window key)

The player's game asks the server for the numbers, because the game itself only refreshes a drone's storage on a player's machine when the storage window closes. The server answers with hidden whispers that the client part keeps out of chat, and only to players who have it, so vanilla players never see them. The window's XUi lives in `UI/XUi_InGame`, not `Config`, so the server never loads or sends it. The server sends one hidden, never-used buff (`azraelDroneLootFilterMarker`, `Config/buffs.xml`) so the client part knows the server runs the mod before it asks. UI settings are saved in `AzraelDroneLootFilterUI.txt` in the player's 7 Days to Die folder.

**Locked containers:** 1.3.0 adds the `TEFeatureLockable.IsUserAllowed` hook that the 1.2.0 notes describe; the source in this repo did not have it.
