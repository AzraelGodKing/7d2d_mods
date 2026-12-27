using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

// Harmony patches that make thralls behave and levels count. All server side.
[HarmonyPatch(typeof(EAIApproachDistraction), "Update")]
public static class ThrallFeedPatch
{
    static void Postfix(EAIApproachDistraction __instance)
    {
        try { Thralls.OnBaitUpdate(Traverse.Create(__instance).Field("theEntity").GetValue<EntityAlive>()); } catch { }
    }
}

// Zombie vs zombie damage is blocked by the Zombie flag; lift it for the length of one hit that involves a thrall.
// Also scales damage by level: leveled attackers hit harder, leveled victims take less.
[HarmonyPatch]
public static class ThrallDamagePatch
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (Type t in new[] { typeof(EntityAlive), typeof(EntityEnemy), typeof(EntityZombie) })
        {
            var m = AccessTools.DeclaredMethod(t, "DamageEntity", new[] { typeof(DamageSource), typeof(int), typeof(bool), typeof(float) });
            if (m != null) yield return m;
        }
    }

    static bool Prefix(EntityAlive __instance, DamageSource _damageSource, ref int _strength, ref int __result, ref object __state)
    {
        __state = null;
        try { return PrefixInner(__instance, _damageSource, ref _strength, ref __result, ref __state); }
        catch (Exception e) { Log.Warning("[Bait] damage patch: " + e); return true; }
    }

    static bool PrefixInner(EntityAlive __instance, DamageSource _damageSource, ref int _strength, ref int __result, ref object __state)
    {
        __state = null;
        if (!Thralls.IsServer) return true;
        var world = __instance.world;
        var attacker = world != null ? world.GetEntity(_damageSource.getEntityId()) as EntityAlive : null;
        bool victimThrall = Thralls.IsThrall(__instance.entityId);
        bool attackerThrall = attacker != null && Thralls.IsThrall(attacker.entityId);

        // invulnerable mode: nothing hurts it (despawn and other suicide-type damage still go through)
        LiveThrall invl;
        if (victimThrall && Thralls.Live.TryGetValue(__instance.entityId, out invl) && invl.Mode == 3 && _damageSource.damageType != EnumDamageTypes.Suicide) { __result = -1; return false; }

        // a thrall that was just tamed or called is untouchable for a few seconds
        if (victimThrall && Thralls.InGrace(__instance.entityId) && _damageSource.damageType != EnumDamageTypes.Suicide) { __result = -1; return false; }

        // traps and damage blocks (spikes, barbed wire, blade traps, electric fence shocks) leave thralls alone
        if (victimThrall && BaitConfig.TrapsSpareThralls && IsTrapHit(_damageSource)) { __result = -1; return false; }

        // damage over time (bleeding, burning, poison) has no attacker: it comes from a buff. The buff remembers who put
        // it on, so a bleed started by someone who may not hurt the thrall (its owner, another player, another thrall,
        // a trap) does no damage either. Buffs like that are mostly refused up front (ThrallHarmfulBuffPatch); this
        // catches any that were already on.
        if (victimThrall && attacker == null && _damageSource.BuffClass != null && _damageSource.damageType != EnumDamageTypes.Suicide)
        {
            if (BaitConfig.ThrallsImmuneToDebuffs && ThrallHarmfulBuffPatch.IsDebuff(__instance, _damageSource.BuffClass, -1)) { __result = -1; return false; }
            BuffValue bv = null;
            try { bv = __instance.Buffs != null ? __instance.Buffs.GetBuff(_damageSource.BuffClass.Name) : null; } catch { }
            if (bv != null && !ThrallHarmfulBuffPatch.MayHarm(__instance, _damageSource.BuffClass, bv.InstigatorId, bv.InstigatorPos)) { __result = -1; return false; }
        }

        // a thrall never hurts a player or another thrall (except a PvP foe, and the other thrall in a duel)
        if (attackerThrall && __instance is EntityPlayer && !Thralls.ThrallMayHitPlayer(attacker.entityId, (EntityPlayer)__instance)) { __result = -1; return false; }
        bool duel = attackerThrall && victimThrall && Thralls.InDuel(attacker.entityId, __instance.entityId);
        if (attackerThrall && victimThrall && !duel) { __result = -1; return false; }
        // players: the owner only with OwnerCanHurtThralls, anyone else only with OthersCanHurtThralls
        EntityPlayer actor = attacker as EntityPlayer ?? (world != null ? (world.GetEntity(_damageSource.ownerEntityId) as EntityPlayer ?? world.GetEntity(_damageSource.CreatorEntityId) as EntityPlayer) : null);
        if (victimThrall && actor != null && !Thralls.PlayerMayHurt(__instance.entityId, actor.entityId) && _damageSource.damageType != EnumDamageTypes.Suicide)
        { __result = -1; return false; }

        // levels
        if (_damageSource.damageType != EnumDamageTypes.Suicide && _strength > 0)
        {
            int la = attacker != null && attacker != __instance ? Thralls.LevelOf(attacker.entityId) : 0;
            int lv = Thralls.LevelOf(__instance.entityId);
            if (la > 0 && !(__instance is EntityPlayer && attackerThrall))
                _strength = (int)(_strength * (1f + BaitConfig.LevelDamagePct * la / 100f) + 0.5f);
            if (lv > 0)
                _strength = Math.Max(1, (int)(_strength / (1f + BaitConfig.LevelToughPct * lv / 100f) + 0.5f));
            // perks: hit (more damage dealt to creatures) and tough (less taken)
            int ph = attackerThrall ? Thralls.PerkCount(attacker.entityId, 'H') : 0;
            if (ph > 0 && !(__instance is EntityPlayer)) _strength = (int)(_strength * (1f + BaitConfig.PerkHitPct * ph / 100f) + 0.5f);
            int pt = victimThrall ? Thralls.PerkCount(__instance.entityId, 'T') : 0;
            if (pt > 0) _strength = Math.Max(1, (int)(_strength / (1f + BaitConfig.PerkToughPct * pt / 100f) + 0.5f));
            // animal thralls can't evolve, so they get a flat bonus on top of their level
            if (attackerThrall && !(__instance is EntityPlayer) && BaitConfig.AnimalDamagePct > 0f && IsAnimal(attacker))
                _strength = (int)(_strength * (1f + BaitConfig.AnimalDamagePct / 100f) + 0.5f);
            if (victimThrall && BaitConfig.AnimalToughPct > 0f && IsAnimal(__instance))
                _strength = Math.Max(1, (int)(_strength / (1f + BaitConfig.AnimalToughPct / 100f) + 0.5f));
        }

        // bleeding never lands the killing blow on a thrall (BleedCanKillThralls): it stops at 1 HP
        if (victimThrall && !BaitConfig.BleedCanKillThralls && _damageSource.damageType == EnumDamageTypes.BloodLoss && _strength > 0)
        {
            int hp = __instance.Health;
            if (hp <= 1) { __result = -1; return false; }
            if (_strength >= hp) _strength = hp - 1;
        }

        if (!Thralls.Batch5Damage(__instance, attacker, victimThrall, attackerThrall, ref _strength)) { __result = -1; return false; }
        if (duel) Thralls.DuelHit(attacker, __instance, ref _strength);
        if (victimThrall) Thralls.NoteHit(__instance, _damageSource, attacker, _strength);
        if (attackerThrall && !victimThrall) Thralls.NoteThrallHit(__instance, attacker, _strength);

        if (Thralls.Live.Count > 0 && (attackerThrall || victimThrall) && attacker != null && (attacker.entityFlags & EntityFlags.Zombie) != 0)
        {
            __state = attacker;
            attacker.entityFlags &= ~EntityFlags.Zombie;
        }
        return true;
    }

    // A hit made by a block: damage blocks and blade traps name the block as the attacking item, and electric fences
    // hurt through the shocked buff. Spikes and barbed wire are also stopped earlier, in DroneSpikePatch.
    public static bool IsTrapHit(DamageSource ds)
    {
        if (ds == null) return false;
        var ic = ds.AttackingItem != null && !ds.AttackingItem.IsEmpty() ? ds.AttackingItem.ItemClass : null;
        if (ic != null && ic.IsBlock()) return true;
        return ds.BuffClass != null && ds.BuffClass.Name == "buffShocked";
    }

    static bool IsAnimal(EntityAlive e)
    {
        var ec = e.EntityClass;
        return ec != null && ec.entityClassName != null && ec.entityClassName.StartsWith("animal", StringComparison.OrdinalIgnoreCase);
    }

    static void Finalizer(object __state)
    {
        var a = __state as EntityAlive;
        if (a != null) a.entityFlags |= EntityFlags.Zombie;
    }
}

// A client's hit never reaches DamageEntity on the server: the client works the hit out on its own copy of the
// thrall and sends the result, which the server applies straight through ProcessDamageResponse. So the player rules
// above have to be checked here as well, or any player on a dedicated server can kill anyone's thrall.
[HarmonyPatch(typeof(NetPackageDamageEntity), nameof(NetPackageDamageEntity.ProcessPackage))]
public static class ThrallRemoteHitPatch
{
    static bool Prefix(NetPackageDamageEntity __instance, World _world)
    {
        try
        {
            if (_world == null || !Thralls.IsServer || Thralls.Live.Count == 0) return true;
            int victimId = __instance.entityId;
            if (!Thralls.IsThrall(victimId) || __instance.damageTyp == EnumDamageTypes.Suicide) return true;
            var victim = _world.GetEntity(victimId) as EntityAlive;
            if (victim == null) return true;
            var actor = _world.GetEntity(__instance.attackerEntityId) as EntityPlayer;
            bool blocked = Thralls.InGrace(victimId) || (actor != null && !Thralls.PlayerMayHurt(victimId, actor.entityId));
            if (!blocked) return true;
            // the attacker's copy already took the hit; send the real health back so its screen agrees
            if (actor != null)
                SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
                    NetPackageManager.GetPackage<NetPackageEntityStatChanged>().Setup(victim, actor.entityId, NetPackageEntityStatChanged.EnumStat.Health),
                    false, actor.entityId);
            return false;
        }
        catch (Exception e) { Log.Warning("[Bait] remote hit patch: " + e); return true; }
    }
}

// A zombie's melee hit on a player who is on a remote client never reaches DamageEntity on the server: the server
// sends it to that player's client (NetPackageRangeCheckDamageEntity), which checks the range and applies the damage
// itself. So the "a thrall never hurts a player" rule in ThrallDamagePatch has to be checked here as well, or a
// thrall swinging at a zombie next to its owner hurts the owner on a dedicated server.
[HarmonyPatch(typeof(EntityPlayer), nameof(EntityPlayer.ServerNetSendRangeCheckedDamage))]
public static class ThrallRangeCheckedHitPatch
{
    static bool Prefix(EntityPlayer __instance, DamageSourceEntity _damageSource)
    {
        try
        {
            if (!Thralls.IsServer || Thralls.Live.Count == 0 || _damageSource == null) return true;
            int attackerId = _damageSource.getEntityId();
            if (!Thralls.IsThrall(attackerId)) return true;
            return Thralls.ThrallMayHitPlayer(attackerId, __instance);
        }
        catch (Exception e) { Log.Warning("[Bait] range-checked hit patch: " + e); return true; }
    }
}

// Harmful buffs (the ones that do damage: bleeding, burning, poison, infection) only go on a thrall when whoever put
// them on is allowed to hurt it. A weapon's bleed is added as its own step after the hit, so the hit being blocked
// (owner, other players, another thrall, a trap) did not stop the bleed, and the bleed alone could kill the thrall.
// A client's hit adds the buff on its own copy and sends it here, which also goes through AddBuff.
// V3.5 added a last string parameter (_instigatorItemName) to both AddBuff overloads, so the target is found at
// runtime (the AddBuff that takes a Vector3i position) and the same build patches V3.4 and V3.5.
[HarmonyPatch]
public static class ThrallHarmfulBuffPatch
{
    static MethodBase TargetMethod() => BuffCompat.PositionOverload();

    static bool Prefix(EntityBuffs __instance, string _name, Vector3i _instigatorPos, int _instigatorId, bool _fromElectrical, ref EntityBuffs.BuffStatus __result)
    {
        try
        {
            if (!Thralls.IsServer || Thralls.Live.Count == 0) return true;
            var e = __instance.parent;
            if (e == null) return true;
            // a player never gets a buff from a thrall that may not hit them (any path: hits, auras, explosions)
            var pl = e as EntityPlayer;
            if (pl != null)
            {
                if (_fromElectrical || !Thralls.IsThrall(_instigatorId) || Thralls.ThrallMayHitPlayer(_instigatorId, pl)) return true;
                var pb = BuffManager.GetBuff(_name);
                if (pb == null || (pb.Name != null && pb.Name.StartsWith("azrael", StringComparison.OrdinalIgnoreCase))) return true;
                __result = EntityBuffs.BuffStatus.FailedFriendlyFire;
                return false;
            }
            if (!Thralls.IsThrall(e.entityId)) return true;
            var bc = BuffManager.GetBuff(_name);
            if (bc == null) return true;
            if (BaitConfig.ThrallsStripAuras && IsAura(bc)) { __result = EntityBuffs.BuffStatus.FailedImmune; return false; }
            if (BaitConfig.ThrallsQuietSounds && IsSoundLoop(bc)) { __result = EntityBuffs.BuffStatus.FailedImmune; return false; }
            int instigator = _fromElectrical ? -1 : _instigatorId;   // electrical buffs carry the block's id here instead
            if (BaitConfig.ThrallsImmuneToDebuffs && IsDebuff(e, bc, _fromElectrical ? -2 : instigator))
            {
                if (BaitConfig.Debug) Log.Out("[Bait] refused " + _name + " on thrall #" + e.entityId);
                __result = EntityBuffs.BuffStatus.FailedImmune;
                return false;
            }
            if (MayHarm(e, bc, instigator, _instigatorPos) && !(_fromElectrical && BaitConfig.TrapsSpareThralls && bc.DamageType != EnumDamageTypes.None))
                return true;
            __result = EntityBuffs.BuffStatus.FailedFriendlyFire;
            return false;
        }
        catch (Exception ex) { Log.Warning("[Bait] buff patch: " + ex); return true; }
    }

    // A negative status effect, for ThrallsImmuneToDebuffs: it does damage, its name has one of DebuffWords, or another
    // creature, player or block put it on (that is how hits add stun, broken limbs, slows and so on). The creature's own
    // buffs (boss auras, infernal looks, AI states) are kept unless their name marks them, and so are Bait's own.
    // instigatorId: -1 none, -2 a block (electric), otherwise an entity id.
    public static bool IsDebuff(EntityAlive thrall, BuffClass bc, int instigatorId)
    {
        if (bc == null || bc.Name == null) return false;
        string n = bc.Name;
        if (n.StartsWith("azrael", StringComparison.OrdinalIgnoreCase) || BaitConfig.DebuffAllow.Contains(n)) return false;
        if (bc.DamageType != EnumDamageTypes.None && bc.DamageType != EnumDamageTypes.Suicide) return true;
        string low = n.ToLowerInvariant();
        foreach (string w in BaitConfig.DebuffWords) if (w.Length > 0 && low.Contains(w)) return true;
        if (instigatorId == -2) return true;
        return instigatorId >= 0 && thrall != null && instigatorId != thrall.entityId;
    }

    // Strips negative effects a thrall already has (one it was tamed with, or one added before this check existed).
    public static void StripDebuffs(EntityAlive e)
    {
        if (!BaitConfig.ThrallsImmuneToDebuffs || e == null || e.Buffs == null || e.Buffs.ActiveBuffs == null) return;
        List<string> drop = null;
        foreach (var bv in e.Buffs.ActiveBuffs)
        {
            if (bv == null || bv.BuffClass == null || bv.Remove) continue;
            if (IsDebuff(e, bv.BuffClass, bv.InstigatorId)) (drop ?? (drop = new List<string>())).Add(bv.BuffClass.Name);
        }
        if (drop == null) return;
        foreach (string n in drop) e.Buffs.RemoveBuff(n);
        // cvars the removed buffs left behind (bleed counters and so on) are cleaned up by the buffs' own onSelfBuffRemove
    }

    // Auras (ThrallsStripAuras): a creature's own buff that puts other buffs on everything around it. PROJECT Z's elite
    // radiated zombies carry BuffAcRadEliteZombieAOEself, which gives every player within 10 m active radiation each
    // second, and bosses have similar ones. A thrall keeps none of them. Blocking the aura on the server isn't enough:
    // buffs also tick on each player's own copy of the creature, so the aura lands on that player on their own PC.
    // Taking the buff off the thrall (synced to every client) is the only fix that needs no client mod.
    static readonly Dictionary<string, bool> auraCache = new Dictionary<string, bool>();
    public static bool IsAura(BuffClass bc)
    {
        if (bc == null || bc.Name == null) return false;
        bool r;
        if (auraCache.TryGetValue(bc.Name, out r)) return r;
        r = false;
        try
        {
            if (!bc.Name.StartsWith("azrael", StringComparison.OrdinalIgnoreCase) && bc.Effects != null && bc.Effects.EffectGroups != null)
                foreach (var g in bc.Effects.EffectGroups)
                {
                    if (g == null || g.TriggeredEffects == null) continue;
                    foreach (var list in g.TriggeredEffects.Values)
                    {
                        if (list == null) continue;
                        foreach (var act in list)
                        {
                            var t = act as MinEventActionTargetedBase;
                            if (t == null) continue;
                            var tt = t.targetType;
                            if (tt == MinEventActionTargetedBase.TargetTypes.selfAOE || tt == MinEventActionTargetedBase.TargetTypes.otherAOE
                                || tt == MinEventActionTargetedBase.TargetTypes.positionAOE || tt == MinEventActionTargetedBase.TargetTypes.selfOtherPlayers)
                            { r = true; break; }
                        }
                        if (r) break;
                    }
                    if (r) break;
                }
        }
        catch (Exception ex) { Log.Warning("[Bait] aura check " + bc.Name + ": " + ex.Message); }
        auraCache[bc.Name] = r;
        return r;
    }

    // Sound loops (ThrallsQuietSounds): a creature's own buff that does nothing but play a sound over and over. PROJECT Z's
    // Bitch mini-boss carries buffBitchScream, which screams every 8 seconds for as long as she lives. Like auras, the buff
    // also ticks on each player's copy of the creature, so it has to come off the thrall itself. Only buffs whose every
    // effect is PlaySound and that play it on a timer (onSelfBuffUpdate) count: one-off sounds and real buffs that also
    // play a sound are kept.
    static readonly Dictionary<string, bool> soundLoopCache = new Dictionary<string, bool>();
    public static bool IsSoundLoop(BuffClass bc)
    {
        if (bc == null || bc.Name == null) return false;
        bool r;
        if (soundLoopCache.TryGetValue(bc.Name, out r)) return r;
        r = false;
        try
        {
            if (!bc.Name.StartsWith("azrael", StringComparison.OrdinalIgnoreCase) && bc.Effects != null && bc.Effects.EffectGroups != null)
            {
                bool any = false, onTimer = false, onlySound = true;
                foreach (var g in bc.Effects.EffectGroups)
                {
                    if (g == null) continue;
                    if (g.PassiveEffects != null && g.PassiveEffects.Count > 0) { onlySound = false; break; }
                    if (g.TriggeredEffects == null) continue;
                    foreach (var kv in g.TriggeredEffects)
                    {
                        if (kv.Value == null) continue;
                        foreach (var act in kv.Value)
                        {
                            if (act == null) continue;
                            if (!(act is MinEventActionPlaySound)) { onlySound = false; break; }
                            any = true;
                            if (kv.Key == MinEventTypes.onSelfBuffUpdate) onTimer = true;
                        }
                        if (!onlySound) break;
                    }
                    if (!onlySound) break;
                }
                r = any && onlySound && onTimer;
            }
        }
        catch (Exception ex) { Log.Warning("[Bait] sound check " + bc.Name + ": " + ex.Message); }
        soundLoopCache[bc.Name] = r;
        return r;
    }

    public static void StripAuras(EntityAlive e)
    {
        bool auras = BaitConfig.ThrallsStripAuras, sounds = BaitConfig.ThrallsQuietSounds;
        if (!(auras || sounds) || e == null || e.Buffs == null || e.Buffs.ActiveBuffs == null) return;
        List<string> drop = null;
        foreach (var bv in e.Buffs.ActiveBuffs)
            if (bv != null && bv.BuffClass != null && !bv.Remove && ((auras && IsAura(bv.BuffClass)) || (sounds && IsSoundLoop(bv.BuffClass))))
                (drop ?? (drop = new List<string>())).Add(bv.BuffClass.Name);
        if (drop == null) return;
        foreach (string n in drop) { e.Buffs.RemoveBuff(n); if (BaitConfig.Debug) Log.Out("[Bait] took " + n + " off thrall #" + e.entityId); }
    }

    public static bool IsBleed(BuffClass bc)
    {
        if (bc == null) return false;
        if (bc.DamageType == EnumDamageTypes.BloodLoss) return true;
        return bc.Name != null && bc.Name.StartsWith("buffInjuryBleeding", StringComparison.OrdinalIgnoreCase) && !bc.Name.EndsWith("Cooldown", StringComparison.OrdinalIgnoreCase);
    }

    // May this buff, put on by instigatorId (or a block at instigatorPos), hurt the thrall?
    public static bool MayHarm(EntityAlive thrall, BuffClass bc, int instigatorId, Vector3i instigatorPos)
    {
        bool bleed = IsBleed(bc);
        if (bc.DamageType == EnumDamageTypes.None && !bleed) return true;   // not a harmful buff
        if (bc.DamageType == EnumDamageTypes.Suicide) return true;
        if (bleed && BaitConfig.ThrallsImmuneToBleed) return false;
        int id = thrall.entityId;
        LiveThrall lt;
        if (Thralls.Live.TryGetValue(id, out lt) && lt.Mode == 3) return false;   // invulnerable
        if (Thralls.InGrace(id)) return false;
        if (instigatorId == id) return true;
        if (instigatorId == -1)
            return !(BaitConfig.TrapsSpareThralls && instigatorPos != Vector3i.zero);   // a trap or other block
        var world = thrall.world;
        var src = world != null ? world.GetEntity(instigatorId) as EntityAlive : null;
        if (src == null) return true;
        if (src is EntityPlayer) return Thralls.PlayerMayHurt(id, src.entityId);
        if (Thralls.IsThrall(src.entityId)) return Thralls.InDuel(src.entityId, id);
        return true;   // a wild zombie or animal: a fair fight
    }
}

// The first check in a melee or ranged hit (ItemActionAttack.Hit) is victim.CanDamageEntity(attacker). Saying no there
// stops the whole hit: no damage, and no on-hit effects. Those effects (broken or sprained limbs, stun, bleeding,
// PROJECT Z injuries) run on the attacker as "onSelfAttackedOther" BEFORE the hit is sent to a remote player's game, so
// dropping the hit later (ThrallRangeCheckedHitPatch) still let a thrall break its owner's arm and leg.
[HarmonyPatch(typeof(Entity), nameof(Entity.CanDamageEntity))]
public static class ThrallCanDamagePatch
{
    static void Postfix(Entity __instance, int _sourceEntityId, ref bool __result)
    {
        try
        {
            if (!__result || !Thralls.IsServer || Thralls.Live.Count == 0 || __instance == null || !Thralls.IsThrall(_sourceEntityId)) return;
            var p = __instance as EntityPlayer;
            if (p != null) { if (!Thralls.ThrallMayHitPlayer(_sourceEntityId, p)) __result = false; return; }
            if (Thralls.IsThrall(__instance.entityId) && !Thralls.InDuel(_sourceEntityId, __instance.entityId)) __result = false;
        }
        catch { }
    }
}

// Thralls must not pick players or each other as targets, and taunted wild zombies stay off players while taunted.
[HarmonyPatch(typeof(EntityAlive), "SetAttackTarget")]
public static class ThrallTargetPatch
{
    static bool Prefix(EntityAlive __instance, EntityAlive _attackTarget)
    {
        try { return Inner(__instance, _attackTarget); } catch (Exception e) { Log.Warning("[Bait] target patch: " + e); return true; }
    }

    static bool Inner(EntityAlive __instance, EntityAlive _attackTarget)
    {
        if (_attackTarget == null || !Thralls.IsServer) return true;
        if (Thralls.InGrace(_attackTarget.entityId) && !Thralls.Live.ContainsKey(__instance.entityId)) return false;
        LiveThrall lt;
        if (Thralls.Live.TryGetValue(__instance.entityId, out lt))
        {
            if (_attackTarget is EntityPlayer) return lt.Mode < 2 && Thralls.ThrallMayHitPlayer(__instance.entityId, (EntityPlayer)_attackTarget);
            if (Thralls.IsThrall(_attackTarget.entityId)) return Thralls.InDuel(__instance.entityId, _attackTarget.entityId);
            if (lt.Mode >= 2) return false;
            if (Thralls.Retreating(__instance.entityId) || Thralls.LeashBlocks(lt, _attackTarget)) return false;
            if (Thralls.SneakBlocks(__instance, lt, _attackTarget)) return false;
            if (lt.Mode == 1 && !Thralls.DefendOk(__instance, lt, _attackTarget) && !Thralls.AssistTarget(__instance.entityId, _attackTarget.entityId)) return false;
            return true;
        }
        float until;
        if (_attackTarget is EntityPlayer && Thralls.TauntedUntil.TryGetValue(__instance.entityId, out until) && UnityEngine.Time.time < until)
            return false;
        return true;
    }
}

// Aggressive (and defensive) thralls finding their own targets. The game's nearest-target search only looks at the single
// closest creature of each class and gives up if that one doesn't qualify. For a thrall that closest "enemy" is nearly
// always a fellow thrall walking next to it, which the target patch above then refuses, so a group of thralls never
// picked a fight on its own and only hit back when hurt. For thralls the search skips other thralls, players, baited
// creatures and anything the mode rules refuse, and takes the closest one left that it can see.
[HarmonyPatch(typeof(EAISetNearestEntityAsTarget), nameof(EAISetNearestEntityAsTarget.FindTarget))]
public static class ThrallFindTargetPatch
{
    static readonly System.Type[] Classes = { typeof(EntityEnemy), typeof(EntityEnemyAnimal), typeof(EntityBandit) };
    static readonly List<Entity> found = new List<Entity>();

    static bool Prefix(EAISetNearestEntityAsTarget __instance)
    {
        try
        {
            var self = __instance.theEntity;
            LiveThrall lt;
            if (self == null || !Thralls.IsServer || Thralls.Live.Count == 0 || !Thralls.Live.TryGetValue(self.entityId, out lt)) return true;
            __instance.closeTargetDist = float.MaxValue;
            __instance.closeTargetEntity = null;
            if (lt.Mode >= 2 || self.IsSleeping || Thralls.Retreating(self.entityId)) return false;
            float range = self.GetSeeDistance();
            EntityAlive best = null; float bestDist = float.MaxValue;
            foreach (var ty in Classes)
            {
                found.Clear();
                self.world.GetEntitiesInBounds(ty, BoundsUtils.ExpandBounds(self.boundingBox, range, 4f, range), found);
                foreach (Entity en in found)
                {
                    var e = en as EntityAlive;
                    if (e == null || e is EntityDrone || e is EntityPlayer || Thralls.IsThrall(e.entityId)) continue;
                    float d = self.GetDistance(e);
                    if (d >= bestDist || d > range) continue;
                    if (BaitCheck.ActiveBait(e) != null || Thralls.InGrace(e.entityId)) continue;
                    if (Thralls.SneakBlocks(self, lt, e) || Thralls.LeashBlocks(lt, e)) continue;
                    if (lt.Mode == 1 && !Thralls.DefendOk(self, lt, e)) continue;
                    if (!__instance.check(e)) continue;
                    best = e; bestDist = d;
                }
            }
            found.Clear();
            if (best != null) { __instance.closeTargetEntity = best; __instance.closeTargetDist = bestDist; __instance.lastSeenPos = best.position; }
            return false;
        }
        catch (Exception ex) { Log.Warning("[Bait] thrall target search: " + ex.Message); found.Clear(); return true; }
    }
}

// Live thralls come from the roster, never from the world save. Nor does anything that used to be a thrall (see Thralls.NeverSave).
[HarmonyPatch(typeof(EntityEnemy), "IsSavedToFile")]
public static class ThrallNoSave
{
    static void Postfix(EntityEnemy __instance, ref bool __result)
    {
        if (__result && Thralls.NeverSave(__instance.entityId)) __result = false;
    }
}

[HarmonyPatch(typeof(Entity), "IsSavedToFile")]
public static class ThrallNoSaveAnimal
{
    static void Postfix(Entity __instance, ref bool __result)
    {
        if (__result && Thralls.NeverSave(__instance.entityId)) __result = false;
    }
}

// /thrall commands: swallow the chat line before it is broadcast.
[HarmonyPatch(typeof(GameManager), "ChatMessageServer")]
public static class ThrallChatPatch
{
    static bool Prefix(ClientInfo _cInfo, EChatType _chatType, int _senderEntityId, string _msg)
    {
        try { if (_senderEntityId >= 0 && Thralls.HandleChat(_senderEntityId, _msg)) return false; }
        catch (Exception e) { Log.Warning("[Bait] chat command: " + e.Message); }
        return true;
    }
}

// Passive mode: a thrall in passive mode never starts or keeps an attack, whoever started the fight.
[HarmonyPatch]
public static class ThrallPassivePatch
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        var a = AccessTools.DeclaredMethod(typeof(EAIApproachAndAttackTarget), "CanExecute");
        var b = AccessTools.DeclaredMethod(typeof(EAIApproachAndAttackTarget), "Continue");
        if (a != null) yield return a;
        if (b != null) yield return b;
    }

    static bool Prefix(EAIBase __instance, ref bool __result)
    {
        try
        {
            LiveThrall lt;
            var e = __instance.theEntity;
            if (e != null && Thralls.IsServer && Thralls.Live.TryGetValue(e.entityId, out lt) && lt.Mode >= 2) { __result = false; return false; }
        }
        catch { }
        return true;
    }
}
// Drones: a thrall is never a drone target, and a drone counts it as an ally (no shooting it, no enemy chatter).
[HarmonyPatch]
public static class ThrallDroneTargetPatch
{
    static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (Type n in typeof(EntityDrone).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            var m = AccessTools.DeclaredMethod(n, "canAttackTarget");
            if (m != null) yield return m;
        }
    }

    static void Postfix(EntityAlive enemy, ref bool __result)
    {
        if (__result && enemy != null && Thralls.IsThrall(enemy.entityId)) __result = false;
    }
}

[HarmonyPatch(typeof(EntityDrone), "isAlly")]
public static class ThrallDroneAllyPatch
{
    static void Postfix(EntityAlive _target, ref bool __result)
    {
        if (!__result && _target != null && Thralls.IsThrall(_target.entityId)) __result = true;
    }
}
// The game counts every living enemy and animal against MaxSpawnedZombies / MaxSpawnedAnimals once a second. Thralls are
// taken out of those counts so a player's army doesn't leave the server with room for fewer wild creatures.
[HarmonyPatch(typeof(GameStats), "Set", new[] { typeof(EnumGameStats), typeof(int) })]
public static class ThrallSpawnCapPatch
{
    static void Prefix(EnumGameStats _eProperty, ref int _value)
    {
        try
        {
            if (BaitConfig.ThrallsCountTowardSpawnCap || !Thralls.IsServer || Thralls.Live.Count == 0) return;
            if (_eProperty != EnumGameStats.EnemyCount && _eProperty != EnumGameStats.AnimalCount) return;
            int en, an;
            Thralls.CountLive(out en, out an);
            _value = Math.Max(0, _value - (_eProperty == EnumGameStats.EnemyCount ? en : an));
        }
        catch { }
    }
}
// Grabbing a creature (a chicken) turns it into an item and removes it. Without this the roster would respawn it,
// leaving the player with both the item and a copy.
// The server runs OnCollectServer when a client grabs (Entity.Collect only runs on the host), so the hook goes there.
[HarmonyPatch(typeof(EntityAnimal), "OnCollectServer")]
public static class ThrallGrabPatch
{
    static void Prefix(Entity __instance, int _playerId)
    {
        if (Thralls.IsServer && Thralls.Live.Count > 0) Thralls.OnGrabbed(__instance, _playerId);
    }
}

// 1.17.4 anti-dupe: a grab that reaches the server after Bait removed that creature (see Thralls.OnGrabGone).
[HarmonyPatch(typeof(NetPackageEntityCollect), nameof(NetPackageEntityCollect.ProcessPackage))]
public static class ThrallGrabGoneGuard
{
    static void Prefix(NetPackageEntityCollect __instance, World _world, int ___entityId, int ___playerId)
    {
        try
        {
            if (_world == null || !Thralls.IsServer || _world.GetEntity(___entityId) != null || !__instance.ValidEntityIdForSender(___playerId)) return;
            Thralls.OnGrabGone(___entityId, ___playerId);
        }
        catch { }
    }
}

// Thralls never dig through or hit blocks: the move helper starts "digging" when a path is blocked and breaking is allowed.
[HarmonyPatch(typeof(EntityMoveHelper), "DigStart")]
public static class ThrallNoDigPatch
{
    static bool Prefix(EntityMoveHelper __instance)
    {
        try
        {
            var e = __instance.entity;
            return !(e != null && Thralls.IsServer && Thralls.IsThrall(e.entityId));
        }
        catch { return true; }
    }
}

// Thralls never damage blocks (ThrallsSpareBlocks). Dropping the dig and break-block AI is not enough: a swing at an
// enemy that hits the wall behind it, a ranged zombie's spit or shot, and every other melee or projectile hit on a
// block goes through ItemActionAttack.Hit. PROJECT Z hands do up to 7500 block damage, so those stray hits shred bases.
// The hit on a block is skipped outright: lowering the damage is not enough, because Hit always does at least 1.
[HarmonyPatch(typeof(ItemActionAttack), nameof(ItemActionAttack.Hit))]
public static class ThrallNoBlockHitPatch
{
    static bool Prefix(WorldRayHitInfo hitInfo, int _attackerEntityId, int ownedEntityId)
    {
        try
        {
            if (hitInfo == null || hitInfo.tag == null || !GameUtils.IsBlockOrTerrain(hitInfo.tag)) return true;
            if (BaitConfig.ThrallsSpareBlocks && Thralls.Live.Count > 0 && (Thralls.IsThrall(_attackerEntityId) || Thralls.IsThrall(ownedEntityId))) return false;
            // 1.17.0: a wild creature going for bait (or eating it) leaves blocks alone too
            return !(BaitConfig.BaitedSpareBlocks && Thralls.IsServer && Thralls.Baited(_attackerEntityId));
        }
        catch { return true; }
    }
}

// Explosions a thrall sets off (PROJECT Z Demolition elites when their charge is hit, cops' death blast, explosive spit,
// buff explosions) do no block damage. The blast still hurts entities, under the usual thrall damage rules.
[HarmonyPatch(typeof(Explosion), nameof(Explosion.AttackBlocks))]
public static class ThrallNoBlastBlocksPatch
{
    static bool Prefix(Explosion __instance, int _entityThatCausedExplosion)
    {
        try
        {
            if (!Thralls.IsServer) return true;
            if (BaitConfig.ThrallsSpareBlocks && (Thralls.IsOrWasThrall(_entityThatCausedExplosion) || Thralls.IsOrWasThrall(__instance.entityId))) return false;
            return !(BaitConfig.BaitedSpareBlocks && Thralls.Baited(_entityThatCausedExplosion));
        }
        catch { return true; }
    }
}

// Motion sensors (what sets off dart traps and other powered traps) skip thralls like the turrets do.
[HarmonyPatch(typeof(MotionSensorController), nameof(MotionSensorController.shouldIgnoreTarget))]
public static class BaitMotionSensorIgnore
{
    static void Postfix(Entity _target, ref bool __result)
    {
        if (!__result && _target != null && (BaitCheck.ActiveBait(_target) != null || Thralls.IsThrall(_target.entityId))) __result = true;
    }
}

// Spikes and the other damage blocks do not hurt drones, or thralls (TrapsSpareThralls). Skipping the whole touch also
// means the spikes don't wear down or break when a thrall walks over them, and don't slow it.
[HarmonyPatch(typeof(BlockDamage), nameof(BlockDamage.OnEntityCollidedWithBlock))]
public static class DroneSpikePatch
{
    static bool Prefix(Entity _targetEntity, ref bool __result)
    {
        if (BaitConfig.DronesIgnoreSpikes && _targetEntity is EntityDrone) { __result = false; return false; }
        if (BaitConfig.TrapsSpareThralls && _targetEntity != null && Thralls.IsThrall(_targetEntity.entityId)) { __result = false; return false; }
        return true;
    }
}

// Kill can run without DamageEntity (despawn, some buffs). Record that blow so the death text still names a cause.
[HarmonyPatch(typeof(EntityAlive), nameof(EntityAlive.Kill))]
public static class ThrallKillTracePatch
{
    static void Prefix(EntityAlive __instance, DamageResponse _dmResponse)
    {
        try
        {
            if (__instance == null || !Thralls.Live.ContainsKey(__instance.entityId)) return;
            if (_dmResponse.Source != null) Thralls.NoteHit(__instance, _dmResponse.Source, null, _dmResponse.Strength);
        }
        catch { }
    }
}
// Quiet thralls: noise a thrall makes adds no heat and wakes no sleepers.
[HarmonyPatch(typeof(AIDirector), nameof(AIDirector.NotifyNoise))]
public static class ThrallQuietPatch
{
    static bool Prefix(Entity instigator)
    {
        try { return !(Thralls.IsServer && Thralls.Quiet(instigator)); } catch { return true; }
    }
}
