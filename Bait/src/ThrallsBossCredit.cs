using System;
using System.Collections.Generic;
using UnityEngine;

// 1.17.3: boss and mini-boss kills count for thrall levels.
//
// A thrall only got a kill when the game named it as the killer, or when its owner landed the blow within
// OwnerKillShareRange. A boss fight is long and shared: players, other players' thralls, turrets, bleeding, fire and
// explosions all chip at 20,000+ HP, and the creature or effect that happens to land the last hit takes the kill.
// So a thrall that fought the whole fight usually got nothing.
//
// Now every thrall that hurt a boss or an elite (BossAssistSeconds before it died) gets the kill when it dies, however
// it died. The thrall that did the most damage counts as the killer when the game names no thrall. Boss kills are
// also worth more XP (BossKillXp, MiniBossKillXp, EliteKillXp), since one boss is worth far more than one walker.
public static partial class Thralls
{
    class BigHit { public float Damage; public float Last; }
    // victim entity id -> thrall entity id -> damage
    static readonly Dictionary<int, Dictionary<int, BigHit>> bigHits = new Dictionary<int, Dictionary<int, BigHit>>();
    static float nextBigPurge;

    // Called from ThrallDamagePatch for every hit a thrall makes on a creature.
    public static void NoteThrallHit(EntityAlive victim, EntityAlive thrall, int strength)
    {
        if (victim == null || thrall == null || strength <= 0 || victim is EntityPlayer) return;
        if (BaitConfig.BossAssistSeconds <= 0f || BigTier(victim) == 0) return;
        Dictionary<int, BigHit> d;
        if (!bigHits.TryGetValue(victim.entityId, out d)) bigHits[victim.entityId] = d = new Dictionary<int, BigHit>();
        BigHit h;
        if (!d.TryGetValue(thrall.entityId, out h)) d[thrall.entityId] = h = new BigHit();
        h.Damage += strength;
        h.Last = Time.time;
    }

    // Called from OnEntityKilled before the normal kill credit. Gives every thrall that fought the boss its kill and
    // returns those thralls so the normal paths don't count them twice.
    static HashSet<int> CreditBigKill(EntityAlive victim, EntityAlive killer)
    {
        Dictionary<int, BigHit> d;
        if (victim == null || !bigHits.TryGetValue(victim.entityId, out d)) return null;
        bigHits.Remove(victim.entityId);
        if (W == null || Live.ContainsKey(victim.entityId) || victim is EntityPlayer) return null;

        float since = Time.time - BaitConfig.BossAssistSeconds;
        bool killerIsThrall = killer != null && Live.ContainsKey(killer.entityId);
        int top = -1; float topDmg = 0f;
        if (!killerIsThrall)
            foreach (var kv in d)
                if (kv.Value.Last >= since && kv.Value.Damage > topDmg && Live.ContainsKey(kv.Key)) { topDmg = kv.Value.Damage; top = kv.Key; }

        var done = new HashSet<int>();
        foreach (var kv in d)
        {
            if (kv.Value.Last < since) continue;
            LiveThrall lt;
            if (!Live.TryGetValue(kv.Key, out lt)) continue;   // stowed or died since
            var th = W.GetEntity(kv.Key) as EntityAlive;
            if (th == null || th.IsDead()) continue;
            bool isKiller = killerIsThrall ? kv.Key == killer.entityId : kv.Key == top;
            ThrallKilledSomething(lt, th, victim, !isKiller);
            done.Add(kv.Key);
        }
        if (done.Count > 0)
            Dbg("boss kill " + ClassName(victim) + " credited to " + done.Count + " thrall(s), killer " + (killer != null ? ClassName(killer) + " #" + killer.entityId : "none"));
        return done;
    }

    static void PurgeBigHits(float now)
    {
        if (now < nextBigPurge || bigHits.Count == 0) return;
        nextBigPurge = now + 30f;
        float keep = Math.Max(60f, BaitConfig.BossAssistSeconds);
        foreach (var vid in new List<int>(bigHits.Keys))
        {
            var e = W != null ? W.GetEntity(vid) as EntityAlive : null;
            bool fresh = false;
            foreach (var h in bigHits[vid].Values) if (now - h.Last < keep) { fresh = true; break; }
            if (e == null || !fresh) bigHits.Remove(vid);
        }
    }

    // 0 normal, 1 elite, 2 mini-boss, 3 boss
    static readonly Dictionary<int, int> bigTier = new Dictionary<int, int>();
    static readonly string[] miniBossTags = { "miniboss", "smallboss", "mediumboss" };
    static readonly string[] bossTags = { "boss", "bigboss", "hardboss", "ultraboss" };
    public static int BigTier(EntityAlive e)
    {
        if (e == null) return 0;
        int t;
        if (bigTier.TryGetValue(e.entityClass, out t)) return t;
        t = 0;
        try
        {
            EntityClass ec;
            if (EntityClass.list.TryGetValue(e.entityClass, out ec) && ec != null)
            {
                var tags = TagSet(ec);
                if (Any(tags, bossTags)) t = 3;
                else if (Any(tags, miniBossTags)) t = 2;
                else if (ec.entityClassName != null && ec.entityClassName.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) t = 3;
                else if (tags.Contains("elite")) t = 1;
            }
        }
        catch (Exception ex) { Dbg("boss tier check failed: " + ex.Message); }
        bigTier[e.entityClass] = t;
        return t;
    }

    // Whole tag words only. PROJECT Z also puts boss-named tags (bossMajor, bossBrigadier, bossChief...) on ordinary
    // soldiers, janitors and so on, so its bosses can find "their" zombies; those are not bosses.
    static HashSet<string> TagSet(EntityClass ec)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (ec == null || ec.Properties == null || !ec.Properties.Values.ContainsKey("Tags")) return set;
        foreach (var s in ec.Properties.Values["Tags"].Split(',')) { var w = s.Trim(); if (w.Length > 0) set.Add(w); }
        return set;
    }
    static bool Any(HashSet<string> set, string[] words) { foreach (var w in words) if (set.Contains(w)) return true; return false; }

    // Extra XP a kill is worth for its size (added on top of the usual 1, before catch-up and event doubling).
    static int BigKillXp(EntityAlive victim)
    {
        switch (BigTier(victim))
        {
            case 3: return Math.Max(1, BaitConfig.BossKillXp);
            case 2: return Math.Max(1, BaitConfig.MiniBossKillXp);
            case 1: return Math.Max(1, BaitConfig.EliteKillXp);
            default: return 1;
        }
    }
}
