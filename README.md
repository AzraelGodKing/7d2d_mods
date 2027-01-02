# 7 Days to Die mods

Small mods for 7 Days to Die. Every mod builds against **V3.5** (b16), and each one's Harmony patches and XML were checked against it (Bait needs 1.17.2 or newer on V3.5; 1.17.2 also runs on V3.4).

| Mod | Type | Install on | Version |
|---|---|---|---|
| [Azrael Server Fixes](#azrael-server-fixes) | Code (Harmony) | Server only | 1.0.0 |
| [Azrael Spawn Control](#azrael-spawn-control) | Code (Harmony) | Server only | 1.0.0 |
| [Azrael Block Guard](#azrael-block-guard) | Code (Harmony) | Server; players who fly too (for the gyro part) | 1.0.0 |
| [Azrael Honk Sounds](#azrael-honk-sounds) | XML + Code (Harmony) | Server (sounds for everyone); players optional (own K9 clip) | 1.0.0 |
| [Azrael Client Tweaks](#azrael-client-tweaks) | Code (Harmony) + UI | Players only | 1.0.0 |
| [Azrael Smart Boxes](#azrael-smart-boxes) | Code (Harmony) + XML | Server only | 1.0.1 |
| [Azrael Project Z Fixes](#azrael-project-z-fixes) | XML only, for PROJECT Z 3.4 / 3.5 | Server only | 1.0.0 |
| [Azrael Craftables](#azrael-craftables) | XML only | Server only | 1.0.0 |
| [Craft From Chests](#craft-from-chests) | Code (Harmony) | Players only | 1.2.0 |
| [Upgrade Bench](#upgrade-bench) | Code + XML | Server **and** every player | 1.0.2 |
| [Azrael Paints](#azrael-paints) | XML only | Server only | 1.0.0 |
| [Tame Rabbits](#tame-rabbits) | Code (Harmony) + XML, with or without PROJECT Z | Server only | 1.1.0 |
| [Backpack Plus](#backpack-plus) | XML only, with or without PROJECT Z | Server only | 1.0.0 |
| [Butcher Knuckles and Mining Driver](#butcher-knuckles-and-mining-driver) | XML only, with or without PROJECT Z | Server only | 1.0.0 |
| [Keep Backpacks](#keep-backpacks) | Code (Harmony) | Server only | 1.3.0 |
| [Blood Moon Sound](#blood-moon-sound) | Code (Harmony) | Players (own sound, on-screen countdown); server optional (sounds for everyone, Discord and game chat posts, records, `/bm`) | 1.5.0 |
| [Zombie and Animal Bait](#zombie-and-animal-bait) | Code (Harmony) + XML | Server only | 1.19.1 |
| [Drone Loot Filter](#drone-loot-filter) | Code (Harmony), needs Drone Automation | Server (optional client UI) | 1.3.1 |
| [Bait UI](#bait-ui) | Code + UI | Players only (optional, needs Bait on the server) | 1.11.1 |
| [Storage Backpack](#storage-backpack) | Code (Harmony) + XML | Server only | 1.1.0 |
| [Repair Pad](#repair-pad) | Code (Harmony) + XML | Server only | 1.1.1 |

Ideas not built yet are kept in [docs/ideas.md](docs/ideas.md).

**Mod manager:** the Windows mod manager is now [Survivor's Toolkit](https://github.com/AzraelGodKing/Survivor-s-Toolkit), in its own repository.

Download the zips from the Releases page, unzip, and put the folder inside the game's `Mods` folder
(or the server's `Mods` folder). Code that a player installs needs EasyAntiCheat turned off.
Server-only mods do not.

---

## Azrael Spawn Control

Everything about what spawns and how much, in one mod. `entities.txt` is now `RemoveAnyEntity/entities.txt`, and `spawns.txt` and `presets/` are in `SpawnTuner/`. The `rae` and `spawns` console commands are unchanged.

Download `AzraelSpawnControl`, unzip it into `Mods`, and **remove the old Remove Any Entity and Spawn Tuner folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Open `Mods/AzraelSpawnControl/features.txt` and set a part to `false`, then restart:

```
RemoveAnyEntity=true
SpawnTuner=true
```

A part that is off loads nothing (no patches, no chat commands); its console commands only say that it is off.

**Changelog**
- 1.0.0: first version. Merges Remove Any Entity 2.2.0 and Spawn Tuner 1.1.0 with no change to what they do. Each part can be turned off on its own.

### Remove Any Entity

Formerly **Remove Zombie Dogs** (later **Remove Entities**), and the same Nexus page. Pick which zombies and animals stop spawning. `entities.txt` in the
mod folder lists every vanilla entity that spawns naturally, all commented out; remove the `#` in front
of a name to take it out of the game, then type `rae reload` in the server console (or restart).

```
#animalZombieDog          zombie dog         <- still spawns
animalCoyote              coyote             <- removed
```

- A name also removes its tiered versions: `zombieScreamer` removes the Feral, Radiated, Charged and
  Infernal screamers too. List a full name (`zombieScreamerRadiated`) to remove just one version.
  Names from other mods work as well.
- Applies to every spawn group (biomes, POI sleepers, wandering and blood moon hordes, screamer/heat
  scouts) as the game loads `entitygroups.xml`, and to Twitch spawn actions. Entities already in the
  world stay, and admins can still `spawnentity` anything.
- Remaining chances are rescaled, so the rest of a group spawns in the removed entities' place.
  A group left with nothing real to spawn gets a random pick from `Replacement=` (10 basic zombies by
  default); its original "nothing spawns" chance is kept, so rare spawns stay rare.
- `none` entries are never left first in a group, which avoids the `EntityGroups.IsEnemyGroup` NRE
  from the old v1.1.0 snow-biome bug.

**Server only**: spawning is decided by the server, so players install nothing. In single player it
goes in your own Mods folder.

| Server console | What it does |
|---|---|
| `rae` | What's removed, how many groups changed, typos in `entities.txt` |
| `rae group <name>` | What a spawn group can spawn now, with chances (partial names are suggested) |
| `rae reload` | Re-read `entities.txt` and apply it now, without a restart |
| `rae remove <name>` | Stop `<name>` (and its tiers) spawning: saves it to `entities.txt` and applies it now |
| `rae remove <name> in <biomes>` | Stop `<name>` only in the open-world spawns of those biomes, e.g. `rae remove animalCoyote in desert, wasteland` |
| `rae replace <name> <other>` | Spawn `<other>` wherever `<name>` would have, at the same chance, e.g. `rae replace animalZombieDog animalWolf` |
| `rae keep <name>` | Let `<name>` spawn again (undoes remove, remove-in and replace): comments its line out and applies it now |
| `rae cull [<name>]` | Despawn creatures already out that the rules no longer allow, in loaded areas (or just `<name>` and its tiers) |
| `rae cull count [<name>]` | Only count what `rae cull` would despawn |

The same rules can be written in `entities.txt`:

```
animalCoyote in desert, wasteland     removed from those biomes only
animalZombieDog -> animalWolf         every zombie dog spawn becomes a wolf
```

- **Per biome** only changes open-world (biome) spawns. Sleepers in buildings, wandering and blood moon
  hordes aren't tied to a biome, so they keep it. Biomes: `pine_forest` (or `forest`), `burnt_forest`
  (or `burnt`), `desert`, `snow`, `wasteland`. When a biome spawn rolls a creature removed there, it
  rolls again; if nothing else comes up, that spot stays empty.
- **Replace** keeps a group zombies-first or animals-first as it was, so swapping a zombie for an animal
  doesn't change which spawner uses the group. The target must exist and not be removed itself.
- **Cull** never touches players, vehicles or Bait thralls.

Live changes affect new spawns only: creatures already in the world stay, and a horde that has already
picked its zombies keeps them. `rae reload` rebuilds the groups from what `entitygroups.xml` defined, so
another mod that changes spawn groups after they load (rather than through XML) has those changes undone
until the next restart.

Upgrading from Remove Zombie Dogs / Remove Entities: this version has its own mod id, so delete the
old `RemoveZombieDogs` folder from `Mods` first (running both would remove creatures twice). The old
`removed.txt` / `rement` list doesn't carry over: uncomment the same names in `entities.txt`
(`animalZombieDog`, `animalCoyote`, `animalDireWolf` and `zombieScreamer` match the old defaults).

Known side effect: challenges that need a removed creature (e.g. "Kill 50 coyotes") can't be completed.

**Changelog**
- 2.2.0: `name -> other` lines and `rae replace` swap one creature for another at the same chance. `name in <biomes>` lines and `rae remove <name> in <biomes>` stop a creature in some biomes only. `rae cull` despawns creatures already out that the rules no longer allow (`rae cull count` just counts); players, vehicles and Bait thralls are skipped.
- 2.1.0: change spawns without a restart. `rae reload` applies an edited `entities.txt` straight away, and `rae remove <name>` / `rae keep <name>` edit the file from the console and apply it.
- 2.0.1: replaces Remove Zombie Dogs / Remove Entities on its Nexus page (the `rement` version is retired). A Twitch spawn whose creatures are all removed, with no usable `Replacement=`, is left unchanged (with one warning), the same as an emptied spawn group. It used to end up empty, which made the action rebuild its list every tick and never finish.
- 2.0.0: renamed to Remove Any Entity. Now a code mod driven by `entities.txt` (any entity, all tiers,
  other mods' entities), with `rae` / `rae group` console commands and typo warnings.
- 1.1.1: fix `IsEnemyGroup` NRE spam from `EnemyAnimalsSnowNight` (only `none` left after removal).
- 1.1.0: also remove coyotes, dire wolves, screamers; random zombie replacements.
- 1.0.0: remove zombie dogs (rewrite of CraftManiac's old CSV-based mod for the new `<e n=... p=...>` format).

### Spawn Tuner

Change spawn rates while the game runs, with no restart. Type the commands in the server console
(F1 in single player). Each change is saved to `spawns.txt` in the mod folder, so it's still there
after a restart.

```
spawns                      list every setting: the value now, and the world's own value
spawns NightDensity 4       up to 4 zombies per spawn spot at night
spawns NightRespawn fast    cleared areas refill faster at night
spawns BloodMoonCount 16    16 zombies per player at the next blood moon
spawns MaxZombies 100       allow 100 zombies alive at once
spawns NightDensity world   back to the world's own setting
spawns refresh              apply density and respawn changes to the areas already loaded
spawns HordeFrequency 200   wandering hordes twice as often
spawns ramp NightDensity +1 every 7 max 8   one more per spot each week, up to 8
spawns save hard            save every change as a preset
spawns load chill           switch to a preset
```

| Setting | Values | What it is |
|---|---|---|
| `DayDensity`, `NightDensity` | `none`, `default`, 1-100 | Zombies each spawn spot in an area can hold. The game's own sandbox range is 1-5. |
| `DayRespawn`, `NightRespawn` | `default`, `veryslow`, `slow`, `normal`, `fast`, `veryfast` | How fast a cleared area fills up again. |
| `AnimalDayDensity`, `AnimalNightDensity`, `AnimalDayRespawn`, `AnimalNightRespawn` | as above | The same for animals. |
| `BloodMoonCount` | 0-1000 | Zombies per player at a blood moon (the game offers 4-64). |
| `MaxZombies`, `MaxAnimals` | 0-1000 | Most zombies / animals alive in the whole world at once. |
| `HordeFrequency` | 0-1000% | How often wandering hordes come. 100% is vanilla (one every 12-24 game hours), 200% twice as often, 0% none. |
| `HordeSize` | 0-1000% | How many zombies each wandering horde has, as a percentage of vanilla. |

These are the same values as the Sandbox Options you pick when making a world (`MaxZombies` and
`MaxAnimals` are the server's `MaxSpawnedZombies` / `MaxSpawnedAnimals`). Spawn Tuner sets them on
top of the world's options, and a setting you never change keeps the world's value.

- Each 80x80 area keeps its own spawn timer, which can run for a few game days. A new density or
  respawn speed is used as each timer runs out. `spawns refresh` restarts the timers in the areas
  around players now, so they fill up with the new settings within seconds. Cleared areas fill up again too.
- `MaxZombies` and `MaxAnimals` apply straight away. `BloodMoonCount` applies from the next blood
  moon: one that has already started keeps its count.
- High numbers cost server performance. `MaxZombies` is the cap that protects the server: density
  can't push past it.
- Edited `spawns.txt` by hand? Type `spawns reload`.
- `spawns` also shows how many zombies and animals are alive against the caps, and when the next
  wandering horde is due. `HordeFrequency` and `HordeSize` apply from the next wandering horde.
- **Ramps** move a setting as game days pass: `spawns ramp NightDensity +1 every 7 max 8` adds 1 on
  day 8, 2 on day 15 and so on, never past 8, starting from the setting's value (or the world's). Use a
  minus to go down. Saved as `Ramp.NightDensity = ...` in `spawns.txt`; `spawns ramp <setting> off` stops it.
  Density and respawn need a number to start from (not `none`/`default`).
- **Presets** are whole sets of settings in the `presets` folder. `spawns save <name>` saves the current
  changes, `spawns load <name>` switches to one (everything not in it goes back to the world's value),
  `spawns presets` lists them. `chill` and `hard` come with the mod.

**Server only**: spawning is decided by the server, so players install nothing.

**Changelog**
- 1.1.0: wandering hordes (`HordeFrequency`, `HordeSize`), presets (`spawns save/load/presets`, ships `chill` and `hard`), ramps by game day (`spawns ramp`), and `spawns` shows zombies/animals alive and the next wandering horde.
- 1.0.0: first version.

### Deprecated: Remove Any Entity and Spawn Tuner

These were merged into Azrael Spawn Control 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Azrael Craftables

**Server only (XML); players install nothing.** Makes blocks the game never lets players craft
craftable. It only adds recipes for things that have none (plus the small fixes those blocks need),
it does not change recipes the game already has. It replaces the old **Craftable Canvas Signs** and
**Craftable Stained Glass** mods, with the same recipes and blocks.

> **Upgrading from the old mods:** delete the `AzraelCraftableSigns` and `AzraelStainedGlass`
> folders from the server's `Mods` folder before installing this. Running them next to
> `AzraelCraftables` defines the same blocks and recipes twice. Signs and stained glass already
> placed in a world stay as they are: the block names did not change.

### Turning a craftable off

Each craftable has its own folder in `Config/Craftables/` and one switch line in
`Config/blocks.xml` and one in `Config/recipes.xml`:

```xml
<include filename="Craftables/Signs/blocks.xml" />
```

To turn a craftable off, delete its line (or put it in a `<!-- -->` comment) in **both** files and
restart the server. The others keep working. Turning one off later does not remove blocks already
placed in a world, it only stops new ones from being crafted.

### Picture signs

The game has picture signs you can draw on with the in-game sign editor, but only places them in
POIs: they are flagged developer-only and have no recipe. There are two families: **canvas** signs
(framed) and **decal** signs (just the picture, no frame; the Doggo's billboard is made of these).

| Sign | Recipe (one craft, any size) |
|---|---|
| Canvas / decal sign, wood | 10 wood, 10 cloth, 5 paint |
| Canvas / decal sign, corrugated iron | 10 forged iron, 10 cloth, 5 paint |

- You pick the size when you place it (up to 13 blocks wide), so a big billboard costs the same as a small sign.
- Tougher than vanilla: 10x the HP (wood 225 -> 2250, iron 300 -> 3000). Only the picture signs change, not other wood or metal blocks. Adjust `MaxDamage` in `Config/Craftables/Signs/blocks.xml`.

### Stained glass

The stained glass panels you find in churches and other POIs. In vanilla they are hidden as two of
the eleven shapes inside the forge's Glass Block, and they share the business glass upgrade, so
hitting one with a hammer turns it into a wood plug.

- **Craftable on its own:** a new **Stained Glass** entry at the forge. Pick the plate or the centered plate from the shape menu (hold Reload), like other variant blocks. Same cost as the vanilla Glass Block (12 glass, 5 lead, 5 clay; 3 crushed sand, 5 scrap lead, 1 clay with the forge-without-smelting sandbox option).
- **No more wood:** the hammer now upgrades stained glass to **Bulletproof Stained Glass**, which keeps the stained look, for one Bulletproof Glass Block (the item vanilla uses to repair bulletproof glass). It has the vanilla bulletproof glass HP and material and is repaired the same way.
- The bulletproof stained plates are also in the forge's Bulletproof Glass Block shape menu, so you can craft them directly.
- Only the stained panels change. Plain business and industrial glass still upgrade to wood as in vanilla.

Change the costs and blocks in each craftable's own folder, `Config/Craftables/<Name>/`.

**Changelog**
- 1.0.0: first version. Merges Craftable Canvas Signs 1.0.0 and Craftable Stained Glass 1.0.0 into one mod, with no changes to recipes, blocks or HP. Each craftable can be turned off on its own.

### Deprecated: Craftable Canvas Signs, Craftable Stained Glass

Both were merged into Azrael Craftables 1.0.0. They are no longer built, released or offered as
downloads. Stub `mod.json` and `ModInfo.xml` files stay in `CraftableSigns/` and `StainedGlass/`
so the website can redirect the old pages here.

---
## Azrael Paints

Adds paints to the paint brush.

- **Stained Glass** (Decorations tab): paints a block with the same stained glass picture the game's stained glass panels use. The block stays an ordinary solid block, so it blocks light and keeps its strength. Use it when you want the look without a window.

The paint points at texture 596. The game keeps that picture in its solid block textures as well as its see-through ones, so no new texture is needed and the server sends the paint list to players: **server only**, nobody installs anything.

Paint ids run from 1 to 255 and vanilla uses up to 183. Stained Glass is id 230; if another paint mod already uses 230, change the id in `Config/painting.xml`.

**Changelog**
- 1.0.0: first version, Stained Glass paint.


## Backpack Plus

**Server only (XML); players install nothing.** Works with or without PROJECT Z 3.4.2.

A bigger backpack that you can see all at once. Inspired by AuroraGiggleFairy's BackpackPlus 119 Slots, but every patch here is our own.

- **119 slots**, shown as one 17 x 7 grid with **no scrolling**. The cells are 48 px, so the window (822 px) still fits next to the loot window.
- The window keeps the 3.4 header buttons: category and text filters, lock mode, sort, and the two move buttons. It works with [Slot Lock Fix](#slot-lock-fix).
- **Carry capacity:** 42 slots before you slow down. **Pack Mule** adds 15 / 30 / 45 / 61 / 77, so rank 5 covers the whole bag, and the perk text shows the new numbers. The slowdown per extra slot is scaled down so a full bag feels like vanilla.
- God mode, Steroids, the Twitch Pack Mule buff, Fireman's Almanac (complete) and Night Stalker Thief Adrenaline still remove encumbrance completely. Twitch Encumbered leaves 37 slots free.
- **Death backpack:** 8 x 18 (144 slots), so the full bag plus the toolbelt fits. The loot window gets enough cells to show all of it.
- **PROJECT Z:** it replaces PROJECT Z's backpack window and sets the bag back from 60 to 119. PROJECT Z's backpack items still add slots, but the bag is capped at 119.
- **Keep the folder name `ZZ_AzraelBackpackPlus`.** Mods load in folder-name order, and this one has to load after `Project Z 3.4.2`.
- Remove AGF BackpackPlus (and the AGF temp fixes) first. Don't run both.

**Changelog**
- 1.0.0: first version.

---

## Butcher Knuckles and Mining Driver

**Server only (XML); players install nothing.** Works with or without PROJECT Z 3.4.2. Checked against V3.5.

Requested by Kats. Two tools get a second job:

**Steel Knuckles: messy but fast butchering.** They already harvest carcasses; now they tear through them.
- Carcass damage multiplier 1.5 → 4 on both punches: about 160 carcass damage a second, against 120 for the hunting knife and 127 for the machete.
- Butchering yield 75% (all those blades make a mess). Vanilla is 100%; PROJECT Z already uses 75%.
- The Huntsman perk does **not** boost them. Leather and iron knuckles are unchanged.

**Impact Driver: a mining tool on top of salvaging.** Salvaging works exactly as before.
- Ore and stone yield 75% (vanilla 100%, PROJECT Z 50%). Mother Lode adds its usual +20% per rank on top.
- Stone damage -50% → +20%: 132 per hit against 153 for a steel pickaxe (about 86%), so it is a little weaker and a little slower than a pickaxe.
- Miner 69'er now boosts it against stone and ore only (+6% per rank). With Miner 69'er and Salvage Operations at the same rank it stays around 82-86% of a steel pickaxe. Salvage Operations still boosts everything, as before.
- Tagged as a mining tool, so the Art of Mining books, Strength Mastery and miner armor bonuses that need a mining tool work with it.
- Iron and lead ore count as metal, which the driver never had a penalty against, so it already hit them as hard as a pickaxe. That is unchanged (a metal penalty would also slow salvaging cars).
- The wrench and ratchet are unchanged.
- **Keep the folder name `ZZ_AzraelKnucklesDriverTweaks`** so it loads after `Project Z 3.4.2`. Without PROJECT Z the server log shows one harmless "no match" line for the PROJECT Z ore-yield entry it removes.

**Changelog**
- 1.0.0: first version.

---

## Azrael Project Z Fixes

Fixes for PROJECT Z, in one mod. The `ZZ_` prefix makes it load after PROJECT Z.

Download `ZZ_AzraelProjectZFixes`, unzip it into `Mods`, and **remove the old Stress Dysentery Fix and Boss Aura Calm folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Put the part's `include` line in `Config/buffs.xml` inside a comment, then restart.

**Changelog**
- 1.0.0: first version. Merges Stress Dysentery Fix 1.0.0 and Boss Aura Calm 1.0.0 with no change to what they do. Each part can be turned off on its own.

### Stress Dysentery Fix

**Server only (XML), for PROJECT Z 3.4.2; players install nothing.** Without PROJECT Z it does nothing.

PROJECT Z's Stress meter drops every time a zombie or animal hits you. At **Moderate Stress** the
buff rolls a 1% chance to give you dysentery every second, and at **Severe Stress** 2% every
second (about a 45% chance per minute at Moderate). In a fight you bleed and catch dysentery at
the same time, so it looks like bleeding gives dysentery.

- Removes only those two dysentery rolls (`buffStressModerate` / `buffStressSevere` in `Config/buffs.xml`).
- Every other stress effect stays (damage, loot stage, food and water use, weapon sway), and so does dysentery from food and water.
- **Keep the folder name `ZZ_AzraelStressDysenteryFix`.** Mods load in folder-name order, and this one has to load after `Project Z 3.4.2`.

**Changelog**
- 1.0.0: first version.

### Boss Aura Calm

**Server only (XML), for PROJECT Z 3.4.x and 3.5; players install nothing.** Without PROJECT Z it does nothing.

Every PROJECT Z boss and mini-boss puts an aura buff on each player within 50 m, once a second.
The aura warps, greys and darkens the screen and plays a loud warning sound, and in
multiplayer the aura can drop and come back while you stand near the boss, so the sound repeats.
The Shocker's phase attack also warps and blurs the screen hard for 16 seconds.

- Removes the Trippy (wavy), Blur, Greyscale and FadeToBlack screen effects from every boss aura, the Trippy and Blur from the Shocker's phase attack, and the darkening from Hot Harry's phase effect. The heat, cold and smoke overlays and the radiation overlay stay.
- The warning sound plays once when you first get within 50 m of a boss, then stays quiet until you have been out of range of every boss for 30 seconds (hidden buff `buffAzraelBossSoundQuiet`).
- Boss damage, fear, radiation and every other boss effect are unchanged.
- Finds the auras by their `name_key` (`BuffSmallBossAOEName`, `BuffMiniBossAOEName`, `BuffBossAOEName`), so new bosses such as 3.5's Broodmother and Warden are covered too.
- **Keep the folder name `ZZ_AzraelBossAuraCalm`.** It has to load after `Project Z 3.4.2` / `ProjectZ`.

**Changelog**
- 1.0.0: first version.

### Deprecated: Stress Dysentery Fix and Boss Aura Calm

These were merged into Azrael Project Z Fixes 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Azrael Server Fixes

Server-side fixes for vanilla bugs, in one mod.

Download `AzraelServerFixes`, unzip it into `Mods`, and **remove the old Honk Door Fix and Quest Disconnect Fix folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Open `Mods/AzraelServerFixes/features.txt` and set a part to `false`, then restart:

```
HonkDoorFix=true
QuestDisconnectFix=true
```

A part that is off loads nothing (no patches, no chat commands); its console commands only say that it is off.

**Changelog**
- 1.0.0: first version. Merges Honk Door Fix 1.0.0 and Quest Disconnect Fix 1.1.0 with no change to what they do. Each part can be turned off on its own.

### Honk Door Fix

Nexus: https://www.nexusmods.com/7daystodie/mods/12926

Fixes a vanilla bug that can put a dedicated server into an endless error loop.

Vanilla bug: honking a vehicle horn fires the `honk_trader_doors` game event, whose `BlockDoorState`
action scans blocks around the vehicle (`-5,0,-5` to `5,3,5`). `ActionBaseBlockAction.OnPerformAction`
skips positions below y 0 but never checks the top of the world (255), so a honk at Y 253+ reads past
the chunk and throws `IndexOutOfRangeException` in `Chunk.GetBlockNoDamage`. The event never finishes,
so it throws again every tick.

The mod (Harmony) trims the scan to the world height before it runs (nothing above 255 exists anyway),
and as a safety net ends any block-scan event that still reads out of range. Honking at traders works
exactly as in vanilla. It covers every block-scan game event, not just the honk.

Tested on V3.2 (local dedicated server): unpatched, honking in a gyrocopter at Y 267 produced 1,906
exceptions; patched, the same honks at Y 255-263 produced none, and honking at Trader Jen still
opened the gate. (An XML `InPOI tags="trader"` guard was considered and rejected: no vanilla trader
POI has a `trader` tag, so it would stop honking from opening any trader door.)

**Server only**; players install nothing.

**Changelog**
- 1.0.0: first version.

### Quest Disconnect Fix

Fixes **ghost players** on dedicated servers.

Vanilla bug: on logout, `QuestEventManager.HandlePlayerDisconnect` calls `QuestUnlockPOI` for each
in-progress quest. If a quest's saved POI position doesn't match any POI, it dereferences null and
throws, `ConnectionManager.DisconnectClient` aborts halfway, and the player is never removed. They stay
in the world, the server keeps pinging them (`Ping requested for unknown client`), rejoining fails with
`Duplicate player ID`, and new players can't get in until a restart.

The mod:
- skips the unlock when there's no POI at that position (logs a `[QuestDisconnectFix] Skipped POI unlock` warning), and
- as a safety net, catches any other exception in the quest cleanup so the logout always finishes.

It also fixes **parties that stop working** after a robotic drone unloads.

Vanilla 3.3 bug: a drone listens to its owner's party. When it unloads, it clears its member list but
only stops listening if it can still find its owner. When it can't, the next join or leave calls the
dead drone, which throws a `NullReferenceException` in `EntityDrone.onPartyMemberAdded` or
`onPartyMemberRemoved`. That stops `Party.AddPlayer` or `Party.RemovePlayer` halfway, before the party
is sent to the players, so nobody can join or leave that party until a restart.

The mod skips a drone whose list is gone, stops it listening to that party, and logs a
`[QuestDisconnectFix] Skipped an unloaded drone` warning. A live drone works as before.

Server-side only; players install nothing.

**Changelog**
- 1.1.0: fix parties breaking after a robotic drone unloads (3.3). Website is the GitHub repo, matching the other mods. DisplayName is `Quest Disconnect Fix (No Ghost Players and No Broken Parties)` so Nexus will accept the zip (it rejects a comma in the file name).
- 1.0.0: first version.

### Deprecated: Honk Door Fix and Quest Disconnect Fix

These were merged into Azrael Server Fixes 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Craft From Chests

While a crafting screen is open, the recipe list, "have" counts, and the craft button also count
items in player-placed chests inside the land claim you are standing in. Covered screens: backpack,
workbench, chemistry station, cement mixer, and campfire. The forge is unchanged (it has its own
material slots).

A recipe that also needs a quality item still takes the stackable parts from those chests. A gyro
needs a small engine (that stays in your backpack) and wheels (those come from the chests). Tools,
weapons, and armor are never taken.

When `UpgradeFromChests` is on, upgrading a block with a repair tool uses the same chests for its
material (wood, cobblestone, concrete, steel, and so on). With the Upgrade Bench mod installed, that
bench's material cost comes from the same chests too. The two mods you put in the bench still have
to be in the bench. That setting is **off by default**.

If your backpack is short, the missing materials move from those chests into your backpack first,
then the normal craft or upgrade runs. On a multiplayer server the mod waits for the server to
confirm each chest change. If someone else has that chest open, the server refuses the change, nothing
is crafted or upgraded, and anything already taken stays in your backpack. If the server is slow to
answer (more than 10 seconds), those materials aren't handed out yet; they arrive in your backpack
once the server confirms the take.

`settings.txt` (each player's own copy; restart after editing): `Enabled=on`, `AllowAllies=on`
(chests in an ally's claim count too), `BackpackCrafting=on`, `UpgradeFromChests=off` (turn on to let block upgrades and the Upgrade Bench material cost use chests too).

**Only players need it; the server doesn't.** Players launch without EAC.

**Changelog**
- 1.2.0: using chests for block upgrades and the Upgrade Bench is now a setting, `UpgradeFromChests`, and it is **off by default**. Set it to `on` in `settings.txt` to get the 1.1.x behavior back. ModInfo, site descriptions, and the README how-it-works paragraph match: crafting uses claim chests; upgrades only when that setting is on.
- 1.1.2: fixed items duplicating on a laggy server. The mod used to stop waiting for the server after 3 seconds and hand out the materials anyway; if the server then refused, the chest got them back too. It now waits up to 10 seconds, and materials from a chest the server still hasn't answered arrive only once the server accepts.
- 1.1.1: 7 Days 3.3. Chest contents are read from ItemGrid, and item type is a property, so opening a workstation no longer throws and chest materials count again.
- 1.1.0: gyro crafts take stackable parts such as wheels from chests even when the recipe also needs a quality item. Block upgrades, and the Upgrade Bench material cost, use those chests too.
- 1.0.0: first version.

---

## Upgrade Bench

Adds an Upgrade Bench, crafted at a workbench. Put two of the same weapon, armor, tool, or vehicle
mod in it, at the same quality, plus the materials listed in `upgrades.txt`. Both mods and the
materials are used, and one mod comes back one quality level higher, up to Q6.

The block and recipe have to be on the server (clients receive them automatically). The upgrade
itself runs on each player's PC, and `upgrades.txt` is read from that player's copy of the mod, so
every player installs it too. Restart after editing `upgrades.txt`. Typos in item names show up in
the game log.

**Changelog**
- 1.0.2: forged-iron mods (Rad Remover, Barbed Wire, Metal Chain, Grave Digger, Bunker Buster, Iron Breaker, Wood Splitter) cost 4 iron for Q1→Q2, not 10, matching the other steps (4, 6, 8, 10, 12).
- 1.0.1: 7 Days 3.3. The upgraded mod keeps its mod slots. ItemValue no longer has a public Modifications property.
- 1.0.0: first version.

---

## Blood Moon Sound

Plays a sound clip of your choice when the blood moon horde starts (or as a warning beforehand).
It can also play a clip when you enter the world, a morning bell at dawn, a night bell at dusk, and a
"survived" clip at the dawn after a blood moon (instead of the morning bell that day).
Dawn and dusk follow this world's day length, so a short day still rings at sunrise and sunset.
The mod ships **without** sounds: drop `bloodmoon.ogg`, `.wav` or `.mp3` into the mod folder, and the
same for `spawn`, `morning`, `night` and `survived`. A missing bell file means that bell stays quiet.

Several clips of one kind play at random, never the same one twice in a row: name them
`bloodmoon.ogg`, `bloodmoon2.ogg`, `bloodmoon-scary.wav` and so on (any name that starts with
`bloodmoon`, `spawn`, `morning`, `night` or `survived`). `BloodMoonVolume`, `SpawnVolume`, `MorningVolume`,
`NightVolume` and `SurvivedVolume` in `settings.txt` set each kind's volume on top of `Volume`.

| Command (F1 console) | What it does |
|---|---|
| `bmsound` | Show status (sound loaded, when it plays, next blood moon day and how long until the horde) |
| `bmsound test` | Play the blood moon clip now |
| `bmsound test spawn` | Play the clip that runs when you enter the world |
| `bmsound test morning` | Play the morning bell |
| `bmsound test night` | Play the night bell |
| `bmsound test survived` | Play the survived clip |
| `bmsound test banner` | Show the warning banner (and the red pulse, if it's on) |
| `bmsound ui` | Open the settings window (same as the `Insert` key) |
| `bmsound reload` | Re-read `settings.txt` and the sound files |

`settings.txt`: `PlayAt=horde|warning|both`, `WarningHour=21`, `Volume=1.0`,
`Spawn=on|off`, `Morning=on|off`, `Night=on|off`, `Survived=on|off`.
While a morning or night bell is on and loaded, the game's own dawn or dusk sound stays quiet so
only the bell plays. A `WarningHour` at or after dusk plays one hour before dusk.
The blood moon clip won't play if you join in the middle of a blood moon, only when one starts while
you're in game. The spawn clip plays once each time you enter a world. Dying and respawning in the
same session does not play it again.

### On screen (players)

- **Countdown** (`Hud=on`): a "Blood Moon in 1d 6h" line near the top of the screen, from `HudFromDays=7`
  days out (`0` = always). Orange on blood moon day, red in the last in-game hour, and "dawn in ..." while
  the horde is on. Hidden while a menu is open or the HUD is off. `HudX`, `HudY` (share of the screen) and
  `HudSize` move and size it.
- **Banner** (`Banner=on`): big red text across the screen at `WarningHour` on blood moon day
  ("BLOOD MOON IN 1 HOUR") and when the horde starts.
- **Red pulse** (`Pulse=off` by default, `PulseStrength=0.6`): a red glow around the screen edge that
  pulses once when the horde starts.
- **Settings window**: press `Insert` (`SettingsKey=` in `settings.txt`, `none` for no key) or type
  `bmsound ui`. Volumes, which clips are on, `PlayAt`, `WarningHour`, the on-screen options and a Test
  button for each clip. **Save** writes them to `settings.txt` and keeps its comments.

All of it is drawn with Unity's own immediate-mode GUI, so there are no XUi files to clash with UI mods.

**Only players need it for the sound; the server doesn't.** Players launch without EAC.

Any `bloodmoon*`, `spawn*`, `morning*`, `night*` or `survived*` .ogg/.wav/.mp3 in `BloodMoonSound/mod/` is gitignored.
`build.ps1` leaves them out of the public zip and makes a second `-with-sound` zip (private, for your
own group) which `-Install` uses.

### Horde sound for everyone (server only, on by default)

With the mod on a **dedicated server**, when the horde starts the server tells every player's game to
play one built-in sound (`alarm1_oneshot` by default), so **everyone hears something, even players
without the mod**.

- Players **with** the mod **and** their own `bloodmoon.*` clip hear only their own clip: around horde
  start (±15 game minutes) the mod skips the server's sound and plays their clip instead. Outside that
  window, or with no clip loaded, or with `PlayAt=warning`, the server's sound plays normally.
- How it tells them apart: the server sends the name as `AzraelBloodMoon/alarm1_oneshot`. The vanilla
  game drops the "folder" part of sound names, so players without the mod just hear `alarm1_oneshot`;
  the mod spots the `AzraelBloodMoon/` prefix. Uses the game's own `NetPackageAudioPlayInHead`.
- Server settings (in the server's `settings.txt`): `HordeSound=on|off`,
  `HordeSoundName=<any name from Data\Config\sounds.xml>`.
- `bmdiscord sound` plays it for everyone online right now (a test; it's outside the horde window,
  so modded players hear the game sound too).
- The same happens at `WarningHour` on blood moon day (`WarningSound=on`, `horde_spawn_warning`) and at
  dawn after a blood moon (`DawnSound=on`, `quest_master_complete`). Players with the mod and their own
  clip for that moment (`PlayAt=warning|both`, or a `survived` / `morning` clip) hear only theirs.
  `bmdiscord sound warning|dawn` tests them.

### Discord posts (server only, optional)

Put the same mod on a **dedicated server** and it posts blood moon updates to a Discord channel
through a webhook. Players don't need the mod for this, and the sound part does nothing on the server.

The whole schedule is set in `discord.txt`:

| Setting | Default | What it does |
|---|---|---|
| `Reminder = <days before> <hour> \| <message>` | 1 day before at 12:00, and 18:00 on the day | Any number of reminders before the blood moon, one per line (`Reminder=none` for none) |
| `Countdown` / `CountdownHour` / `CountdownFromDays` | off / 8 / 7 | A post every in-game day, "Blood Moon in 3 days 14 hours" |
| `Start` | on | When the horde starts |
| `UpdateEveryHours` | 0 (off) | Extra posts every N in-game hours while the horde is on |
| `End` | on | At dawn afterwards |
| `Recap` | on | Adds a horde recap to the dawn post: zombies killed, kills per player, who died (`{recap}` places it) |
| `ServerStart` / `ServerStop` | off / off | When the server is up, and as it shuts down |
| `PlayerJoin` / `PlayerLeave` | off / off | When a player joins or leaves (`{player}`) |
| `Embeds` | on | Coloured Discord embeds: orange reminders, red horde, gold dawn. `off` = plain text |
| `InGameChat` / `InGameChatFor` | on / reminder, countdown, start, end | Show those messages in game chat too (no emoji or bold there). Works without a webhook |
| `LiveCountdown` / `LiveEveryHours` | on / 1 | One Discord message per blood moon for the reminders and countdown, edited instead of re-posted; the time left refreshes every N in-game hours. At horde start it changes to `MsgLiveDone` |
| `DeathAlerts` | on | A post when a player dies during the horde (`{player}`, `{clock}`, `{kills}`, `{standing}`) |
| `LastStanding` | on | Once per horde, when everyone online but one has died (needs 2+ online) |
| `Awards` | on | MVP, First Blood, First to Fall, Untouchable and special zombies killed, in the recap |
| `History` | on | "New server record" in the recap when a horde beats the most kills ever on this world |
| `Streaks` | on | Blood moons in a row each player survived without dying, and streaks that ended |
| `Leaderboard` / `LeaderboardDay` / `LeaderboardHour` | on / sunday / 18 | A weekly leaderboard (server PC's clock): most horde kills, most survived, longest streak |
| `ScheduleAlerts` | on | When the blood moon day moves before it comes, or time is skipped past it (`MsgMoved`, `MsgSkipped`, `{oldday}`) |
| `ChatCommand` | on | Players type `/bm` in game chat: blood moon day and time left, privately. `/bm me` their record, `/bm top` the leaderboard |
| `MsgCountdown`, `MsgStart`, `MsgUpdate`, `MsgEnd` | see file | Message text |

Placeholders: `{day}` blood moon day, `{timeleft}` time left in game time ("1 day 6 hours", "45 minutes"),
`{realtime}` the same in real time ("1h 15m", from the server's day length), `{hours}` the same in whole in-game hours,
`{days}` calendar days left, `{starts}` / `{dawn}` the horde's start and end time ("22:00", "04:00"),
`{players}` who's online, `{count}` how many, `{player}` who joined or left, `{recap}` the horde recap, `\n` new line,
`{when}` a Discord timestamp ("in 1 hour", counting down by itself in each reader's Discord), `{whenat}` the real clock
time in each reader's own time zone, `{clock}` the in-game time now. `{when}`/`{whenat}` don't work in the headline line,
and game chat shows them as "in 1h 15m".
Before the horde, `{timeleft}` counts down to it; in the start and update messages it counts down to dawn.

Every default message is a short headline and a detail line, for example:

> **⚠️ Blood Moon tomorrow · Day 14**
> Horde in **1 day 10 hours** at 22:00 (about 1h 25m real time). Get your base ready!

The first line of a message is the embed title in Discord and the bright red line in game chat; the
rest shows underneath (softer colour in game chat). Embeds also carry a timestamp in each reader's own
time zone. A `discord.txt` that still has the 1.3.0 default messages word for word gets the new wording
on load, so you don't have to edit it; messages you changed yourself are left alone.

Reminders and the countdown follow the game's own "next blood moon day", so they work with any
blood moon frequency (a 30-day server gets its reminders before day 30, 60, ...) and with a random range.

Setup: copy `discord.example.txt` to `discord.txt` **on the server**, paste the webhook URL
(Discord: channel settings > Integrations > Webhooks), then `bmdiscord reload` and `bmdiscord test`.
`bmdiscord` lists the schedule and any mistakes in the file (bad lines are listed as PROBLEM).

| Server console | What it does |
|---|---|
| `bmdiscord` | Status: on/off, full schedule, next blood moon day and time left, result of the last post |
| `bmdiscord test` | Post a test message |
| `bmdiscord test reminder <n>` | Post reminder number n now, with the time left as it will be when it really goes out |
| `bmdiscord test countdown\|start\|update\|end` | Post that message now, timed the same way (`end` includes the recap so far) |
| `bmdiscord test serverstart\|serverstop\|join\|leave` | Post that message now |
| `bmdiscord test death\|laststanding\|leaderboard\|moved\|skipped` | Post that message now |
| `bmdiscord recap` | The horde recap so far, or from the last horde |
| `bmdiscord history` | The last 10 blood moons on this world (kills, deaths) and the all-time best |
| `bmdiscord leaderboard` | Show the leaderboard in the console |
| `bmdiscord sound [warning\|dawn]` | Play the horde (or warning / dawn) sound for everyone online now |
| `bmdiscord reload` | Re-read `discord.txt` and `settings.txt` |

- Nothing is posted when the server starts in the middle of a blood moon.
- Start/update/dawn are skipped when nobody is online (`SkipEmptyServer=off` to always post).
- Every successful post is logged as `[BloodMoonDiscord] Posted: ...`.
- Nobody gets pinged unless `Mentions=true`, even if a message contains `@everyone`. A message that pings goes out as plain text, since Discord doesn't ping from an embed.
- The shutdown post is sent straight away (it waits up to 5 seconds), since the server stops right after.
- Without a `discord.txt` nothing is posted, in Discord or game chat.
- Posting is asynchronous, so a slow or unreachable Discord never lags the server.
- Records, streaks and the live message's id are saved with the world, in
  `Saves\<world>\<game>\AzraelBloodMoon\` (`history.txt`, `players.txt`, `state.txt`), so they carry on
  after restarts and each world keeps its own.
- `/bm` works without a webhook, and even without a `discord.txt`.
- `discord.txt` holds a secret (anyone with the URL can post there): it's gitignored, and `build.ps1`
  leaves it out of **every** zip, including the private `-with-sound` one.

**Changelog**
- 1.5.0: players get an on-screen blood moon countdown, a warning banner, an optional red pulse at horde start, a `survived` clip at the dawn after a blood moon, and an in-game settings window (`Insert` or `bmsound ui`). Servers get a live countdown message that edits itself instead of re-posting, Discord timestamps in each reader's time zone (`{when}`, `{whenat}`), live death alerts, a "last one standing" post, recap awards (MVP, First Blood, First to Fall, Untouchable, special zombies), saved horde history with server records, survival streaks, a weekly leaderboard, `/bm` in game chat, built-in warning and dawn sounds for everyone, and an alert when the blood moon day moves or is skipped.
- 1.4.0: cleaner blood moon messages that say how long is left in hours as well as days: "Blood Moon in 1 day 6 hours", with the horde's start time and the real-time wait. New placeholders `{timeleft}`, `{realtime}`, `{hours}`, `{starts}` and `{dawn}`. Start and update messages count down to dawn. Discord embeds get a title line and a timestamp; game chat shows a bright headline with the details under it. Old 1.3.0 default wording in `discord.txt` is upgraded on load. `bmdiscord`, `bmsound` and `bmdiscord test` show the time left too.
- 1.3.0: players: several clips per kind (`bloodmoon2.ogg`, `bloodmoon-scary.wav`...) play one at random, and each kind has its own volume (`BloodMoonVolume`, `SpawnVolume`, `MorningVolume`, `NightVolume`). Server: horde recap in the dawn post (`Recap`), server start/stop and player join/leave posts, coloured embeds (`Embeds`), and the same messages in game chat (`InGameChat`, `InGameChatFor`). `bmdiscord recap`, and `bmdiscord test` covers the new messages.
- 1.2.2: the morning and night bells replace the game's own dawn and dusk sounds instead of playing on top of them (only while that bell is on and its file is loaded). If `WarningHour` is at or after this world's dusk, the warning plays one hour before dusk instead of never, and the log and `bmsound` say so. `settings.txt` now lists `Spawn`, `Morning` and `Night`. `PUT_YOUR_SOUND_HERE.txt` names those clips too.
- 1.2.1: morning and night no longer play together when a world finishes loading. The enter-world clip waits until the clock has settled. Dawn and dusk also play once per event day, and a second init keeps a single player or Discord object.
- 1.2.0: optional clips for entering the world (`spawn`), dawn (`morning`), and dusk (`night`).
  Dawn and dusk follow the world's day length. `bmsound test` can play each clip.
- 1.1.0: server-side Discord posts with a fully custom schedule (any number of reminders, daily
  countdown, horde start, updates during the horde, dawn) and the `bmdiscord` console command.
  Server plays a vanilla horde sound (`alarm1_oneshot`) for every player; players with their own clip
  hear only theirs. Fixed start/dawn both posting when a time skip lands after midnight.
- 1.0.1: `bmsound` now works on multiplayer servers that don't have the mod.
- 1.0.0: first version.

---

## Bait UI

Optional client add-on for Zombie and Animal Bait: roster window (Home key), name tags with HP bars, party list, fed tags and an admin window. Players only; needs Bait 1.17.0+ on the server for the current UI (1.3.0 is the oldest that can talk to it). See [BaitUI/README.md](BaitUI/README.md).

**1.11.1:** thrall page buttons that don't apply (Scream on a non-screamer, Reset perks with no perks, features the server's Bait is too old for) are hidden instead of showing blank with a tooltip. **1.11.0:** Give, Lend and Lent out buttons on the thrall page with a player picker, and an accept/decline popup when someone offers you a thrall; creature icons, Elite/Boss badges, drag to reorder, multi-select, favourites, compare and help pages; a bait counter, mode icons, boss bar, blood moon panel, inventory side panel, rare creature alerts, a look key, toast settings and a wheel setup window to pick what each quick-actions slice does (needs Bait 1.17.0). **1.10.0:** follow distance - / + buttons on the Groups tab (needs Bait 1.16.0). **1.9.0:** cleaner, tabbed roster (Thralls, Groups, Display, Keys, Tools) with a command bar, choosable columns and a window size setting; every per-thrall action on the thrall page; a bestiary, a session summary, a new thrall setup popup and a tame banner; damage numbers, target lines, a downed panel with Revive buttons, colour-blind HP bars; track a thrall on the compass, Alt+1-9 to call or stow, a go-to key, a bait crafting shortcut; grouped kill feed with a filter; German, Spanish, French and Portuguese labels; admin tabs for feed rates, the exclude list and every player's thralls. Parts need Bait 1.12.0. **1.8.0:** thrall page (stats, perks, guard, patrol, scout, evolve, blood moon mode), name search, tooltips on every button, map markers, HP strip, compact party list, coloured rows, Dark/Light/High contrast themes and a taming helper. Parts need Bait 1.10.0. **1.7.0:** filter, sort and 8/12/16 rows per page, row details, Heal box and move arrows, team buttons, Bring all here, draggable window, group hotkeys (F6/F7/F8), a quick-actions wheel (middle mouse), low HP flash and sound, downed countdown tags, level-up glow and a kill feed. Parts need Bait 1.9.0. **1.6.6:** Auto (auto-revive) tick box per row.

---

## Drone Loot Filter

Companion for tehAon's Drone Automation. Each player chooses items their Auto-Loot drone leaves alone (bags, containers and loose items) with `/dai`. See [DroneLootFilter/README.md](DroneLootFilter/README.md).

- **1.3.1:** fix: storage alerts went to every drone owner, even with no Auto-Loot module fitted, and repeated whenever storage went up and down around a level. Now only drones with the Auto-Loot module alert (`AutoLootModule`), a level re-arms only 15 points below it (`StorageRearmBelow`), and the same level of one drone alerts at most every 5 minutes (`StorageAlertCooldown`). `/dai storage` says when a drone gets no alerts.
- **1.3.0:** storage alerts. Owners get a toast when their drone's storage reaches 75% and 90%, and a toast with a sound plus a chat line when it is full (`StorageAlerts`, `StorageAlertSound`). `/dai storage` shows how full it is, `/dai alerts on|off` turns the alerts off per player. **Optional client UI in the same mod:** players who also install it on their own game (EAC off) get a storage light next to the toolbelt, a `32/48` label with a bar over the drone, and a Drone window (End key or `/dai ui`) with Storage, Ignore list, Recently taken and Settings tabs. Players without it get the toasts only. `SkipLocked` now really works (the hook was missing from the source).

---

## Zombie and Animal Bait

**Server only; players install nothing.** A craftable throwable that pulls zombies and animals to a spot.

- **Item:** Zombie and Animal Bait. Recipe: 2 rotting flesh + 1 plant fiber makes 2 baits.
- **Use:** throw it like a rock. Once it lands it calls every zombie and animal within 40 blocks for 45 seconds. Whatever reaches it stops and eats until it is used up (400 eat ticks, about 20 seconds of one animal eating).
- **How it works:** vanilla already has throwable decoys (rocks, snowballs) that zombies chase through the ApproachDistraction AI task. Animals don't have that task, so this adds it to each animal's task list (after attacking, before Look/Wander). Skipped: bosses, vultures, insect swarms.
- **Protected while baited (1.1.0):** a creature that is going for (or eating) the bait is only hurt by the player who threw it. Turrets (auto and mini) stop picking it as a target, and damage from traps, fire, other monsters and other defences is cancelled. Damage the thrower deals still counts, and so do hunger, falling and despawn, so nothing gets stuck alive. Once the bait is gone the creature is a normal target again.
- **Limits:** turret bullets are credited to the turret's owner, so a stray bullet from the thrower's own turret can still hit a baited creature in its line of fire (the turret just won't aim at it). Hits from other players are not blocked (their client sends that damage to the server).
- Tune the radius, time and eat ticks in `Config/items.xml`.
- Taming, thralls and every `/thrall` command: see [Bait/README.md](Bait/README.md).
- **1.19.1:** no gameplay change. Faster server tick: the bait-eating check reads the zombie directly instead of through reflection on every AI update, and the taunt pass caches a reflection lookup.
- **1.19.0:** tamed elites, mini-bosses and bosses play their own alert sound once when they come into a player's render range, for the owner and everyone else (`ThrallArriveSound`). The boss aura and its warning sound stay off.
- **1.18.2:** tamed rabbits don't stress when carried (with Tame Rabbits, `ThrallChickensCalm` now covers rabbits too), and a carried rabbit thrall put down as a Tame Rabbit is swapped back into your thrall instead of being lost.
- **1.18.1:** tamed PROJECT Z Bitch mini-bosses no longer scream every 8 seconds (wild ones still do). Thralls lose any buff that only replays a sound on a timer (`ThrallsQuietSounds`).
- **1.18.0:** thralls stay out of your way. Followers walk to their own spot behind and beside you instead of onto you (`FollowBehind`), and a thrall that isn't fighting steps aside when any player comes within 2.5 m of it or walks or aims its way from up to 6 m (`GiveWay`, `GiveWayRadius`, `GiveWayAhead`, `GiveWayAngle`).
- **1.17.4:** tamed chickens never get chicken stress while you carry them, so no full-stress events (dropped or angry chicken, zombie horde, murder chickens, enraged zombies), and they are put down calm. Wild chickens are unchanged. `ThrallChickensCalm=false` turns it off.
- **1.17.3:** level-up toasts no longer fall minutes behind: level-ups are gathered for a few seconds and shown as one toast per player with the current level (`LevelToastSeconds`). Players running Bait UI get no level-up toast, since its roster already shows levels (`LevelToastsWithUi=true` brings it back).
- **1.17.2:** works on 7 Days to Die V3.5 and still on V3.4 (V3.5 changed the game's add-buff method; Bait now finds it at runtime, so 1.17.1 and older break on V3.5 but 1.17.2 runs on both). Also: thralls get the kill on bosses, mini-bosses and elites they fought, whoever lands the last hit (`BossAssistSeconds`), and those kills are worth more toward the next level (`BossKillXp` 8, `MiniBossKillXp` 4, `EliteKillXp` 2). PROJECT Z's ordinary zombies with boss-named tags (`bossMajor`, ...) no longer count as bosses.
- **1.17.1:** thralls keep the same outfit colour every time they come back (called, revived, put down, after a restart); a red hoodie stays red. `ThrallsKeepLook=false` turns it off.
- **1.17.0:** give or lend a thrall to another player: `/thrall give|lend <n> <player>`, they `/thrall accept` or `/thrall decline`; `/thrall reclaim` and `/thrall return` end a loan. Both players within `TransferRange` (20), the receiver needs room, everything about the thrall carries over. Also: `/thrall retreat`, party assist, sentry alerts, stuck rescue, `/thrall swap`, random names, prestige stars, kill bounty, admin taming events, a blood moon report, day/night modes, AFK guard, elite and boss tiers, baited creatures spare blocks, a claim leash, corpse cleanup, roster backups and a mod clash check. Bait UI 1.11.0 adds buttons, windows and HUD parts for all of it.
- **1.16.0:** follow distance per player: `/thrall distance <blocks>|near|mid|far|default` (range set by `PlayerFollowMin`/`PlayerFollowMax`), also on Bait UI 1.10.0's Groups tab.
- **1.15.1:** fix: PROJECT Z elite radiated thralls gave nearby players radiation sickness. Thralls now lose aura buffs that hit everything around them (`ThrallsStripAuras`).
- **1.15.0:** `/thrall treat` buffs (damage or speed, stronger with Rich and Feast bait), animal loot fetch (`/thrall fetch on`), optional hunger (`Hunger`, admin setting, off by default; `/thrall feed`), a daily taming bonus (first tame each game day takes half the bait), and bosses (like Alphas) only take Feast Bait.
- **1.14.2:** fix: thralls damaged players' blocks (bad with PROJECT Z, whose zombie hands do up to 7500 block damage). A thrall's swings, spit and shots no longer damage any block, and explosions a thrall sets off (a Demolisher's charge, a cop's blast) do no block damage. `ThrallsSpareBlocks`, on by default. Also fixes aggressive thralls never starting a fight (the game's target search stopped at the nearest creature, usually another thrall).
- **1.14.1:** fix: thralls could still break their owner's limbs and hurt them. The on-hit effects ran before the hit was sent to a remote player, so Bait now refuses the whole hit at `CanDamageEntity`, and refuses any buff a thrall would put on a player it may not hit.
- **1.14.0:** thralls are immune to negative status effects (bleeding, burning, poison, infection, stun, broken limbs, slows, PROJECT Z debuffs): `ThrallsImmuneToDebuffs` (default on), `DebuffWords`, `DebuffAllow`.
- **1.13.3:** fix: thralls no longer bleed to death. Bleeds from someone who may not hurt the thrall (owner, other players, other thralls, traps) are refused, and thralls are immune to bleeding by default (`ThrallsImmuneToBleed`; with it off, wild bleeds stop at 1 HP, `BleedCanKillThralls`).
- **1.13.2:** fix: thralls no longer hurt their owner (or any player) on a dedicated server. A zombie's melee hit on a remote player is applied by that player's client, so it went around the "thralls never hurt players" check.
- **1.13.1:** stop writing `AzraelBaitTrace.log` and an always-on kill-trace line on every thrall death. Death toasts still name the killing blow.
- **1.13.0:** better control over Discord posts: `webhook.txt` now picks which posts are sent (tames: rare, all or off, with a minimum level; level milestones; evolutions; retirements; Alpha sightings and tames), how each one reads, and the bot name. `Enabled=off` or `/thrall admin webhook off` stops them all. `/thrall admin webhook reload|test` without a restart. A webhook.txt that is only the URL still works.
- **1.12.1:** fix: spike traps, barbed wire, blade traps and electric fences no longer kill thralls (`TrapsSpareThralls`, on by default).
- **1.12.0:** thralls guard your backpack when you die, rush to you at low HP, walk quietly while you crouch and make no heat; `/t` short commands and aliases; `/thrall scream`, `pvp`, `duel`, `secondchance`, `retire`, `kennel`, `goto`, `stats`; catch-up XP, owner XP share and quest kill credit; a named Alpha after every horde night (Feast bait only); new Thrall Whistle item, Bait Feeder and Thrall Kennel blocks; per-creature caps, taming resistance, `config preset casual|default|hardcore`, an admin audit log and a name filter. See [Bait/README.md](Bait/README.md#new-in-1120).
- **1.11.0:** stronger animal thralls: they keep up with the day-based level wild zombies start at, and deal 50% more and take a third less damage (`AnimalDayLevels`, `AnimalDamagePct`, `AnimalToughPct`).
- **1.10.0:** perks at levels 10/25/50, guard posts, patrol routes, blood moon mode, `/thrall top` leaderboard, `/thrall scout`, `/thrall evolve`, admin heal/revive/tp, and Discord posts for rare tames, level milestones and evolutions.
- **1.9.0:** thralls by name, `/thrall here`, `where`, `move`, `deaths`, teams, auto-heal, a low bait warning, uneaten bait comes back to the thrower, new Lure Bait (zombies only), bait stacks to 100. **1.8.0:** per-thrall auto-revive with plain bait (`/thrall autorevive <n>`).

Note: this changes animal AI for the whole server, but only things marked for animals pull them. Vanilla rocks and snowballs are still zombie-only, so only the bait draws animals.

---

## Keep Backpacks

Server only. Players install nothing and can leave EasyAntiCheat on. The server sends the bag times when they connect.

Death backpacks **never disappear** by default; other bags last **24 hours** (vanilla: everything 1 hour). Change any of them in `settings.txt`.

| Bag | settings.txt | Vanilla | Default |
|---|---|---|---|
| Player death backpack | `DeathBackpack` | 1 hour | permanent |
| Items you drop on the ground | `DroppedItems` | 1 hour | 24 hours |
| Vehicle storage bag (vehicle picked up/destroyed) | `VehicleBag` | 1 hour | 24 hours |
| Zombie loot bags | `ZombieLoot` | 1 hour | 24 hours |

A plain number is seconds. `24h`, `90m`, `3600s`, and `permanent` also work. `0` makes that bag vanish immediately. The game stores seconds ×20 in a 32-bit number, so anything above 107374182 seconds overflows and the bag vanishes. `permanent` is 100000000 seconds, about 3 years of that area being loaded.

The timer only counts while a player is near enough to keep the bag's area loaded. Opened bags that are emptied still disappear, as in vanilla. Zombie loot stays finite on purpose: every zombie can drop one, so permanent bags would pile up and slow the server.

| Command | Who | What it does |
|---|---|---|
| `kbags` | admin | Show the current times |
| `kbags reload` | admin | Re-read `settings.txt` and apply it. No server restart. |
| `kbags password <word>` | admin | Set the password `kbclear` requires. Saved in `password.txt` on the server. |
| `kbclear <password> [r=<blocks>] [count]` | admin, with the password | Remove dropped-item bags and loose items on the ground. `r=50` only within 50 blocks of you (from the server console: of the only player online). `count` only counts. |
| `/mybag` (chat) | every player | Your death backpacks: distance, direction, height and when you died, newest first. Works for bags in unloaded areas too. |

**Owner-only window.** For the first `OwnerOnly` (default `15m`, real time) after a death, the backpack
opens only for the player who died, and for their party (`OwnerOnlyParty=on`) and allies
(`OwnerOnlyAllies=on`). Anyone else is told whose bag it is and how long is left. After that it opens for
everyone, as in vanilla. `OwnerOnly=0` turns it off. `BagCommand` changes `/mybag`.

`kbclear` does not remove death backpacks, zombie loot bags, or vehicle storage bags. It only removes things in areas that are loaded right then. Bags in unloaded areas stay until someone goes there.

People already connected keep the old times until they rejoin. Anyone who connects after `kbags reload` gets the new times. There is no command that reloads a mod DLL. Replacing this mod's code still needs a server restart. `kbags reload` only refreshes the bag times.

**Changelog**
- 1.3.0: `/mybag` tells players where their death backpacks are. Death backpacks open only for their owner (and party/allies) for the first 15 minutes (`OwnerOnly`, `OwnerOnlyParty`, `OwnerOnlyAllies`). `kbclear` takes `r=<blocks>` to clear only near you, and `count` to only count. Now uses Harmony (the game's own `0_TFP_Harmony`), still server only.
- 1.2.2: `kbclear` is admin-only (permission 0) and still asks for the password. It used to be open to every player with only the password guarding it. A server that set its own permission for `kbclear` in `serveradmin.xml` keeps that setting.
- 1.2.1: works on game version 3.3 (3.3 removed the old backpack timer, which made the mod error at start-up). Times live in `settings.txt`; `kbags reload` applies them without a restart; `kbclear` removes dropped items in loaded areas.
- 1.2.0: dropped items and vehicle storage bags last 24 hours (were permanent).
- 1.1.0: zombie loot bags last 24 hours (was vanilla 1 hour).
- 1.0.0: death backpacks, dropped items and vehicle storage bags never despawn.

---

## Storage Backpack

**Server only.** Players install nothing and can leave EasyAntiCheat on; the server sends them the
new blocks, recipe and text when they join.

A craftable **Storage Backpack** (10 leather, 20 cloth, 2 duct tape, no workbench) that you set down
and fill like a chest (48 slots). To move it, **break it** up close with a melee tool or your fists
(100 HP). It goes **back into your inventory**: as a **Storage Backpack (Packed)** if it had things
in it, or a plain one if it was empty. The server keeps the contents; place the Packed backpack and
it's all back inside (newest first if you packed more than one). You get a private chat message when
it packs and unpacks.

If something else breaks it (a zombie, an explosion, a gun that doesn't harvest), it drops where it
stood as a **Storage Backpack (Packed)** with the contents inside. Whoever places that one gets them.

- Contents keep everything: quality, durability, mods, dyes, ammo counts.
- The packed backpack can be carried, dropped, stored or given to a friend; whoever places it gets the contents.
- A dropped packed backpack stays on the ground for 24 hours (vanilla drops: 1 minute to 1 hour).
- Contents that went back to your inventory are yours: a friend who places your Packed backpack gets an empty one. A Packed backpack dropped on the ground (zombie, explosion, gun) belongs to whoever places it.
- Packed backpacks don't stack, can't be sold to traders and can't be scrapped.
- No backpacks inside backpacks: a packed backpack can't go inside another one. If one is inside when you break a backpack, it drops next to it (still packed, contents safe). Empty backpacks can go inside, they are plain items.
- Drone Automation's Auto-Loot drones leave both backpack items alone, on the ground and in containers (no need to add them to `/dai`).
- **POI resets don't take it.** A quest (or a reset command) puts a POI back the way it was, which used to wipe a backpack placed inside it, contents and all. Now the server saves every backpack in the POI just before it resets and gives the owner (whoever placed it) a Storage Backpack (Packed) at their feet: right away if they're online, otherwise when they next join. Place it and everything is back.

**How it stays dupe-safe.** Vanilla places blocks on the client and sends only the block, never the
item, so the contents can't live inside the item. The server keeps them instead: packing saves the
contents to `<save>/AzraelStorageBackpack/<id>.bin`, and the packed item carries only that id. When a
player places a packed backpack, the server reads the id from the item that player is holding, puts
the contents back, and retires the record. An id can unpack only once, so copying an item can't copy
its contents. Unpacked records move to `used/` and are deleted after 7 days.

| Server console | What it does |
|---|---|
| `sbp` | List stored backpacks, newest first (`active` = still packed, `used` = unpacked in the last 7 days) |
| `sbp lost` | Lost backpacks: every backpack a POI reset saved, and every Packed backpack placed without its contents, with id, owner, where, why and what was inside. `sbp lost all` also shows ones that were unpacked since. The same list is in `<save>/AzraelStorageBackpack/lost.txt`. |
| `sbp items <id>` | What's inside a stored backpack (still packed, or unpacked in the last 7 days) |
| `sbp give <player> <id>` | Drop a packed backpack with that id at an online player (name or entity id). Brings back a lost one; a `used` id is made active again. |

Every pack and unpack is in the server log (`[StorageBackpack] Packed backpack at ... into <id> for <name>`), which is where to find the id.
A backpack that was placed and then wiped (for example by a POI reset before 1.1.0) can still be brought back for 7 days: take the id of the last `Unpacked <id> at ...` line for it and run `sbp give <player> <id>`. If a player's name has look-alike characters (O and 0), use their entity id from `lp`.

Change the size in `Config/loot.xml` (`size="8,6"`), the recipe in `Config/recipes.xml`, and the HP in
`Config/blocks.xml` (`MaxDamage`). Don't shrink the size on a running server: placed backpacks drop
whatever no longer fits as a loot bag.

**Changelog**
- 1.1.0: backpacks inside a POI are saved just before the POI resets and handed back to whoever placed them (at once, or when they next join). New lost list (`sbp lost`, `lost.txt`) with id, owner and contents, and `sbp items <id>`. `sbp give` explains why it failed.
- 1.0.4: a backpack with things in it comes back as a Storage Backpack (Packed), not the plain one. So it no longer stacks with empty backpacks, drops out when it's inside another backpack you pack, and can't be scrapped. A placed backpack turns into the Packed block when you close it with things inside.
- 1.0.3: breaking a backpack with a melee tool puts it back in your inventory (the game does that itself); the server keeps the contents for you and refills the next Storage Backpack you place. Chat messages say what was packed and unpacked.
- 1.0.2: packed backpacks inside a backpack drop out next to it when it's packed instead of nesting (nesting gave unlimited storage in one slot).
- 1.0.1: breaking a backpack no longer also puts a plain backpack in your inventory (the game does that for blocks without a Destroy drop, which duplicated empty backpacks). Drone Automation Auto-Loot drones no longer pick up backpacks.
- 1.0.0: first version.

---

## Azrael Block Guard

Stops your own turrets and gyrocopters from wrecking your base. Turret Claim Guard's `settings.txt` is now `TurretClaimGuard/settings.txt`. Without the mod on a player's PC only the gyro part is missing for that player: the turret part is server only.

Download `AzraelBlockGuard`, unzip it into `Mods`, and **remove the old Turret Claim Guard and Gyro Safe folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Open `Mods/AzraelBlockGuard/features.txt` and set a part to `false`, then restart:

```
TurretClaimGuard=true
GyroSafe=true
```

A part that is off loads nothing (no patches, no chat commands); its console commands only say that it is off.

**Changelog**
- 1.0.0: first version. Merges Turret Claim Guard 1.0.0 and Gyro Safe 1.0.0 with no change to what they do. Each part can be turned off on its own.

### Turret Claim Guard

**Server only.** Players install nothing and can leave EasyAntiCheat on.

Player turrets no longer chip away at your base. In vanilla every turret shot that misses, or a shotgun
pellet that spreads into the wall a zombie is standing against, damages that block: the auto, shotgun and
M60 turrets do 1 (x2 on wood), junk turret regular and AP ammo 1, the junk sledge 17 and up. With this mod
a turret does **no block damage inside a protected land claim**. Zombies still take full damage, and
outside claims turrets behave as in vanilla.

Set what counts as protected in `settings.txt`:

| Setting | Values | Default |
|---|---|---|
| `Protect` | `own` (the turret owner's claim), `allies` (owner's claim plus their allies'), `any` (every active claim), `off` | `allies` |
| `BlockTurrets` | auto, shotgun and M60 turrets (`on`/`off`) | `on` |
| `JunkTurrets` | junk turret and junk sledge (`on`/`off`) | `on` |
| `LogBlocked` | log every blocked hit, for testing (`on`/`off`) | `off` |

A claim only counts while it's active, the same as vanilla (its owner hasn't been offline past the claim
expiry). "Allies" are the game's allies (friends list), the same ones a land claim already trusts.

| Server console | What it does |
|---|---|
| `tcg` | Show what is protected |
| `tcg reload` | Re-read `settings.txt`, takes effect right away |

Good to know:
- Turrets also can't set off explosive barrels that sit inside a protected claim (shooting the barrel is a block hit).
- A block turret a player is steering by hand fires from that player's game, not the server, so those shots aren't covered. Automatic fire always is.

How it works: turrets only fire on the server, and every shot ends in `ItemActionAttack.Hit`. The mod
prefixes it, works out the turret's owner (junk turrets pass their own entity id; the placed turrets are
tracked while `AutoTurretFireController.Fire` runs), asks the game's `World.GetLandClaimOwner` whether the
block is in the owner's, an ally's or someone else's claim, and sets the block damage to 0 when it's protected.

**Changelog**
- 1.0.0: first version.

### Gyro Safe

Gyrocopters no longer damage blocks or terrain they hit. Install on the players who fly and on the server. See [GyroSafe/README.md](GyroSafe/README.md).

### Deprecated: Turret Claim Guard and Gyro Safe

These were merged into Azrael Block Guard 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Azrael Client Tweaks

Client-side quality of life, in one mod. No Fog's `settings.txt` is now `NoFog/settings.txt`, Biome Cough's `settings.txt` and `Sounds/` folder are in `BiomeCough/`. Speedometer still keeps its settings in the game's user data folder. Chat and console commands (`/fog`, `/cough`, `speedo`) are unchanged.

Download `AzraelClientTweaks`, unzip it into `Mods`, and **remove the old Drag Spread, No Fog, Speedometer and Biome Cough Sound folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Open `Mods/AzraelClientTweaks/features.txt` and set a part to `false`, then restart:

```
DragSpread=true
NoFog=true
Speedometer=true
BiomeCough=true
```

A part that is off loads nothing (no patches, no chat commands); its console commands only say that it is off.

**Changelog**
- 1.0.0: first version. Merges Drag Spread 1.0.0, No Fog 1.0.0, Speedometer 1.1.1 and Biome Cough Sound 1.0.1 with no change to what they do. Each part can be turned off on its own.

### Drag Spread

Click and drag a stack across inventory slots to spread it out.

1. Pick up a stack so it is on the cursor (left-click it, or right-click for half).
2. Hold a mouse button on a slot and sweep over the slots you want, then let go.
   - **Left button:** the stack is split evenly over the slots. Odd items go one each to the first slots
     you swept, so the whole stack is placed (unless the slots run out of room).
   - **Right button:** 1 item goes into each slot. The rest stays on the cursor.
3. Slots the drag will fill get a white border while you sweep.

It fills empty slots and tops up stacks of the same item (up to the stack limit). It works in every
inventory window: backpack, toolbelt, storage boxes, loot, vehicles, and workstation slots (fuel, tools and
inputs only take what they allow). One drag can cross from the backpack into a storage box. Locked slots
(lock timers, crafting) and quest items in containers are skipped, the same as a normal click.
A plain click (press and release on one slot) works as in vanilla, and Shift-click is untouched.

**Players only** (it is UI code), so each player who wants it installs it and needs EasyAntiCheat off.
Players without it are not affected, and the server needs nothing: items placed in a container go through
the game's normal container sync.

How it works: a Harmony prefix on `XUiC_ItemStack.Update` watches the mouse. NGUI stops updating its hover
target while a button is held, so the mod follows `UICamera.mouse0.current` (the slot under the mouse) to
see which slots the drag crosses. On release it sets each slot's `ItemStack`, which fires the same
`SlotChangedEvent` a normal click uses to write into the bag or container.

**Changelog**
- 1.0.0: first version.

### No Fog

Turns the fog off for you **every time you join a game**, the same as typing `gfx pp fog` in the F1 console,
so you never have to type it again. The game never saves `gfx pp fog`, which is why the fog comes back on
every join. The mod checks once a second, so it also stays off after you die and respawn, or if anything else
turns it back on.

Type **`/fog`** in chat:

- `/fog on` brings the fog back (and keeps it on), `/fog off` turns it off again.
- `/fog` on its own shows what is on and off.
- **Other effects:** `/fog <effect> off`, `on` or `game` for `motionblur`, `grain`, `ca` (chromatic aberration),
  `vignette`, `dof` (depth of field) and `bloom`. `game` (the default) leaves that effect to the game's own
  graphics options, and switching back to `game` puts back what the game had.
- `/fog effects off` turns everything off, `/fog reset` goes back to fog off and everything else left alone.
- `/fog help` lists the commands. In the F1 console, type them without the `/`.

Your choices are saved in `settings.txt` in the mod folder (`Off`, `On` or `Game` per effect), and
`JoinMessage=false` hides the one-line note in chat when you join. `/fog` never reaches the server or other
players' chat.

**Players only.** Each player who wants it installs it and needs EasyAntiCheat off. Only that player's view
changes; the server and other players need nothing. Works with or without PROJECT Z.

How it works: `gfx pp fog` (with no value it means 0) sets `PostProcessLayer.fog.enabled` on the main camera,
and the other effects are the `enabled` switch of each effect in the camera's post-processing profile, which is
what `gfx pp bloom 0` and so on change. The mod writes those itself, only when a value differs, and keeps the
post-processing layer on or off the way it was, so a player with post-processing turned off in the options doesn't
get it turned on. The post-processing types are read by reflection, so no extra game DLL is needed. A prefix on
`XUiC_Chat.TextInput_OnSubmitHandler` catches `/fog` before it is sent.

**Changelog**
- 1.0.0: first version.

### Speedometer

Shows your speed on the HUD, bottom right above the vehicle gas/health bars.

| Key / command (F1 console) | What it does |
|---|---|
| **F5** | Show / hide |
| **F2** | Switch MPH / KM/H |
| click it (inventory open) | Switch MPH / KM/H |
| `speedo` | Show current settings |
| `speedo off` / `on` / `always` | Hidden / in vehicles only (default) / on foot too |
| `speedo mph` / `kmh` / `unit` | Pick or switch the unit |
| `speedo key hide <key>` / `speedo key unit <key>` | Rebind a hotkey (`none` turns it off) |
| `speedo key reset` | Back to F5 / F2 |

F2 and F5 have no default binding in V3.2, and the game won't let players bind F-keys in Options,
so they can't clash with game controls. Hotkeys are ignored while typing, in menus, or paused.

Speed is measured from how far you (or your vehicle) actually moved, smoothed every 0.1 s, so it
works for drivers, passengers and on foot, and ignores teleports. Settings are saved per player in
`%APPDATA%\7DaysToDie\AzraelSpeedometer.txt`.

**Only players need it; the server doesn't.** Players launch without EAC.

**Changelog**
- 1.1.1: `speedo` now works on multiplayer servers that don't have the mod (runs on the player's PC). DisplayName is `Speedometer (MPH and KMH)` so Nexus will accept the zip (it rejects a slash in the file name). Website is the GitHub repo, matching the other mods.
- 1.1.0: F5/F2 hotkeys (rebindable), on-screen confirmation, moved above the vehicle gauges.
- 1.0.0: first version.

### Biome Cough Sound

Change the cough you hear in the **burnt forest, desert, snow and wasteland** when you don't have the
weather gear for them. The plain forest has no hazard, so nothing changes there.

Type **`/cough`** in chat to open the menu:

- **Normal cough**, **Mute**, or **Use my files** (your own sounds, see below).
- **Pick a sound from the game:** a searchable list of every sound the game has loaded. **▶** plays it,
  **Use** makes it your cough. Looping sounds (ambience, engines) play once and stop.
- **Volume** for the replacement, and **Test** to hear what you'd hear now.
- **Look:** Dark, Rust, Blue or Contrast theme, menu size and background opacity.

The menu saves to `settings.txt` in the mod folder. The same options work without the menu:
`/cough default`, `/cough mute`, `/cough custom`, `/cough sound <name>`, `/cough reload`, `/cough test`,
`/cough volume <0-100>`, `/cough help`. In the F1 console, type them without the `/`.
`/cough` never reaches the server or other players' chat.

**Your own sounds**

1. Put `.ogg`, `.wav` or `.mp3` files in `Mods/AzraelBiomeCough/Sounds`. With several files, one is picked
   at random each time.
2. Optional: files in `Sounds/Male` play only for a male character and files in `Sounds/Female` only for a
   female one. Files directly in `Sounds` play for both. A character with no files of its own uses the ones in `Sounds`.
3. In game: `/cough`, then **Reload my files** and **Use my files**.

Short clips (1 to 3 seconds) work best; a new cough waits for the last one to finish. `.ogg` is the most
reliable format, and a `.wav` must be plain PCM. `Sounds/HOW_TO_ADD_SOUNDS.txt` in the zip has the same steps.
Your files are gitignored and never go in a release zip.

**Players only.** Each player who wants it installs it and needs EasyAntiCheat off. Only that player hears the
change; the server and other players need nothing. Works with or without PROJECT Z.

How it works: the four hazard buffs play `player#smoke` (`player1smoke` / `player2smoke`) through
`Audio.Manager.PlayInsidePlayerHead`, which only ever plays on your own PC. A Harmony prefix there swaps it while
one of those hazard buffs is on you (`OnlyBiomeHazards=true`, so a mod that reuses the sound elsewhere is left
alone). Game sounds are played from their own clip and audio source; your files load with `UnityWebRequest` and
play through the game's player voice source, so the game's volume sliders apply. A prefix on
`XUiC_Chat.TextInput_OnSubmitHandler` catches `/cough` before it is sent. The menu is drawn with Unity IMGUI, so
there are no XUi files for a dedicated server to overwrite.

**Changelog**
- 1.0.1: `cough` now works on multiplayer servers that don't have the mod (runs on the player's PC).
- 1.0.0: first version.

### Deprecated: Drag Spread, No Fog, Speedometer and Biome Cough Sound

These were merged into Azrael Client Tweaks 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Repair Pad

**Server only.** Players install nothing and can leave EasyAntiCheat on.

A powered pressure plate that repairs your whole base. Step on a **Repair Pad** and the server repairs every
damaged block in the land claim the pad sits in, paid for from **Repair Supply Chests** in that same claim: building materials first, then repair kits for
whatever the materials couldn't cover. No other storage is ever touched. If supplies run short it repairs
what it can, most damaged blocks first, and tells you in chat what it fixed, what it used, and exactly what
is missing to finish (for example `Missing: 40 Concrete Mix, 12 Forged Iron, or 3 Repair Kit.`).

| Block | Recipe | Notes |
|---|---|---|
| Repair Pad | Workbench: 2500 forged steel, 250 mechanical parts, 350 electrical parts | Needs power. Unlocked by the Electrician crafting skill. |
| Repair Supply Chest | Workbench: 10 forged steel, 5 mechanical parts | Steel writable crate (80 slots), lockable. Any number per claim. |

Rules:
- The pad works only inside an active land claim owned by the player stepping on it or one of their allies.
  The area is the whole claim (your server's land claim size), full height.
- Claims that overlap count as one base: two claim blocks stacked on top of each other, or placed so their
  areas overlap, are all repaired, and Repair Supply Chests in any of them are used.
- It fires once per step, then waits `CooldownSeconds` before it can run again.
- A supply chest someone has open is skipped, so close them before stepping on the pad.
- The scan and the repairs are spread over many frames, so even a big claim never stalls the server.

`settings.txt`:

| Setting | Values | Default |
|---|---|---|
| `CostMode` | `both` (materials first, then repair kits for the rest), `materials` (only materials: each block costs what a repair hammer would, concrete mix for concrete, forged iron for steel and so on) or `kits` (only repair kits) | `both` |
| `HpPerKit` | hit points one repair kit restores, spread over as many blocks as it covers | `10000` |
| `KitItem` | the item that counts as a kit | `resourceRepairKit` |
| `CooldownSeconds` | seconds before the same pad can run again | `10` |
| `RequirePower` | the pad only works while powered (`on`/`off`) | `on` |
| `RepairsPerFrame` | blocks repaired per frame; lower it if a big repair hitches | `100` |
| `LogRuns` | a server log line for every pad run (`on`/`off`) | `on` |
| `LogFile` | the mod's own log files in `Mods/AzraelRepairPad/logs` (`on`/`off`), written even when `LogRuns` is off. `repairs.log`: every run that repaired something (who, which claims, what was repaired, used and missing). `problems.log`: every run that repaired nothing and why, refused steps (no power, outside a claim, recharging), warnings and errors | `on` |
| `LogFileMaxKB` | size in KB at which a log file rotates (`repairs.log` becomes `repairs.1.log`, `.1` becomes `.2`, and so on); each file rotates on its own | `1024` |
| `LogFileKeep` | how many rotated files to keep per log; `0` keeps none | `5` |

| Server console | What it does |
|---|---|
| `rpad` | Show how the pad is set up |
| `rpad reload` | Re-read `settings.txt`, takes effect right away |

How it works: the server checks the block under each player's feet and starts a repair when someone steps
onto a pad. It finds the claim through the game's land claim list (same owner, ally and expiry rules as
vanilla), scans the claim one chunk layer per frame, and charges materials with the same formula as the
game's own land claim repair (each block's repair items scaled by how damaged it is).

**Changelog**
- 1.1.1: fixed "Nothing in this claim needs repairing" when a base has two land claim blocks on top of each other or overlapping. The pad used only the nearest claim block, so damage in the part only the other claim covers was missed. It now repairs every overlapping claim (yours or an ally's) and takes supplies from chests in any of them. When nothing is repaired it also says if damaged blocks have no repair cost or part of the claim isn't loaded, and the server log line lists the claims it scanned. New rotating log files in the mod's `logs` folder: `repairs.log` for runs that repaired something, `problems.log` for runs that didn't, refused steps, warnings and errors (`LogFile`, `LogFileMaxKB`, `LogFileKeep`). Much more error logging: unloaded chunks, broken supply chests, blocks with no repair cost or an unknown repair item, blocks that fail to repair, chests that give less than they counted, and players who leave mid-run.
- 1.1.0: repair kits are now used as well. `CostMode=both` (new default) spends materials first, then kits on what is left. When supplies run short the chat message lists what is missing.
- 1.0.0: first version.

---

## Azrael Smart Boxes

Boxes that do the work when you close them, in one mod. Each box's `settings.txt` is now in its own folder (`BigMagicBox/`, `ButcherBlock/`). Block names did not change, so placed boxes and Big Magic Box ranges carry over.

Download `AzraelSmartBoxes`, unzip it into `Mods`, and **remove the old Big Magic Box and Butcher Block folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Open `Mods/AzraelSmartBoxes/features.txt` and set a part to `false`, then restart:

```
BigMagicBox=true
ButcherBlock=true
```

A part that is off loads nothing (no patches, no chat commands); its console commands only say that it is off.
Its XML (sounds, blocks, recipes) is switched separately: put its `include` line in a comment in each `Config/*.xml` that has one.

**Changelog**
- 1.0.1: the Butcher Block also butchers rabbits from the Tame Rabbits hutch (10 raw meat, 2 leather, 5 bone). Without Tame Rabbits it works as before. Messages say rabbits, chickens or animals to match what's in the box.
- 1.0.0: first version. Merges Big Magic Box 1.0.0 and Butcher Block 1.0.0 with no change to what they do. Each part can be turned off on its own.

### Big Magic Box

**Server only.** Players install nothing and can leave EasyAntiCheat on. Named by Kats.

A storage box that sorts. Drop a haul in and close it: a second later every item goes into the crate nearby
that already holds that item, all crates at once. Anything with no home stays in the box, so it doubles as
your "undecided" pile, and you get a private chat message saying how it went.

How to use it:
1. Put down a land claim. The box only works inside your claim or an ally's.
2. Craft a **Big Magic Box** in your backpack (known from the start): 5 forged steel, 20 forged iron,
   15 mechanical parts, 5 electrical parts. It holds 80 slots (8 x 10).
3. Give every item a home: put one of it in the crate where it should live. The box never starts new piles,
   it only tops up crates that already hold that item.
4. Dump loot in the box and close it.

**Range is up to you.** It's counted from the box in every direction, up and down too. First match wins,
and nothing goes past the server's `MaxRange`:

| Where the range comes from | How |
|---|---|
| That one box | Write `Range 15` (or `Range: 15`, `Range 15m`) anywhere on the box's label |
| All your boxes | Type `/bmb range 15` in chat (`/bmb range off` goes back to the default) |
| A perk or buff (overhauls) | The `sorterRange` cvar on the player who closes the box |
| The block | `MagicSorterRange` in blocks.xml (25) |
| The server | `DefaultRange` in `settings.txt` (25) |

Whose crates it fills, seen from the player who closed the box. A crate is filled only when all of these hold:
- it is in that player's land claim or an ally's, whoever placed the crate. Where your claim overlaps a
  stranger's, nothing there is filled. At a trader only when Trader Protection is "Claimable";
- its padlock lets that player in. Your own padlocked crates (your private stash) are filled first, then
  the nearest ones. Locked slots are left alone, in the box and in the crate;
- its label doesn't have `NoSort` or `Admin` on it (whole word, any case);
- it was placed by a player (never POI loot, never another magic box), and nobody has it open. An open crate
  is filled as soon as it's closed, for up to 5 minutes.

Opening the box stops it. A box the server force-closes (the player lagged out) doesn't sort, so the
player's late copy of the box can't duplicate items.

**Switching from tehAon's Sorting Box:** the block keeps that mod's `sortingBox` name, its
`sortingBoxStorage` loot list and its `sorterRange` / `sorterSlots` / `sorterDelay` cvars, so boxes already
placed keep their items and start sorting with this mod. Stop the server, **delete the old `SortingBox`
folder**, put `AzraelBigMagicBox` in, start it. (Both at once would define the block twice.) Overhaul XML
that adds `SorterBlock="true"` to its own blocks works too. Settings move to our `settings.txt`.

`settings.txt` (server):

| Setting | Default | |
|---|---|---|
| `DefaultRange` | 25 | metres, when nobody picked a range |
| `MaxRange` | 100 | the most anyone gets, from any source. No built-in cap; only crates in loaded chunks are found |
| `PlayerRange` | on | let players set ranges with box labels and `/bmb range` |
| `AllyClaims` / `PartyCountsAsAlly` | on / off | allies' (and party members') claims count like your own |
| `IgnoreLabels` | NoSort,Admin | crates labelled with one of these words are never filled |
| `NotifyMode` | chat | `chat` (private message), `tooltip`, `both`, `off` |
| `SettleSeconds` / `BusyWaitSeconds` | 1 / 300 | wait after a close; how long to wait for a crate that's open |
| `DefaultDelay` | 0 | seconds between two crates, 0 = all at once |
| `PlaySounds`, `SoundDistance`, `SoundVolume`, `SoundSpacing` | off, 16, 1, 0.5 | each crate plays its open/close sound as it's filled |
| `RangeCvar` / `SlotsCvar` / `DelayCvar` | sorterRange / sorterSlots / sorterDelay | player cvars that override the block |
| `AllowShrink` | off | let a box shrink when its owner's slots cvar drops (overflow drops in a bag) |
| `Debug` | off | log every sort |

| Command | What it does |
|---|---|
| `/bmb` (chat) | How it works, and your current range |
| `/bmb range <metres>` / `/bmb range off` (chat) | Your range for every box you close |
| `bmb` (server console) | Show the settings |
| `bmb reload` (server console) | Re-read `settings.txt` |

Player ranges are saved in `<save>/AzraelBigMagicBox/ranges.txt`.

Good to know:
- A server-side mod can't send new art, so it uses the game's rolling tool chest, tinted purple.
- 90 slots per box at most (the loot window's limit). The owner's `sorterSlots` cvar grows a box in place.
- Vehicles and drones aren't sorted into.

How it works: the mod hooks the server side of the game's container lock (`TEFeatureStorage.OnUnlockedServer`
for a close, `OnLockResponseServer` for an open, `LockManager.UnlockRequestServer` to spot forced closes).
A close queues a run; after `SettleSeconds` it walks the storage tile entities in range and moves matching
stacks, sending each changed container to players once.

Idea credit: tehAon's Sorting Box (MIT). Big Magic Box is our own code and XML.

**Changelog**
- 1.0.0: first version.

### Butcher Block

**Server only.** Players install nothing and can leave EasyAntiCheat on.

A block that butchers the chickens your chicken coops raise. Put the coop chickens (**Domesticated Chicken**)
into a **Butcher Block**, close it, and the server turns them into raw meat, feathers and bone, one every
2 seconds. You get the same amount as cutting up a chicken with a hunting knife (vanilla: 10 raw meat,
23 feathers, 5 bone), plus your harvesting bonus: The Huntsman perk, buffs and armor (Huntsman 5 doubles it).
The item in your hands never counts.

Rabbits from the **Rabbit Hutch** in [Tame Rabbits](#tame-rabbits) (**Domestic Rabbit**) work too:
10 raw meat, 2 leather and 5 bone each. Without Tame Rabbits installed that entry is simply skipped. Animals
you grab by hand (wild chickens and rabbits) can't be put into any box, so they can't go in either.

| Block | Recipe | Notes |
|---|---|---|
| Butcher Block | Workbench: 1500 forged steel, 200 mechanical parts, 500 wood, 1 hunting knife | 54 slots (9 x 6), lockable, writable. No power needed. |

Rules:
- The chickens and the output share the box. If the next chicken's meat, feathers and bone won't fit, it stops
  and tells you how many are left.
- Opening the box pauses it, and closing it starts again. The bonus used is that of the player who closed it.
- Only player-placed Butcher Blocks work. Slots you lock in the box are never touched.
- The yield is read from the animal's `butcherHarvest` drops in `entityclasses.xml`, so an overhaul's numbers
  are used. PROJECT Z 3.4.2 doesn't change chickens or coops.

`settings.txt`:

| Setting | Values | Default |
|---|---|---|
| `Animals` | what it butchers, as `item:entity` pairs separated by commas; items from a mod the server doesn't run are skipped | `domesticatedChicken:animalChicken,azrDomesticRabbit:animalRabbit` |
| `SecondsPerAnimal` | seconds per chicken; `0` does the whole box at once | `2` |
| `UsePerks` | add the closing player's harvesting bonus (`on`/`off`) | `on` |
| `YieldMultiplier` | extra multiplier for server balance | `1` |
| `UseWorldHarvestSetting` | also apply the world's harvest output setting (`on`/`off`) | `on` |
| `Notify` | tooltip to the player when it starts and finishes (`on`/`off`) | `on` |
| `LogRuns` | a server log line per finished batch (`on`/`off`) | `on` |

| Server console | What it does |
|---|---|
| `butcher` | Show the setup and what one chicken gives |
| `butcher reload` | Re-read `settings.txt`, takes effect right away |

**Changelog**
- 1.0.0: first version.

### Deprecated: Big Magic Box and Butcher Block

These were merged into Azrael Smart Boxes 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Tame Rabbits

**Server only.** The XML is sent to players by the server and the code runs only on the server, so players install
nothing and can leave EasyAntiCheat on. Works with or without PROJECT Z.

- **Grab rabbits.** Walk up to a wild rabbit bare-handed and press E, the same as a chicken. Wild rabbits still
  run from players, so sneak up on them.
- **Tame once put down.** Switch slots (or put it in a hutch) to put the rabbit down. That rabbit is a **Tame Rabbit**:
  it stays where you left it and hops around nearby, and it no longer runs from players. It still runs from
  zombies, bandits, predators and when hurt, and it can be killed and harvested like any rabbit. Grab it again any time.
- **Carry stress.** Carrying a rabbit builds stress like a chicken: moving builds it, running triples it, sneaking
  and standing still calm it. At full stress the game's chicken stress event fires (Sandbox option
  "Chicken Full Stress Event"). On Random a rabbit is dropped, brings a zombie horde (game stage 15+) or enrages
  nearby zombies; the angry chicken and murder chickens events are turned off for rabbits.
- **Bait thralls don't stress.** A rabbit that is one of your Bait thralls never builds stress (needs Bait 1.18.2 or newer).
- **Rabbit Hutch.** Works like the chicken coop and takes the coop's Lamp, Run and Nesting Box. Put rabbits in, fuel with
  Chicken Feed. Makes Leather and Animal Fat every in-game day, and a Domestic Rabbit every 3 days with 2 rabbits in.
  Recipe: the coop's (200 polymers, 100 wood, 50 nails, 10 forged iron, 8 duct tape) plus 10 leather. Unlocks with the
  coop in the Workstations crafting skill.
- Domestic Rabbits go back into a hutch or scrap into raw meat.
- **Hutches attract wild rabbits** (1.1.0). Once each in-game hour, a placed hutch with a free rabbit slot and fewer
  than 3 wild rabbits around it has a 25% chance to attract one more. It lures a wild rabbit from up to 100 m away
  (its wandering heads for the hutch), or, if none is around, a new wild rabbit appears on open ground 8 to 50 m from
  the hutch, never right on top of it. Wild rabbits within 50 m keep hanging around the hutch. It only works while a
  player is within 80 m, the same as the game's own animals. A full hutch stops attracting. Rabbits that are Bait
  thralls are left alone. All of this is in `settings.txt`; `hutch` in the F1 console shows each hutch near a player,
  `hutch reload` re-reads the settings.

Looks: the game has no model for a rabbit held in your hands, and a new model would mean every player installs the
mod. It uses the game's own posed rabbit (the one the rabbit sleeper block shows), so it may sit oddly in the hands.
The hutch uses the chicken coop's model and a tinted coop icon. The "Grab the Chicken" prompt now reads just "Grab",
since it shows for rabbits too.

To change what the hutch makes, edit `OutputTypes` and `Outputs` in `Config/blocks.xml`.

**Changelog**
- 1.1.0: Rabbit Hutches attract wild rabbits (lure or spawn within 50 m, up to 3 per hutch, 25% per in-game hour while the hutch has room). The mod now has a server DLL and a `settings.txt`.
- 1.0.0: first version.

---

## Slot Lock Fix (deprecated)

7 Days to Die V3.5 fixed this bug in the game itself (the backpack, bag and loot windows now save slot locks), so Slot Lock Fix is no longer built or released. It only ever mattered on V3.4. A stub `mod.json` and `ModInfo.xml` stay in `SlotLockFix/` for the website; the code is in git history if a V3.4 server needs it.

---

## Azrael Honk Sounds

Bicycle horn sounds, in one mod. A player's own `k9death.ogg` / `.wav` / `.mp3` now goes in `K9DeathSound/`, next to its `settings.txt`. No Ding Sound is XML only: switch it off in `Config/sounds.xml`.

Download `AzraelHonkSounds`, unzip it into `Mods`, and **remove the old K9 Death Sound and No Ding Sound folders**: running an old one next to this mod applies the same patches twice.

### Turning a part off

Open `Mods/AzraelHonkSounds/features.txt` and set a part to `false`, then restart:

```
K9DeathSound=true
```

A part that is off loads nothing (no patches, no chat commands); its console commands only say that it is off.
Its XML (sounds, blocks, recipes) is switched separately: put its `include` line in a comment in each `Config/*.xml` that has one.

**Changelog**
- 1.0.0: first version. Merges K9 Death Sound 1.1.0 and No Ding Sound 1.0.0 with no change to what they do. Each part can be turned off on its own.

### K9 Death Sound

Wolves, dire wolves, coyotes and zombie dogs honk a **bicycle horn** when they die, and make a random silly
noise from the game when they're hurt.

- **Server:** install it and everyone hears the horn and the hurt noises. Players install nothing and can keep EAC on.
- **Players (optional):** install it on your own PC (EAC off) and drop `k9death.ogg` / `.wav` / `.mp3` into the mod folder. You hear your clip instead of the horn. Other players still hear the horn.

How it works: the death sound is set to `AzraelK9Death/bicycle_horn`. The game ignores the part before the `/`, so without the mod's code it plays `bicycle_horn`. With the code and a clip loaded, that sound is swapped for your clip at the animal's position. Change `bicycle_horn` in `Config/entityclasses.xml` to use a different vanilla sound. The hurt noises are a pool of the game's own silly clips in `Config/sounds.xml` (`azraelK9Silly`); add or remove `AudioClip` lines to change it.

`settings.txt` (your PC): `Volume=1.0`, `MaxDistance=50`.

Your clip is gitignored and never goes in the public zip.

**Changelog**
- 1.1.0: hurt sounds, a random silly noise from the game each time one of them is hurt. Source now in this repository.
- 1.0.0: first version.

### No Ding Sound

Replaces the ding you hear when your tool hits a block that can't be broken (bedrock, the map edge) with a bicycle horn. It changes the game's keystone_impact_overlay sound. The server sends sound settings to players, so only the server needs the mod.

To use a different sound, edit the ClipName in `Config/sounds.xml` (any clip path from the game's `Data/Config/sounds.xml`).

### Deprecated: K9 Death Sound and No Ding Sound

These were merged into Azrael Honk Sounds 1.0.0. They are no longer built, released or offered as downloads. Stub `mod.json` and `ModInfo.xml` files stay in their old folders so the website can redirect the old pages here.

---

## Rules for new mods

- **If a mod doesn't need to be on the server, it must work without being on the server.**
  Client-only mods (HUD, sounds, etc.) must never require the server to install them.
- **Console commands in client-only mods:** on a multiplayer server the game sends *every* F1
  command to the server, which answers "Unknown command" if it doesn't have the mod. Client-only
  mods therefore Harmony-prefix `GUIWindowConsole.EnterCommand` and run their own command names
  locally with `SdtdConsole.ExecuteSync(cmd, null)` when `ConnectionManager.IsClient` is true.
  See `BmsConsolePatch` (BloodMoonSound) or `ClientConsolePatch` (ClientTweaks); copy that pattern
  and change only the command names (they must match `getCommands()`). Skip the patch on dedicated servers.
- Keep copyrighted assets (sounds, images) out of git and out of public zips (see Blood Moon Sound).

---

## Building

Requirements: .NET SDK (any recent version; builds `net48`) and a 7 Days to Die install.
The game's DLLs are **not** in this repo; the projects reference them from your install.

```powershell
.\build.ps1                     # build everything into .\dist (folders + release zips)
.\build.ps1 -Install            # also copy into the game's Mods folder
.\build.ps1 -Only Speedometer   # one mod
.\build.ps1 -GameDir "D:\Games\7 Days To Die"
```

The default game path is in `Directory.Build.props`. To change it on one PC without editing that
file, create `Directory.Build.local.props` (gitignored):

```xml
<Project><PropertyGroup><GameDir>D:\Games\7 Days To Die</GameDir></PropertyGroup></Project>
```

### Layout

```
<Mod>/mod/   files that ship as-is (ModInfo.xml, Config/...)
<Mod>/src/   C# source + .csproj (code mods only); the built .dll is added to the shipped folder
```

When bumping a version, update both `ModInfo.xml` and the `.csproj` `<Version>`, and the `version` field in that mod's `mod.json`.

Each mod folder has a `mod.json` for the public mod website. It is not copied into the game.
`download.file` is `<slug>-<version>.zip`, the name CI uploads.

---

## Releasing

Actions → **Release & Publish** builds one mod (or all of them) and can open a GitHub Release
tagged `Name-vVERSION` and upload that zip to Nexus. The version is the `Version` in `ModInfo.xml`.
A version that is already on GitHub or Nexus is skipped.

The build job runs on a self-hosted Linux runner labeled `[self-hosted, linux, 7d2d]`.
It needs a 7 Days to Die install, the same way the Sun Haven runners need the game
mounted: GitHub-hosted runners do not have `Assembly-CSharp.dll`.
The default path is in `Directory.Build.props`. The Docker runner sets
`RUNNER_7D2D_GAMEDIR`; otherwise the repository variable `SEVEND2D_DIR` is used.

Nexus uploads use the secret `NEXUSMODS_API_KEY` and the file id from the mod's Files tab
(Advanced), stored as `nexus_file_id` in `scripts/matrix/mod-matrix.json`. Mods without a
Nexus page (Spawn Control and the other merged mods, plus anything whose `nexus_mod_id` /
`nexus_file_id` is empty) still get a GitHub Release; the Nexus step is skipped with a
warning until the ids are filled in. The old Remove Any Entity page (12841) is a
deprecated standalone stub — new Spawn Control releases do not upload there.

The same run publishes the zip to the mods website
(`downloads.azraelsmods.com/7-days-to-die/<slug>/<version>/<slug>-<version>.zip`) and records
that version in `downloads.json`. That needs `CLOUDFLARE_API_TOKEN` and `CLOUDFLARE_ACCOUNT_ID`
on this repo. Without them the release still continues and the website file stays unchanged.
Releases that run at the same time each rewrite `downloads.json`, so the script reads it back
after a pause and writes its entry again until it stays. If the file cannot be read,
it is left alone rather than replaced.
