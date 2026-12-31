# Zombie and Animal Bait

Install, overview and changelog: [repository README](../README.md#zombie-and-animal-bait). This page is the taming and `/thrall` command reference. On-screen roster, HP bars and buttons: optional [Bait UI](../BaitUI/README.md) (client).

### Taming
Feed a wild zombie bait until it has eaten enough meals (4 for a walker, +2 feral, +4 radiated, +6 charged/infernal) and it becomes your thrall: it follows you, fights other zombies and never hurts players. Wild zombies near a thrall sometimes go for it instead of you.

Chat commands: `/thrall list | call <n> | stow [n|all] | release <n> | kill <n|all>`. Holding tamed zombies grants hidden perk buffs (Horde Bond I-III). Settings in `AzraelBait.cfg`. Server only.

Animals tame the same way (3 meals by default) and follow you. **Daycare:** stand where the pen is and run `/thrall tether <n|all> [radius]`; tethered creatures stay inside the circle, keep standing while you are offline, and do not use your active slots. `/thrall untether` frees them.

**Limits:** up to 27 owned (with `KatsSpecial`, on by default; `MaxOwned`, 20, when it is off), 4 active at once by default. Admins change any setting live with `/thrall config <name> <value>` (saved with the world); `/thrall config` lists them.

**Levels:** wild zombies spawn with a level (game day / 5, plus 5 per tier, plus 0-2, max 300) that makes them hit harder (+3% per level) and take less damage (3% per level, divided), and they gain a level by killing a player or thrall. Thralls gain a level every 8 kills and add it to your perk power. Turn off with `ZombieLevels=false`.

**Health:** `/thrall hp` (and `/thrall list`) show a health bar per thrall in chat, and you get a whisper when one drops below 50%, 25% and 10% (`HealthAlerts=false` to turn off). On-screen HP bars, name tags and a roster window are in the optional [Bait UI](../BaitUI/README.md) client mod.

### Thrall care and admin
- `/thrall name <n> <name>` nickname. `/thrall stay` / `follow <n|all>` hold position or follow.
- `/thrall mode <n|all> aggressive|defensive|passive`: defensive only fights what comes within 8 m of the thrall or you; passive never starts a fight.
- `/thrall heal <n>` spends 1 bait to restore 40% health. Out of combat thralls also regain 1% every 5 s.
- A fallen thrall returns after 300 s (`ReviveSeconds`, 0 = permadeath), or at once with `/thrall revive <n>` for 3 Plain, 2 Rich or 1 Feast bait (Plain is used first, then Rich, then Feast; `ReviveCostPlain/Rich/Feast`).
- `/thrall autorevive <n|all> [on|off]` turns auto-revive on or off for a thrall (off by default; without on/off it flips). When that thrall falls and you carry 3 plain Zombie and Animal Bait (`AutoReviveCost`; Rich and Feast never count), they are taken and it is back on its feet at once. Without the bait it waits downed as usual and comes back the moment you pick some up. `AutoRevive=false` turns the command off server-wide.
- Higher-level targets need more meals (+1 per 17 levels, never more than 27 meals in total: MaxFeeds).
- Tethers are refused inside someone else's land claim.
- Admins: `/thrall admin who | list <player> | release <player> <n> | limit <player> <owned> <active> | give <from> <to>` (per-player limits; `give` moves every thrall of one owner, by name or id from `who`, to a player).
- Wild zombie levels are now stored in a custom variable on the zombie (no marker buffs).

**Pack animals:** every animal thrall that is active and following you (not tethered, not downed) adds 4 bag slots, up to 48 (`PackSlotsPerAnimal`, `PackSlotsMax`). Tethered daycare pets do not count, so the bonus only helps while they travel with you.

**POIs and infestations:** a zombie that came from a POI sleeper volume or an infested POI counts as dead for that volume the moment it is tamed, so clear quests and respawn timers are not held up by your thralls.

**Toasts:** events (meals, taming, level-ups, low health, perk and pack changes, falls) show as the game's own on-screen toast, so players need nothing installed. Command replies stay in chat. `UseToasts=false` puts everything back in chat.

The commands work from chat (/thrall ...) and from the console (F1, `thrall ...`). Every command is logged as `[Bait] command from #id: ...`.

**Look-at HP:** aim at one of your thralls, or any wild zombie or animal, and a toast shows its name, level and HP (up to 25 m, `LookHp`, `LookHpWild`, `LookHpRange`, `LookHpAngle`). Server side only, no client mod. It is a toast under the crosshair area, not a floating bar.

## New in 1.19.1

- **No gameplay change, less server work.** The check that runs every AI update for a creature going for bait no longer uses reflection, and taunting a zombie caches its reflection lookup. Same behaviour, fewer allocations per tick.

## New in 1.19.0

- **Tamed bosses announce themselves.** When one of your tamed elites, mini-bosses or bosses comes into a player's render range (you log in, teleport, or walk back to where it is), that player hears the creature's own alert sound once: the snake's hiss for PROJECT Z's Nagaina, and so on. It goes with the movements the creature already plays when it loads in. Owner and other players alike, and only the player who just loaded it hears it.
- Render range is wider than a creature sound carries, so a thrall further than 20 m away plays it 20 m from you in its direction (`ThrallArriveSoundNear`).
- Once per thrall per player per 60 seconds (`ThrallArriveSoundCooldown`), so walking along the edge of render range doesn't repeat it. `ThrallArriveSoundMinTier`: 1 elites and up (default), 2 mini-bosses and up, 3 bosses only. `ThrallArriveSound=false` turns it off.
- The boss aura (screen effects, radiation and the wild boss warning sound) stays off for thralls, and looping sounds stay quiet (`ThrallsQuietSounds`).

## New in 1.18.2

- **Tamed rabbits don't stress either.** With Azrael Tame Rabbits on the server rabbits can be grabbed like chickens. Carrying one of your tamed rabbits builds no stress, the same as tamed chickens (`ThrallChickensCalm` covers both). Wild rabbits stress as usual.
- **Put-down rabbit thralls come back.** Tame Rabbits puts a grabbed rabbit down as a Tame Rabbit (another creature type). Bait now finds that rabbit and swaps it back for your thrall, with its name and level, instead of losing track of it. This works for any carried creature whose held item puts down a different creature.
- Tame Rabbits' Tame Rabbit can be tamed with 1 meal, like a wild rabbit (`AnimalFeeds`).

## New in 1.18.1

- **Tamed Bitch bosses stop screaming.** PROJECT Z's Bitch mini-boss carries a hidden buff that plays her scream every 8 seconds for as long as she lives. Once she is your thrall that buff is taken off (and refused if she gets it again on a respawn), so she is quiet. Wild Bitches still scream.
- It covers any creature buff that does nothing but replay a sound on a timer, so other mods' looping-noise buffs on thralls go quiet too. One-off sounds and normal attack, hurt and idle noises are unchanged. `ThrallsQuietSounds=false` turns it off.

## New in 1.18.0

- **Thralls stay out of your way.** Followers no longer walk right up to you: each one goes to its own spot behind you, fanned out to the sides, so they don't crowd you or each other (`FollowBehind=false` goes back to walking straight to you).
- **They step aside.** A thrall that isn't fighting moves out of the way when any player gets within 2.5 m of it (`GiveWayRadius`), or when it stands up to 6 m in front of a player who is walking or aiming its way (`GiveWayAhead`, within `GiveWayAngle` 30 degrees either side). It steps off to the side it is already on, so it clears doorways and hallways. Followers fall back in behind you, and daycare and patrol thralls go back to their circle or route afterwards. A thrall told to `/thrall stay` steps aside too and stays on its new spot. `GiveWay=false` turns it off.
- The follow distance (`/thrall distance`) still works; the closest a follower waits is just outside the step-aside circle, so the two never fight each other.

## New in 1.17.4

- **Tamed chickens don't stress.** Carrying one of your tamed chickens no longer fills the vanilla chicken stress meter, so none of the full-stress events can happen (the chicken drops, turns hostile, a zombie horde or murder chickens spawn, nearby zombies enrage). When you put it down it is calm: no distressed clucking every few seconds and no map marker. Wild chickens stress as usual. `ThrallChickensCalm=false` turns it off.
- How: the stress is worked out on the carrying player's game, so the server flags the carrier while they hold a tamed chicken and Bait's `Config/buffs.xml` keeps the vanilla stress timer at 0 for them. Players get that XML from the server, so it stays server only. The put-down chicken is swapped for a fresh copy of the thrall (same name, level and look), which clears the distressed state the player's game puts on it.
- **No dupes from the swap.** A player's game gives the chicken item the moment they press grab, before the server hears of it. If they grab the put-down chicken in the split second before Bait swaps it, that grab reaches the server for a creature that is already gone, and they would keep an extra chicken. Bait now notices those grabs and takes the item back (logged as `[Bait] took back a wildChicken ...`). This also covers the outfit-colour swap from 1.17.1.

## New in 1.17.3

- **Level-up toasts keep up.** The game shows toasts one at a time, a few seconds each. Bait used to send one toast per level, so a strong thrall on a kill streak queued dozens and the toast said "reached level 157" while it was already level 266. Level-ups now wait `LevelToastSeconds` (4) and go out as one toast per player with the current level, for example "Baloo reached level 266 (+3)." or "Level ups: Baloo 91, Bear 197.". The perk slot hint still shows when a slot opened.
- **No level-up toast with Bait UI.** A player whose client runs Bait UI sees levels in the roster (and the gold level glow), so the server no longer sends them a level-up toast. Set `LevelToastsWithUi=true` to send it anyway. Players without Bait UI still get the toast. Server only; Bait UI needs no update.

## New in 1.17.2

- **Works on V3.5 and V3.4.** V3.5 added a parameter to the game's `EntityBuffs.AddBuff`. Bait 1.17.1 and older then fail on V3.5 every time they give a buff (thrall tiers, the ward buff, treats, the pack perk) with a MissingMethodException, and the guard that keeps harmful buffs (bleeding, burning, debuffs, auras) off thralls and off players a thrall may not hit does not load at all. 1.17.2 finds the right `AddBuff` at runtime, so the same build runs on V3.4 and V3.5.
- **Boss and mini-boss kills count:** every thrall that hurt a boss, mini-boss or elite in the last `BossAssistSeconds` (120) now gets the kill when it dies, whoever or whatever lands the last hit (you, another player, a turret, fire, bleeding, an explosion). Before, a thrall only got a kill when the game named it as the killer, or when you landed the blow nearby, so a thrall that fought a whole boss fight usually got nothing toward its level. The thrall that did the most damage counts as the killer for the kill bounty and your XP share.
- **Big kills are worth more:** a boss kill counts as `BossKillXp` (8, one full level by default) kills toward the next level, a mini-boss as `MiniBossKillXp` (4) and an elite as `EliteKillXp` (2). Catch-up and double-XP events still multiply that. Set any of them to 1 for the old one-kill value. The kill counter itself still goes up by one.
- **Boss check fixed:** a boss is a creature with boss in its class name or `boss`, `bigBoss`, `hardBoss`, `ultraboss`, `miniboss`, `smallboss` or `mediumBoss` as a whole tag. PROJECT Z also puts tags like `bossMajor` and `bossBrigadier` on ordinary soldiers, janitors, utility workers, business men, inmates and lab zombies (so its bosses can find "their" zombies), and Bait used to treat all of those as bosses: Feast Bait only, 10 extra meals, boss starting levels. They are normal zombies again.
- Server side only. Bait UI unchanged.

## New in 1.17.1

- **Thralls keep their look:** a thrall now comes back in the same outfit colour every time it is called, revived, put down after being carried, or loaded after a restart. A red hoodie stays a red hoodie. Zombies with colour variants (Joe, Arlene, Marlene, the Nurse, the Party Girl and their feral and radiated kinds, plus any modded class with `AltMats`) used to roll a new colour each time they spawned.
- The look is the one it had when you tamed it. Thralls tamed before 1.17.1 keep the look they have the next time they are out. An evolved thrall keeps the same colour slot (a Joe in his second outfit becomes a Radiated Joe in his second outfit).
- `ThrallsKeepLook=true` (default). Set it to `false` in AzraelBait.cfg to go back to a random colour on every spawn. The colour is still remembered while it's off, so turning it back on brings every thrall back in its own colour.
- Server side only: clients work the colour out from the creature's id, so nothing new is sent and players install nothing.

## New in 1.17.0

- **Give a thrall:** `/thrall give <n|name> <player>` offers one thrall to another online player. They type `/thrall accept` (or `/thrall decline`) within 60 s (`TransferOfferSeconds`), and it's theirs for good, with everything it has: level, kills, XP, name, mode, perks, auto-revive and auto-heal, tether or guard post. It leaves your teams.
- **Lend a thrall:** `/thrall lend <n|name> <player>` works the same way, but the thrall comes back. While on loan it sits in the borrower's list (shown as `[borrowed from <owner>]`) and follows their orders, but they can't give, lend, release, kill, retire, rename or evolve it. `/thrall return [n|all]` hands it back; the owner takes it back any time, from anywhere, with `/thrall reclaim [n|all]` (`/thrall reclaim` alone lists what you lent out).
- Both players have to be within 20 blocks of each other (`TransferRange`) when the offer is made and when it is accepted. The receiver needs room: an offer over their `MaxOwned` or a per-creature cap is refused. Thralls you lent out still count toward your own limit, so they always fit when they come back.
- `ThrallTransfer=false` turns giving and lending off. Every give and lend goes in the admin audit log (`/thrall admin log`).
- Bait UI 1.11.0 adds Give and Lend buttons with a player picker, an accept/decline popup, and Reclaim/Return buttons. The commands work without it.
- **Retreat:** `/thrall retreat` pulls every thrall out with you back to you, ignoring fights for 4 s and taking no damage for 3 s, once a minute (`RetreatSeconds`, `RetreatShieldSeconds`, `RetreatCooldown`).
- **Party assist:** `/thrall assist on|off`: your thralls also go for what's hitting a party member within 30 blocks (`PartyAssist`, `AssistRange`).
- **Sentry alerts:** guards and daycare thralls warn you of screamers, radiated and tougher creatures and hostiles behind you (`SentryAlerts`, `SentryRange`; players: `/thrall sentry off`).
- **Stuck rescue:** a follower stuck far behind for 20 s is put at your side (`StuckSeconds`).
- **Swap:** `/thrall swap <out> <in>` stows one and calls the other. **Random names:** `/thrall name <n> random`.
- **Prestige:** at level 100, `/thrall prestige <n> yes` restarts a thrall at level 1 for a star (up to 5): +10% damage and 10% less damage taken per star (`PrestigeLevel`, `PrestigeDamagePct`, `PrestigeToughPct`).
- **Kill bounty:** 1 plain bait for every 100 thrall kills (`BountyKills`).
- **Taming events:** admins run `/thrall event <hours> half|double` (half the meals, or double thrall XP) and `/thrall event stop`.
- **Blood moon report:** at dawn each player gets their thralls' kills and downs for the night (`BloodMoonReport`).
- **Day and night modes:** `/thrall daynight <n|all> <day mode> <night mode>` (or `off`).
- **AFK guard:** stand still for 5 minutes and followers go defensive and hold (`AfkGuardSeconds`).
- **Elite and boss tiers:** elite and boss tagged creatures (PROJECT Z) need 6 and 10 extra meals and show as Elite or Boss (`EliteBossTiers`, `EliteMeals`, `BossMeals`).
- **Baited creatures spare blocks** while going for or eating bait (`BaitedSpareBlocks`). **Claim leash:** in your own claim, thralls don't chase more than 10 blocks outside it (`ClaimLeash`). **Corpse cleanup:** kills inside your claim vanish after 30 s (`CorpseCleanupSeconds`).
- **Roster backups:** admins: `/thrall backup [name]`, `backup list`, `backup restore <name> yes`.
- **Clash check:** at load, other mods that patch the same methods and missing buffs or items are logged, and admins are told once.

## New in 1.16.0

- **Follow distance per player:** `/thrall distance <blocks>` (or `near`, `mid`, `far`) sets how close your own followers stay; `/thrall distance default` goes back to the server's `FollowDistance` (5); `/thrall distance` shows your current value. Admins set the allowed range with `PlayerFollowMin` (2) and `PlayerFollowMax` (15). Saved per player with the world. Bait UI 1.10.0 has - / + buttons for it on the Groups tab.

## New in 1.15.1

- Fix: PROJECT Z elite radiated thralls gave nearby players radiation sickness. Those zombies carry an aura buff that puts active radiation on every player within 10 m each second. Because every player's game also runs the creature's buffs on its own copy, blocking it on the server wasn't enough. Thralls now lose every aura buff (one that puts effects on things around it), and new ones are refused. This also covers boss radiation auras and similar ones. `ThrallsStripAuras=true`, on by default.
- Server only.

## New in 1.15.0

- **Treats** (`/thrall treat <n|all> [damage|speed] [plain|rich|feast]`): one bait per thrall for a 2 minute buff. Damage: +15% plain, +30% Rich, +50% Feast. Speed: +15%, +25%, +40%. `TreatSeconds` sets the length (0 turns treats off).
- **Loot fetch** (`/thrall fetch on|off`, off for each player until they turn it on): animal thralls following you pick up items lying within 12 m (`FetchRange`) and drop them at your feet. Bait, items a player dropped or threw, and items next to another player are left alone. `LootFetch=false` turns it off server-wide.
- **Hunger** (server setting, off by default; admins: `/thrall config Hunger true`): a thrall needs a bait meal every 3 game days (`HungerDays`). A hungry thrall goes passive until fed and shows `[hungry]` in `/thrall list`; its own mode comes back once it eats. `/thrall feed <n|all>` costs 1 meal each, and a treat counts as a meal too. While hunger is off every thrall counts as fed, so turning it on never makes the whole roster hungry at once.
- **Bosses need Feast Bait** (`BossesNeedFeast`, on): like Alphas, a boss only counts Feast Bait meals toward taming. A boss is any creature with `boss` in its entity tags or class name, which covers PROJECT Z's bosses (boss, bossMajor, bigBoss, miniboss, smallboss, mediumBoss, hardBoss, ultraboss, boss<Name>).
- **Daily taming bonus** (`DailyTameBonus`, on): until you finish your first tame of the game day, your meals count double, so that tame takes half the bait.


- Fix: thralls still damaged players' blocks, badly with PROJECT Z installed (its zombie hands do up to 7500 block damage, and its Demolition elites blow up with 6250-7500). Bait already took away a thrall's dig and break-block AI, but a swing at an enemy that lands on the wall behind it, a ranged zombie's spit or shot, and explosions all damage blocks by other routes. Now:
  - A thrall's melee hits, spit and other shots do nothing to any block or terrain.
  - An explosion a thrall sets off (a Demolisher's charge when it is hit, a cop's death blast, explosive spit, a buff explosion) does no block damage. It still hurts creatures under the usual thrall rules, so it never hurts players it may not hit.
  - `ThrallsSpareBlocks=true` (the default) turns this on; set it to false to have thralls damage blocks again.
- Fix: thralls set to aggressive didn't go for zombies on their own, only hit back when attacked. The game's target search only looks at the single closest creature, and next to a thrall that is nearly always another thrall, which Bait refuses as a target, so the search came up empty. Thralls now run their own search: the closest creature they can see that isn't a thrall, a player or a baited creature (defensive thralls still only take ones close to them or you, and sneak follow still holds them back).
- Server only: players need nothing new.

## New in 1.14.1

- Fix: a thrall could still hurt its owner. Seen live: a thrall broke its owner's arm and leg and took half their HP. When a creature hits a player who joined the server, the game runs the hit's effects (broken or sprained limbs, stun, bleeding, PROJECT Z injuries) on the server first and only then sends the damage to that player's game. 1.13.2 dropped the damage, but those effects had already landed. Bait now refuses the whole hit at the game's first check ("can this attacker damage this player?"), so a thrall's swing does nothing at all to a player it may not hit, wherever that player is playing. Any buff a thrall would put on such a player is refused as well. `/thrall pvp` still allows hits between PvP opponents.

## New in 1.14.0

**Thralls are immune to negative status effects** (`ThrallsImmuneToDebuffs`, on by default). Bleeding, burning, poison, infection, stuns, knockdowns, broken or sprained limbs, slows, radiation, electric shocks and PROJECT Z's debuffs no longer go on a thrall, and any it already has (say, from before it was tamed) are taken off within half a second. Damage over time from a buff can't hurt a thrall either.
- A buff counts as negative when it does damage, when its name has one of `DebuffWords` (bleed, injury, broken, stun, poison, burn, infect, slow, ... editable in `AzraelBait.cfg`), or when another creature, player or block put it on.
- Kept: Bait's own `azrael*` buffs (perks, ward, whistle) and a creature's own buffs (boss auras, infernal or charged looks, AI states) unless their name marks them. `DebuffAllow=name1,name2` keeps any buff you name.
- `ThrallsImmuneToDebuffs=false` goes back to 1.13.3 (bleed immunity with `ThrallsImmuneToBleed`, friendly effects blocked).
- Being thrown back by a heavy hit is physics, not a status effect, so it still happens.

## New in 1.13.3

- Fix: thralls could bleed to death. Bleeding (and other damage over time like burning or poison) has no attacker, so it went around Bait's damage rules. The bleed from a hit Bait had blocked still landed, so your own bladed weapon, another player, another thrall or barbed wire could start a bleed that killed the thrall.
  - A harmful buff now only goes on a thrall when whoever caused it is allowed to hurt it (same rules as a hit: `OwnerCanHurtThralls`, `OthersCanHurtThralls`, PvP, duels, `TrapsSpareThralls`, grace and invulnerable mode).
  - Thralls are now immune to bleeding by default (`ThrallsImmuneToBleed=true`).
  - With `ThrallsImmuneToBleed=false`, bleeding from a wild zombie or animal still happens but stops at 1 HP, so only a real hit can finish a thrall (`BleedCanKillThralls=false`, the default).

## New in 1.13.2

- Fix: thralls hurt their owner on dedicated servers. When a zombie swings at a player who is on another PC, the server does not apply the hit itself: it sends it to that player's game to check the range and apply it. That path skipped Bait's "a thrall never hurts a player" rule, so a thrall fighting a zombie next to you could hit you. Bait now drops those hits too (unless `/thrall pvp` allows them). Hosts playing on their own server were never affected, only players who join it.

## New in 1.13.1

- The mod no longer hooks every Unity log to write `AzraelBaitTrace.log`, and no longer prints health, buffs and a stack trace to the server log on every thrall death. Death toasts still name the killing blow when `Kill` runs without `DamageEntity`.

## New in 1.13.0

**Discord posts you control.** `webhook.txt` (copy `webhook.example.txt`) now holds the webhook URL plus what gets posted and how it reads:
- `Enabled=off` stops every Bait post, even when Blood Moon Sound's `discord.txt` has a webhook. Admins can also type `/thrall admin webhook off` (and `on`) in game; that sets `WebhookEvents` and is saved with the world.
- `PostTames=rare|all|off` (rare is radiated, charged, infernal, bosses and demolishers, as before) and `TameMinLevel` to skip low-level tames.
- `LevelEvery` (0 = no level posts; without it, `WebhookLevelStep` from `AzraelBait.cfg` is used), `Evolutions`, `Retirements`, `AlphaSightings`, `AlphaTames` on or off.
- Every post has its own message (`MsgTame`, `MsgLevel`, `MsgEvolve`, `MsgRetire`, `MsgAlpha`, `MsgAlphaTamed`) with `{player}`, `{thrall}`, `{creature}`, `{level}`, `{kills}`, `{from}`, `{alpha}`, `{where}` and `\n`. `BotName` sets the name posts are made under.
- `/thrall admin webhook` shows where the URL came from and what is posted, `reload` re-reads `webhook.txt` without a restart, `test` sends a test post.
- A taming of an Alpha now posts only the Alpha message, not a tame post as well.
- An old `webhook.txt` that is only the URL keeps working with the standard posts.
- The azraelsmods.com page for Bait builds the whole file for you.

## New in 1.12.1

- Fix: a thrall (a dog, reported by Kats) died walking over its owner's spike traps. Spikes, barbed wire, blade traps and electric fence shocks no longer hurt thralls, and spikes no longer wear down or break when a thrall steps on them (`TrapsSpareThralls`, on by default). Set it to false to have traps hurt thralls again.

## New in 1.12.0

**Protection**
- When you die, the thralls with you stay at your backpack and fight anything that comes near for 120 s (`BackpackGuardSeconds`, `BackpackGuardRadius`).
- Under 30% HP, the thralls with you turn aggressive for 10 s and pull attackers off you (`BodyguardRush`, `BodyguardHpPct`, `BodyguardSeconds`, `BodyguardCooldownSeconds`).
- While you crouch, followers walk, start no fights and leave sleepers alone (`SneakFollow`). Thralls make no heat for the AI director (`QuietThralls`).

**Commands**
- `/t` works as a short `/thrall`. `/thrall alias <name> <command>` saves your own shortcut, and `/thrall last` repeats your last command.
- `/thrall scream <n>`: a tamed screamer calls wild zombies to it (60 m, every 10 min; `ScreamRadius`, `ScreamCooldownSeconds`).
- `/thrall pvp on|off`: your thralls fight players who turned it on too, never your party or allies. Off server-wide until an admin sets `PvpThralls=true`.
- `/thrall duel <player> <n>`, then `/thrall duel accept <n>` or `decline`: two thralls fight until one is at 10% health (`DuelSeconds`, `DuelLosePct`). Nobody dies.
- `/thrall secondchance <n>`: on permadeath servers (`ReviveSeconds=0`), 1 Feast Bait saves the thrall from its next death once (`SecondChanceFeast`, `SecondChanceSeconds`).
- `/thrall retire <n> yes`: a thrall of level 25 or more leaves for good and you get bait back: 2 Rich Bait, or from level 50 one Feast Bait per 50 levels, up to 5 (`RetireLevel`, `RetireRich`, `RetireFeastLevel`).
- `/thrall kennel <n|all>` and `/thrall goto <n|all> x y z`: walk to your nearest kennel, or to a spot, and stay there.
- `/thrall stats` and `/thrall stats server`: lifetime numbers (tamed, kills, deaths, bait fed).

**Levels and rewards**
- A thrall more than 10 levels below your best gets double XP per kill (`CatchUpXp`, `CatchUpGap`).
- You get 25% of the game XP of a thrall's kill within 30 m, and those kills count for quests and challenges (`OwnerXpSharePct`, `QuestKillCredit`, `OwnerCreditRange`).
- **Alphas:** the day after every horde night, one wild zombie or animal near a random online player becomes a named Alpha (+10 levels). Bait UI shows it with an Alpha tag. Only Feast Bait tames it, and it stays an Alpha on your roster (`AlphaEveryDays`, `AlphaLevelBonus`).

**New items and blocks**
- **Thrall Whistle** (5 brass + 1 forged iron): use it to bring every follower to you, like `/thrall here` (`Whistle`).
- **Bait Feeder** (20 scrap iron, 4 nails, 2 bait): put bait in it and it draws wild animals from 40 m and feeds the nearest one a bait every 30 s, so animals get tamed for you while you are away. They stay tethered next to it (`Feeders`, `FeederSeconds`, `FeederRadius`, `FeederTetherRadius`).
- **Thrall Kennel** (30 wood, 6 nails, 4 cloth): thralls tethered at a kennel heal an extra 5% every 5 s (`KennelRadius`, `KennelHealPct`).

**Admin**
- `/thrall config preset casual|default|hardcore` sets many settings at once.
- `/thrall config cap.<class> <n>`: the most of one creature a player may hold (`cap.animalBear 2`). `TamingResistPct` gives radiated, charged and infernal creatures a chance to break off a meal.
- `/thrall admin log [n]`: the last admin and settings changes (also in `AzraelBaitAudit.log`). `/thrall admin banword add|remove|list <word>` and `NameMaxLength` keep thrall names clean.
- `/thrall admin ui [player]` sends the player list and one player's thralls to the Bait UI admin window.
- `/thrall admin webhook [reload|test|on|off]`: what Bait posts to Discord and where, re-read `webhook.txt`, send a test post, or stop and start every post (1.13.0).

## Baby animals

Baby animals from other mods (such as CTK Animal Babies: fawns, cubs, pups, piglets, kittens) can be tamed like any other animal. /thrall list shows zombies and animals as separate lists. Bear cubs get the bait behaviour added in code, since that mod replaces their AI list.

## Which creatures can be tamed

Every zombie and every animal, including specials, dire wolves and bosses. To protect some, set `Exclude=className1,className2` in `AzraelBait.cfg` (or `/thrall config Exclude ...`).

Admins manage the list in game: `/thrall exclude list | add <className> | remove <className> | clear` (class names like `animalDireWolf`, `zombieScreamer`). It is saved per world and overrides `AzraelBait.cfg`.

## Stronger bait

- **Rich Bait** counts as 2 meals toward taming. Craft: 5 Zombie and Animal Bait + 1 raw meat + 1 honey. It eats for about 30 s.
- **Feast Bait** counts as 4 meals. Craft: 5 Rich Bait + 3 raw meat + 1 acid, at a campfire (the hardest to make). It eats for about 45 s.

Set the meal counts with `RichBaitMeals` and `FeastBaitMeals`. `giveself azraelBaitRich 10 true` and `giveself azraelBaitFeast 10 true` for testing.

## Protection and vehicles

- No player can hurt a thrall, not even its owner (`OwnerCanHurtThralls` and `OthersCanHurtThralls` allow it).
- Drones ignore thralls and treat them as allies.
- Tethers are blocked only inside another player's land claim. Your own claim and an ally's claim are fine.
- While you ride a vehicle your active, non-tethered thralls go inactive, and they are called back when you get off (`AutoStowInVehicle=false` turns it off).

**Spawn caps:** live thralls are not counted against `MaxSpawnedZombies` / `MaxSpawnedAnimals`, so tamed creatures do not shrink how many wild ones the server can spawn (`ThrallsCountTowardSpawnCap=true` counts them again).

**Stow variants (1.4.0):** `/thrall stow all` stows every thrall (tethered ones too), `/thrall stow active` only the ones following you, `/thrall stow tethered` only the tethered ones. `/thrall stow <n>` is one.

**Death reasons (1.4.0):** when a thrall dies you get a toast saying how ("killed by Zombie Lv3 (last hit 40, 2s ago)", "a fall", "a block (spikes)", "fire or heat"...), and the server log has a line `[Bait] thrall died: ...` with the position. If a thrall just vanishes with no death (despawned or its area unloaded) you are told that too.

**No digging (1.4.0):** thralls never break blocks while following you or going home to a tether; only entities, depending on their mode.

**Traps (1.4.0):** motion sensors (which set off dart traps and other powered traps) skip thralls the same way turrets do. Spikes and other damage blocks do not hurt drones (`DronesIgnoreSpikes`). Since 1.12.1, spikes, barbed wire, blade traps and electric fence shocks do not hurt thralls either (`TrapsSpareThralls`). Turrets and sensors also aim on every client, so the optional BaitUI mod stops that on screen too (the server sends it the thrall ids).

**Revive and heal costs (1.4.0):** pay with plain bait, Rich bait or Feast bait (they count as the meals they are worth). If you are short, the reply says how many the server sees in your toolbelt and bag.

**Client UI (1.3.0):** the optional BaitUI client mod gives players a roster window, name tags, a party list, fed tags and an admin window. The server sends it data only after the client says `/thrall hello` (hidden from chat), so players without it see nothing new.

**Grabbing (fixed in 1.4.0 for multiplayer):** picking up a thrall (a chicken, with an empty hand) leaves it in your inventory as the item and marks it inactive on your roster. Place the item down and it is that thrall again, tethered where you put it if it was tethered, otherwise following you. Or use `/thrall call <n>` (that takes the item back). Before, the roster respawned it and you ended up with a copy.

**Tame handoff (1.5.0):** a zombie tamed out of a POI sleeper volume is swapped for a fresh thrall at the same spot, so the red quest dot on the map goes away (it already counted as dead for the POI). Every new or called thrall is untargetable and unhurtable for `NewThrallGraceSeconds` (8) so it can walk back to you. Mode (aggressive/defensive/passive), stay and tether are stored with the thrall and survive stow, call, grab and revive.

**No harvesting (1.5.1):** a fallen thrall's body drops no loot bag and has nothing to butcher or search; it comes back from its record anyway.

**Animal feed rates (1.6.0):** each animal now needs its own number of meals instead of a flat 3: chicken and rabbit 1; snake, pig, stag, doe 2; boar, coyote 3; wolf, small bear, zombie dog, zombie vulture 4; mountain lion, zombie boar 5; bear, radiated vulture 6; dire wolf, zombie bear 8. Change them with `AnimalFeeds=animalBear:6,animalChicken:1` in `AzraelBait.cfg`; `AnimalFeedsToTame` is used for any animal not listed. Level bonuses and `MaxFeeds` still apply.

**Feed rates in game (1.6.1):** admins can read and change them with `/thrall config feeds` (lists them) and `/thrall config feeds.animalBear 6`. Changes are saved with the world in `AzraelBaitSettings.cfg`; only the rates you changed are written there, so later default changes still apply to the rest.

**Invulnerable mode (1.7.0):** `/thrall mode <n|all> invulnerable` - the thrall never attacks (like passive) and cannot be killed: all damage is cancelled and its health is kept full each tick, so bleeding, poison and fire don't hurt it either. Only despawn-type damage still applies. Mode is stored with the thrall like the others.

**1.7.1:** an invulnerable thrall is also untargetable: zombies and animals can't pick it as a target (anything already hunting it lets go, checked every second), on top of all damage being cancelled. Turrets, traps, motion sensors and drones already ignore thralls.

**1.7.2:** Heal and revive now find your bait on a dedicated server, with no client mod needed. The server cannot see a remote player's bag or toolbelt, only the saved copy their game sends, so it now reads that copy for the count and takes the bait with a game event that runs on your own game (new `Config/gameevents.xml`, and each bait item has a tag in `items.xml`). Damage that reaches a thrall through something another player owns (a turret, trap or explosive) is cancelled like a direct hit. Drones never bark at or attack a thrall.

**Kill credit (1.7.2):** a thrall that is out with you now also gets credit for the hostile creatures you kill within `OwnerKillShareRange` (30 blocks, 0 = off), so clearing a POI mostly yourself still levels your thralls (8 kills per level by default). Before, only kills the thrall landed itself counted.

**1.7.3:** Sends Bait UI who owns each thrall, so party members can see each other's thralls' HP bars (older Bait UI versions ignore it).

**1.7.4:** Finding out why thralls die with no recorded hit. Every thrall death now writes a `kill trace` line to the server log (health, damage type, active buffs, and which game method called Kill), and the killing blow's damage type now shows in the death text when no earlier hit was seen.

**1.7.5:** Zombies never start at level 0 any more: a wild zombie spawns at level 1 or higher, and a zombie thrall that was level 0 (it came from a one-in-three roll on the low game days) becomes level 1 when it next comes out. Animals and dogs are unchanged.

**1.7.6:** Bait UI is told which Bait version the server runs (a new last field in the first record it sends), so the UI can warn when the server is too old.

**1.7.7:** Three thrall fixes.
- Players on a dedicated server could kill anyone's thrall. A client's hit is worked out on that client and sent to the server as a finished result, which skipped the damage check, so it is now checked when it arrives. Thralls also carry a hidden ward buff (`azraelThrallWard`) that makes player hits do nothing on every screen, so the attacker no longer sees a thrall die that is alive on the server. The ward is only on while both `OwnerCanHurtThralls` and `OthersCanHurtThralls` are false. With `OwnerCanHurtThralls=true`, the owner can now hurt their own thrall even when `OthersCanHurtThralls` is false.
- Dead thralls could still be butchered. Harvesting a body happens on the client, so a fallen thrall's body is now removed half a second after it dies (it comes back from its record as before). `/thrall kill` bodies too.
- Thralls "randomly died" with no recorded hit. The game gives every zombie and zombie dog a lifetime and kills it when that runs out (a few game hours for a spawned one). Thralls no longer have one.

**1.7.8:** Tethered thralls no longer duplicate. When everyone leaves a daycare, the game drops the tethered creatures from the world but keeps them in the chunk it holds in memory, and puts them back when someone returns, while the roster brings back its own copy too. The game also wrote them into the save once the mod had let go of them. The mod now remembers every entity that has been a thrall (`AzraelBaitThrallIds.txt` in the save folder), never lets one be saved or restored, and removes any copy that still turns up (logged as `[Bait] removing a stale copy`). Copies saved by older versions are not known to it; kill those once by hand. (Before 1.7.7, zombie copies died on their own after a few game hours, which is why mostly animals seemed to duplicate.)

**1.7.9:** Thralls survive game updates, server moves and crashes. A thrall lives only in `AzraelBaitThralls.tsv` in the save folder (never in the world save), so when that file went missing, came back empty or got cut off by a server stopped mid-write, every thrall on the server was gone. Now the roster is written whole or not at all (the old one is kept as `.bak`), a copy is kept outside the save in `<UserDataFolder>/AzraelBait/<world>/<game>/` with a snapshot per day (last 14) and one each time the game version changes (`AzraelBaitThralls-before-<version>.tsv`), and a save whose roster is missing, empty or unreadable is filled from the `.bak` or that copy on start (logged as `[Bait] ... Restored N thralls from ...`). An unreadable roster is never written over. Turn this off with `RestoreRosterFromBackup=false` before wiping a world that keeps its world and game name, or delete that folder. Owners are remembered by all their ids (`AzraelBaitOwners.tsv`), so a player whose primary id changes (crossplay/EOS on or off) gets their thralls back on joining, and `/thrall admin give <from> <to>` hands an orphaned roster to a player. A thrall whose creature class no longer exists stays on the roster instead of failing to spawn every 10 seconds. Bait items are covered too: they vanish from every inventory if the server ever loads the save while this mod is missing or broken (a host update, a failed install, a lost `itemmappings.nim`), so the server now keeps a count of each player's plain, Rich and Feast bait (`AzraelBaitLedger.tsv`, also in the kept folder). A player who comes back holding none of a kind they logged out with gets it back, with a toast and a `[Bait] ... gave back` log line. Only a loss across an offline gap counts, only a kind that is down to zero, and not when the player comes back with an empty inventory (they died and the bait is in their backpack). Bait in player-placed chests is covered too: the server notes each chest's bait whenever it changes, and the first time a chest is seen after a start, a kind that went to zero is put back (logged as `[Bait] the <chest> at <pos> lost its bait ... put back`). A chest that is picked up or destroyed is forgotten. Turn all of this off with `RestoreLostBait=false`. Bait lost before 1.7.9 was installed can't be counted, so it can't come back this way. New `KatsSpecial` setting (on by default): every player may hold 27 thralls, whatever `MaxOwned` says. It shows in the Bait UI admin window as a setting to flip, since the window's +/- buttons step `MaxOwned` by 5 above 20 and can't land on 27. Per-player limits from `/thrall admin limit` still win.

**1.8.0:** Per-thrall auto-revive: `/thrall autorevive <n|all> [on|off]`, or the Auto tick box on each row of the Bait UI roster (Bait UI 1.6.6). A downed thrall with it on comes straight back for `AutoReviveCost` (3) plain Zombie and Animal Bait from its owner's inventory; Rich and Feast bait are never used. Stored with the thrall in the roster file (older versions just ignore the new column). With `ReviveSeconds=0` (permadeath) a thrall with auto-revive on and the bait in the owner's inventory still comes back; without the bait it is gone as before.

**1.9.0:** Quality of life.
- **Names work as numbers:** anywhere a command takes a thrall number, its nickname works too (`/thrall call rex`, `/thrall autorevive rex`). Exact name first (any case), then the one name that starts with what you typed.
- **`/thrall here [n|name|all]`** brings thralls that are out with you to your side (stuck in terrain, left on a roof). Once every 30 s (`HereCooldownSeconds`); not from a vehicle.
- **Teams:** `/thrall team save <team> <numbers|names|active>`, `/thrall team call <team>` (everything following you that is not in the team is stowed, the team comes out up to your active limit; tethered ones stay put), `/thrall team list`, `/thrall team delete <team>`. Up to 8 per player (`MaxTeams`), kept in `AzraelBaitTeams.tsv` (and the kept copy folder).
- **Auto-heal:** `/thrall autoheal <n|all> [on|off]`. Below 30% HP (`AutoHealBelowPct`) the thrall is healed by `HealPct` for `HealBaitCost` plain bait from your inventory, at most once every 20 s per thrall (`AutoHealCooldownSeconds`). `AutoHeal=false` turns the command off.
- **Low bait warning:** with auto-revive or auto-heal on for any thrall, you get one toast when your plain bait drops below one use (`LowBaitWarning`).
- **`/thrall where [n|name]`:** distance and compass direction to each thrall that is out, or to its tether.
- **`/thrall move <n> <new number|top|bottom|up|down>`:** reorder your roster (`top` pins it to number 1).
- **`/thrall deaths`:** the last 10 deaths with what killed them (kept while the server runs).
- **Uneaten bait comes back:** a thrown bait that stops calling without being eaten goes back to the thrower's inventory (`ReturnUneatenBait`). Half-eaten counts as uneaten, since a meal only counts when the bait is used up.
- **Lure Bait** (new item): 3 from 1 rotting flesh. Pulls zombies (not animals) within 40 blocks for about 45 s, and does nothing toward taming. For clearing a doorway or getting away.
- Bait stacks to 100 and weighs 1 (was 50 and 2).
- Bait UI gets your bait counts, teams, the auto-heal flag and a kill feed (new trailing fields and `TM|`/`K|` records; older Bait UI ignores them).


**1.10.0:** Roles. Bait UI 1.8.0 adds a thrall page with buttons for all of this.
- **Perks:** a perk slot opens at levels 10, 25 and 50 (`PerkLevel1/2/3`). `/thrall perk <n>` shows them, `/thrall perk <n> tough|hit|regen|taunt` fills the next slot. Tough: takes 25% less damage (`PerkToughPct`). Hit: deals 25% more to creatures (`PerkHitPct`). Regen: regen x3, even while fighting (`PerkRegenMult`). Taunt: pulls every zombie near it off you, animals can taunt too, and the radius is 50% wider. The same perk can be taken twice. `/thrall perk <n> reset` clears them for 1 Feast Bait (`PerkResetFeast`, 0 = free).
- **Guard posts:** `/thrall guard <n|all> [radius]` tethers it where you stand, and it goes after anything hostile that comes into the circle (it lets go of anything that runs well outside it). A defensive guard defends its whole circle; a passive or invulnerable one never fights. While you are more than 30 m away you get a toast when it fights, at most once a minute per thrall (`GuardAlertSeconds`).
- **Patrol routes:** `/thrall patrol <n|all> add` adds the spot you stand on (up to 8, `PatrolMaxPoints`), `start` (2 points or more), `stop`, `clear`, `list`. A patrolling thrall walks the route, pauses at each point, guards the route like a guard post, and stays out while you are away like a tethered one.
- **Blood moon mode:** `/thrall bloodmoon off|call|fight|both`, each player for themselves (off by default, kept in `AzraelBaitPlayers.tsv`). Call: on horde night your tethered thralls (not guards or patrols) come to you, and go back to their daycare at dawn. Fight: thralls out with you switch from defensive or passive to aggressive for the night. What was changed is saved with each thrall, so a restart mid-horde still puts it back. `BloodMoonMode=false` turns the command off.
- **Leaderboard:** `/thrall top` lists the server's top 10 thralls by level, `/thrall top kills` by kills, with owners.
- **Scout:** `/thrall scout <n>` sends a thrall that follows you 30 m ahead the way you look (`ScoutDistance`). It doesn't stop to fight. When it gets there (or after 20 s) you get a toast with how many hostiles are within 40 m of it (`ScoutRange`), how many are asleep, and the closest one's type, level, distance and direction from you. Then it comes back. Once every 30 s (`ScoutCooldownSeconds`).
- **Evolution:** `/thrall evolve <n>` turns a zombie thrall of level 50 or more (`EvolveLevel`, 0 = off) into its next stronger version (walker to feral, feral to radiated, radiated to charged where that exists) for 3 Feast Bait (`EvolveFeastCost`). It keeps its level, name, perks and kills.
- **Admin tools:** `/thrall admin heal|revive|tp <player> <n|all>` heals a player's thralls to full, revives downed ones, or brings the ones that follow them to their side (the player needs to be online for tp). The player gets a toast.
- **Discord:** rare tames (radiated, charged, infernal, bosses), every 50th level (`WebhookLevelStep`) and evolutions are posted to Discord. Put the webhook URL in `webhook.txt` in this mod's folder (see `webhook.example.txt`). Without it, Bait uses the `Webhook=` line of Blood Moon Sound's `discord.txt`. `WebhookEvents=false` turns it off. Since 1.13.0 `webhook.txt` also picks which posts are sent and how they read (see New in 1.13.0).
- `/thrall list` shows guards, patrols and perks. Each thrall now also remembers its deaths and when it was tamed (thralls tamed before 1.10.0 have no date).
- For Bait UI: the taming helper record (`L|`), perks, guard, patrol, deaths, tame date, perk slots, evolution target and tether position on `T|`, and your blood moon mode on `S|`. `TamingHelper=false` stops the taming helper.

**1.11.0:** Stronger animal thralls. Wild animals never got the starting level wild zombies get (game day / 5, plus 5 per tier), so a tamed animal started at level 0 and fell further behind every day. Animals can't evolve either.
- **Day level:** an animal thrall is brought up to the level a wild walker of today starts at (zombie dog, zombie bear, zombie boar and vultures count as feral, +5) every time it comes into the world, and keeps any higher level it earned. On day 60 that is level 12 (level 17 for zombie animals). Wild animals are unchanged. `AnimalDayLevels=false` turns it off (it also needs `ZombieLevels`).
- **Animal bonus:** animal thralls deal 50% more damage (`AnimalDamagePct`) and take a third less (damage divided by 1.5, `AnimalToughPct`), on top of their level and perks. Set either to 0 to turn it off; admins can change all three in game with `/thrall config` or in Bait UI's admin window.
- Server only; Bait UI needs no update.
