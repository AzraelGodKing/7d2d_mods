using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Bait 1.17.0: the ideas picked on 2026-12-05 (S19, S22, S23, S24, S27, S28, S31, S39, S43, S44, S49, S50, S77, S78,
// S79, S80, S82, S83). All server side.
public static partial class Thralls
{
    // ------------------------------------------------------------------ S19 retreat
    // /thrall retreat: every thrall out with you drops its fight and runs to you, untouchable for a moment.
    static readonly Dictionary<int, float> retreatUntil = new Dictionary<int, float>();   // thrall entity id -> no targets until
    static readonly Dictionary<int, float> retreatShield = new Dictionary<int, float>();  // thrall entity id -> no damage until
    static readonly Dictionary<int, float> retreatReady = new Dictionary<int, float>();   // player entity id -> next retreat

    public static bool Retreating(int thrallId) { float t; return retreatUntil.TryGetValue(thrallId, out t) && Time.time < t; }
    public static bool RetreatShielded(int thrallId) { float t; return retreatShield.TryGetValue(thrallId, out t) && Time.time < t; }

    static void RetreatCommand(int me, EntityPlayer owner)
    {
        float now = Time.time, ready;
        if (retreatReady.TryGetValue(me, out ready) && now < ready) { Tell(me, "Retreat is ready again in " + Mathf.CeilToInt(ready - now) + "s."); return; }
        int n = 0;
        foreach (var lt in new List<LiveThrall>(Live.Values))
        {
            if (lt.OwnerEntityId != me) continue;
            var rec = Find(lt.RecordId);
            var e = W.GetEntity(lt.EntityId) as EntityAlive;
            if (rec == null || rec.Tether || e == null || e.IsDead()) continue;
            e.SetAttackTarget(null, 0);
            e.SetRevengeTarget((EntityAlive)null);
            rushUntil.Remove(lt.EntityId);
            lt.Mode = rec.Mode;
            retreatUntil[lt.EntityId] = now + Mathf.Max(1f, BaitConfig.RetreatSeconds);
            retreatShield[lt.EntityId] = now + Mathf.Max(0f, BaitConfig.RetreatShieldSeconds);
            n++;
        }
        if (n == 0) { Tell(me, "None of your thralls are out with you."); return; }
        retreatReady[me] = now + Mathf.Max(0, BaitConfig.RetreatCooldown);
        Tell(me, n + " thrall" + (n == 1 ? "" : "s") + " fall back to you.");
    }

    // ------------------------------------------------------------------ S22 party assist
    // /thrall assist on|off: your thralls also go for what is hitting a party member near you.
    static bool AssistOn(string key) { return PGet(key, "assist") == "1"; }

    static void AssistTick(World world)
    {
        if (!BaitConfig.PartyAssist || Live.Count == 0) return;
        foreach (var p in world.GetPlayers())
        {
            if (p == null || p.IsDead() || p.Party == null) continue;
            string key = KeyOf(p);
            if (key == null || !AssistOn(key)) continue;
            EntityAlive foe = null;
            foreach (var m in p.Party.MemberList)
            {
                if (m == null || m == p || m.IsDead() || (m.position - p.position).magnitude > BaitConfig.AssistRange) continue;
                var at = m.GetRevengeTarget() ?? null;
                if (at != null && !at.IsDead() && !(at is EntityPlayer) && !IsThrall(at.entityId) && (at.position - p.position).magnitude <= BaitConfig.AssistRange) { foe = at; break; }
                world.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(m.position, new Vector3(16f, 8f, 16f)), b5Tmp);
                foreach (var o in b5Tmp)
                {
                    var a = o as EntityAlive;
                    if (a == null || a is EntityPlayer || a.IsDead() || IsThrall(a.entityId)) continue;
                    if (a.GetAttackTarget() == m) { foe = a; break; }
                }
                b5Tmp.Clear();
                if (foe != null) break;
            }
            if (foe == null) continue;
            foreach (var lt in Live.Values)
            {
                if (lt.OwnerEntityId != p.entityId || lt.Mode >= 2) continue;
                var e = world.GetEntity(lt.EntityId) as EntityAlive;
                if (e == null || e.IsDead() || e.GetAttackTarget() != null || Retreating(lt.EntityId)) continue;
                assistFoe[lt.EntityId] = foe.entityId;
                e.SetAttackTarget(foe, 400);
            }
        }
    }
    static readonly List<Entity> b5Tmp = new List<Entity>();
    static readonly Dictionary<int, int> assistFoe = new Dictionary<int, int>();
    // Defensive thralls normally only take what is near them or their owner; an assist target counts too.
    public static bool AssistTarget(int thrallId, int targetId) { int f; return assistFoe.TryGetValue(thrallId, out f) && f == targetId; }

    // ------------------------------------------------------------------ S23 sentry alerts
    // A toast when a thrall out with you spots a screamer, a radiated (or tougher) one, or something coming at your back.
    static readonly Dictionary<int, float> sentrySeen = new Dictionary<int, float>();   // hostile entity id -> forget after
    static bool SentryOn(string key) { return PGet(key, "sentry") != "0"; }

    static void SentryTick(World world, float now)
    {
        if (!BaitConfig.SentryAlerts || Live.Count == 0) return;
        foreach (var kv in new List<KeyValuePair<int, float>>(sentrySeen)) if (now > kv.Value) sentrySeen.Remove(kv.Key);
        var owners = new Dictionary<int, List<EntityAlive>>();
        foreach (var lt in Live.Values)
        {
            if (lt.OwnerEntityId < 0) continue;
            var e = world.GetEntity(lt.EntityId) as EntityAlive;
            if (e == null || e.IsDead()) continue;
            List<EntityAlive> l;
            if (!owners.TryGetValue(lt.OwnerEntityId, out l)) { l = new List<EntityAlive>(); owners[lt.OwnerEntityId] = l; }
            l.Add(e);
        }
        float r = Mathf.Max(5f, BaitConfig.SentryRange);
        foreach (var kv in owners)
        {
            var p = world.GetEntity(kv.Key) as EntityPlayer;
            if (p == null || p.IsDead()) continue;
            string key = KeyOf(p);
            if (key == null || !SentryOn(key)) continue;
            bool near = false;
            foreach (var t in kv.Value) if ((t.position - p.position).magnitude <= 20f) near = true;
            if (!near) continue;
            world.GetEntitiesInBounds(typeof(EntityEnemy), new Bounds(p.position, new Vector3(r * 2f, 16f, r * 2f)), b5Tmp);
            foreach (var o in b5Tmp)
            {
                var z = o as EntityEnemy;
                if (z == null || z.IsDead() || z.IsSleeping || IsThrall(z.entityId) || sentrySeen.ContainsKey(z.entityId)) continue;
                if ((z.position - p.position).magnitude > r) continue;
                string cls = ClassName(z);
                string why = null;
                if (cls.IndexOf("screamer", StringComparison.OrdinalIgnoreCase) >= 0) why = "A screamer";
                else if (TierOf(cls) >= 2) why = Pretty(cls);
                else if (z.GetAttackTarget() == p)
                {
                    Vector3 to = z.position - p.position; to.y = 0f;
                    Vector3 look = p.GetLookVector(); look.y = 0f;
                    if (to.sqrMagnitude > 1f && look.sqrMagnitude > 0.01f && Vector3.Angle(look, to) > 120f) why = Pretty(cls) + " behind you";
                }
                if (why == null) continue;
                sentrySeen[z.entityId] = now + 120f;
                NotifyLow(p.entityId, "Sentry: " + why + ", " + Mathf.RoundToInt((z.position - p.position).magnitude) + "m " + Compass(p.position, z.position) + ".");
                break;   // one alert at a time
            }
            b5Tmp.Clear();
        }
    }

    // ------------------------------------------------------------------ S24 stuck rescue
    // A follower that hasn't moved for 20 s while it's well behind you is put at your side.
    class StuckWatch { public Vector3 Pos; public float Since; }
    static readonly Dictionary<int, StuckWatch> stuck = new Dictionary<int, StuckWatch>();

    static void StuckTick(World world, float now)
    {
        if (BaitConfig.StuckSeconds <= 0f) { stuck.Clear(); return; }
        foreach (var lt in new List<LiveThrall>(Live.Values))
        {
            var e = world.GetEntity(lt.EntityId) as EntityAlive;
            var o = world.GetEntity(lt.OwnerEntityId) as EntityPlayer;
            var rec = Find(lt.RecordId);
            if (e == null || e.IsDead() || o == null || o.IsDead() || rec == null || rec.Tether || lt.Hold || o.AttachedToEntity != null
                || e.GetAttackTarget() != null || rushUntil.ContainsKey(lt.EntityId))
            { stuck.Remove(lt.EntityId); continue; }
            float dist = (o.position - e.position).magnitude;
            if (dist < FollowDistanceFor(lt.EntityId) + 8f) { stuck.Remove(lt.EntityId); continue; }
            StuckWatch w;
            if (!stuck.TryGetValue(lt.EntityId, out w) || (w.Pos - e.position).magnitude > 1.5f) { stuck[lt.EntityId] = new StuckWatch { Pos = e.position, Since = now }; continue; }
            if (now - w.Since < BaitConfig.StuckSeconds) continue;
            stuck.Remove(lt.EntityId);
            e.SetPosition(BehindOwner(o));
            Dbg("stuck rescue: " + Label(rec) + " was stuck " + Mathf.RoundToInt(dist) + "m away");
        }
        foreach (int id in new List<int>(stuck.Keys)) if (!Live.ContainsKey(id)) stuck.Remove(id);
    }

    // ------------------------------------------------------------------ S50 AFK guard
    // After AfkGuardSeconds without moving, followers go defensive and hold around you until you move.
    class Afk { public Vector3 Pos; public float Rot, Since; public bool On; }
    static readonly Dictionary<int, Afk> afk = new Dictionary<int, Afk>();

    static void AfkTick(World world, float now)
    {
        foreach (var p in world.GetPlayers())
        {
            if (p == null) continue;
            Afk a;
            bool moved = !afk.TryGetValue(p.entityId, out a) || (a.Pos - p.position).magnitude > 0.5f || Mathf.Abs(Mathf.DeltaAngle(a.Rot, p.rotation.y)) > 10f || p.IsDead();
            if (moved)
            {
                if (a != null && a.On) SetAfk(world, p, false);
                afk[p.entityId] = new Afk { Pos = p.position, Rot = p.rotation.y, Since = now };
                continue;
            }
            if (!a.On && BaitConfig.AfkGuardSeconds > 0f && now - a.Since >= BaitConfig.AfkGuardSeconds) { a.On = true; SetAfk(world, p, true); }
        }
    }

    public static bool AfkGuarding(int ownerEntityId) { Afk a; return afk.TryGetValue(ownerEntityId, out a) && a.On; }

    static void SetAfk(World world, EntityPlayer p, bool on)
    {
        int n = 0;
        foreach (var lt in Live.Values)
        {
            if (lt.OwnerEntityId != p.entityId) continue;
            var rec = Find(lt.RecordId);
            if (rec == null || rec.Tether) continue;
            if (on) { if (lt.Mode != 3) lt.Mode = Math.Max(lt.Mode, 1); lt.Hold = true; }
            else { lt.Mode = rec.Mode; lt.Hold = rec.Stay; }
            n++;
        }
        if (n > 0) Notify(p.entityId, on ? "You've been still a while: your thralls guard you (defensive, holding)." : "Your thralls follow you again.");
    }

    // ------------------------------------------------------------------ S79 stay inside the claim
    // While you're in your own land claim, thralls don't chase things more than ClaimLeash blocks past its edge.
    class LeashInfo { public float Until; public List<Vector3i> Blocks; public float Half; }
    static readonly Dictionary<int, LeashInfo> leash = new Dictionary<int, LeashInfo>();   // owner entity id -> their claims while inside one (Blocks null = not inside)

    public static bool LeashBlocks(LiveThrall lt, EntityAlive target)
    {
        if (BaitConfig.ClaimLeash < 0 || target == null || W == null || lt.OwnerEntityId < 0) return false;
        LeashInfo li;
        if (!leash.TryGetValue(lt.OwnerEntityId, out li) || Time.time > li.Until)
        {
            li = new LeashInfo { Until = Time.time + 1f };
            try
            {
                var o = W.GetEntity(lt.OwnerEntityId) as EntityPlayer;
                var pd = o != null ? GameManager.Instance.GetPersistentPlayerList().GetPlayerDataFromEntityID(o.entityId) : null;
                if (pd != null && pd.LPBlocks != null && pd.LPBlocks.Count > 0 && W.GetLandClaimOwner(new Vector3i(o.position), pd) == EnumLandClaimOwner.Self)
                { li.Blocks = new List<Vector3i>(pd.LPBlocks); li.Half = GameStats.GetInt(EnumGameStats.LandClaimSize) / 2f; }
            }
            catch { }
            leash[lt.OwnerEntityId] = li;
        }
        if (li.Blocks == null) return false;
        foreach (var b in li.Blocks)
        {
            float dx = Mathf.Abs(target.position.x - (b.x + 0.5f)) - li.Half, dz = Mathf.Abs(target.position.z - (b.z + 0.5f)) - li.Half;
            if (Mathf.Max(dx, dz) <= BaitConfig.ClaimLeash) return false;
        }
        return true;
    }

    // S78: a wild creature that is going for bait or eating it
    public static bool Baited(int entityId)
    {
        if (entityId < 0 || IsThrall(entityId) || W == null) return false;
        var e = W.GetEntity(entityId);
        return e != null && !(e is EntityPlayer) && BaitCheck.ActiveBait(e) != null;
    }

    // ------------------------------------------------------------------ S27 swap
    static void SwapCommand(int me, string key, string[] a, List<ThrallRecord> list)
    {
        var x = Pick(a.Length > 2 ? a[2].ToLowerInvariant() : null, list);
        var y = Pick(a.Length > 3 ? a[3].ToLowerInvariant() : null, list);
        if (x.Count != 1 || y.Count != 1 || x[0] == y[0]) { Tell(me, "Usage: /thrall swap <out> <in>   (stows the first, calls the second)"); return; }
        ThrallRecord o = x[0], i = y[0];
        if (!o.Active && i.Active) { var t = o; o = i; i = t; }   // either order works
        if (i.Tether) { Tell(me, Label(i) + " is tethered. Untether it first."); return; }
        if (i.ReviveAt > NowSec()) { Tell(me, Label(i) + " is downed."); return; }
        o.Active = false; o.Tether = false; ClearPost(o); DespawnLive(o.Id);
        if (!i.Active && ActiveCount(key) >= MaxActiveFor(key)) { dirty = true; Tell(me, "Stowed " + Label(o) + ", but you still have " + MaxActiveFor(key) + " out."); return; }
        i.Active = true; nextSpawn.Remove(i.Id); nextSlow = 0f;
        dirty = true;
        Tell(me, "Stowed " + Label(o) + ", calling " + Label(i) + ".");
    }

    // ------------------------------------------------------------------ S28 random names
    static readonly string[] ZombieNames = { "Rotty", "Gnash", "Mumbles", "Stitch", "Grub", "Lurch", "Moaner", "Bones", "Shamble", "Patches", "Groaner", "Flinch",
        "Crusty", "Gristle", "Mange", "Wheezy", "Sloth", "Drool", "Chompers", "Ghoulie", "Bruiser", "Twitch", "Rasp", "Scabby", "Morty", "Clank", "Biter", "Limpy" };
    static readonly string[] AnimalNames = { "Rex", "Fang", "Shadow", "Ash", "Ember", "Bandit", "Scout", "Ranger", "Blaze", "Storm", "Rusty", "Maple", "Thorn",
        "Juniper", "Smokey", "Bramble", "Kodiak", "Willow", "Hunter", "Sable", "Duke", "Pepper", "Timber", "Flint", "Clover", "Ghost", "Tank", "Nugget" };

    static string RandomName(ThrallRecord r, List<ThrallRecord> list)
    {
        var pool = IsAnimalClass(r.ClassName) ? AnimalNames : ZombieNames;
        var free = new List<string>();
        foreach (string n in pool) if (!list.Exists(x => string.Equals(x.Name, n, StringComparison.OrdinalIgnoreCase)) && NameProblem(n) == null) free.Add(n);
        if (free.Count == 0) return pool[UnityEngine.Random.Range(0, pool.Length)] + " " + UnityEngine.Random.Range(2, 99);
        return free[UnityEngine.Random.Range(0, free.Count)];
    }

    // ------------------------------------------------------------------ S31 prestige
    // At PrestigeLevel a thrall can start over at level 1 for a star (up to 5): each star is +PrestigeDamagePct damage
    // and +PrestigeToughPct toughness for good. Its perks stay.
    static string StarText(ThrallRecord r) { return r.Stars > 0 ? " " + new string('*', Math.Min(5, r.Stars)) : ""; }

    static void PrestigeCommand(int me, string arg, string arg2, List<ThrallRecord> list)
    {
        var t = Pick(arg, list);
        int at = Math.Max(2, BaitConfig.PrestigeLevel);
        if (t.Count != 1) { Tell(me, "Usage: /thrall prestige <number|name> [yes]   (level " + at + "+: back to level 1 for a star, up to 5)"); return; }
        var r = t[0];
        if (r.Stars >= 5) { Tell(me, Label(r) + " already has 5 stars."); return; }
        if (r.Level < at) { Tell(me, Label(r) + " has to reach level " + at + " first (it's " + r.Level + ")."); return; }
        if (arg2 == null || !arg2.Equals("yes", StringComparison.OrdinalIgnoreCase))
        {
            Tell(me, "Prestige puts " + Label(r) + " back to level 1 for star " + (r.Stars + 1) + " (+" + BaitConfig.PrestigeDamagePct + "% damage, +" + BaitConfig.PrestigeToughPct + "% toughness each, for good). To do it: /thrall prestige " + arg + " yes");
            return;
        }
        r.Stars++; r.Level = 1; r.Xp = 0; dirty = true;
        int lid; if (liveByRecord.TryGetValue(r.Id, out lid)) levels[lid] = 1;
        Notify(me, Label(r) + " started over with star " + r.Stars + ".");
    }

    static int StarsOf(int entityId)
    {
        LiveThrall lt; if (!Live.TryGetValue(entityId, out lt)) return 0;
        var r = Find(lt.RecordId); return r != null ? Math.Min(5, r.Stars) : 0;
    }

    // Called from the damage patch after levels and perks: stars and the retreat shield.
    public static bool Batch5Damage(EntityAlive victim, EntityAlive attacker, bool victimThrall, bool attackerThrall, ref int strength)
    {
        if (victimThrall && RetreatShielded(victim.entityId)) return false;
        if (strength <= 0) return true;
        if (attackerThrall && !(victim is EntityPlayer)) { int s = StarsOf(attacker.entityId); if (s > 0) strength = (int)(strength * (1f + BaitConfig.PrestigeDamagePct * s / 100f) + 0.5f); }
        if (victimThrall) { int s = StarsOf(victim.entityId); if (s > 0) strength = Math.Max(1, (int)(strength / (1f + BaitConfig.PrestigeToughPct * s / 100f) + 0.5f)); }
        return true;
    }

    // ------------------------------------------------------------------ S49 day and night modes
    // /thrall daynight <n|all> <day mode> <night mode> | off: the thrall switches mode on its own at dawn and dusk.
    static int ModeOf(string w)
    {
        w = (w ?? "").ToLowerInvariant();
        return w.StartsWith("agg") ? 0 : w.StartsWith("def") ? 1 : w.StartsWith("pas") ? 2 : (w.StartsWith("inv") || w.StartsWith("god")) ? 3 : -1;
    }
    static string ModeWord(int m) { return m == 0 ? "aggressive" : m == 1 ? "defensive" : m == 2 ? "passive" : "invulnerable"; }

    static void DayNightCommand(int me, string[] a, List<ThrallRecord> list)
    {
        var t = Pick(a.Length > 2 ? a[2].ToLowerInvariant() : null, list);
        string usage = "Usage: /thrall daynight <number|all> <day mode> <night mode>   or   /thrall daynight <number|all> off";
        if (t.Count == 0 || a.Length < 4) { Tell(me, usage); return; }
        if (a[3].Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var r in t) { r.DayMode = -1; r.NightMode = -1; }
            dirty = true; Tell(me, "Day and night modes off. They keep their current mode."); return;
        }
        int d = ModeOf(a[3]), n = a.Length > 4 ? ModeOf(a[4]) : -1;
        if (d < 0 || n < 0) { Tell(me, usage); return; }
        foreach (var r in t) { r.DayMode = d; r.NightMode = n; }
        dirty = true; lastDay = null;
        Tell(me, (t.Count == 1 ? Label(t[0]) : t.Count + " thralls") + ": " + ModeWord(d) + " by day, " + ModeWord(n) + " at night.");
    }

    static bool? lastDay;
    static void DayNightTick(World world)
    {
        bool day = world.IsDaytime();
        if (lastDay.HasValue && lastDay.Value == day) return;
        lastDay = day;
        foreach (var kv in roster)
            foreach (var r in kv.Value)
            {
                int m = day ? r.DayMode : r.NightMode;
                if (m < 0 || r.DayMode < 0 || r.NightMode < 0 || r.Mode == m) continue;
                r.Mode = m; r.BmPrevMode = -1; dirty = true;
                int lid; LiveThrall l;
                if (liveByRecord.TryGetValue(r.Id, out lid) && Live.TryGetValue(lid, out l) && !AfkGuarding(l.OwnerEntityId) && !rushUntil.ContainsKey(lid)) l.Mode = m;
            }
    }

    // ------------------------------------------------------------------ S39 kill bounty, S44 blood moon report, S80 corpse cleanup
    class BmStat { public int Kills, Downs; }
    static readonly Dictionary<string, Dictionary<string, BmStat>> bmStats = new Dictionary<string, Dictionary<string, BmStat>>();   // owner key -> record id -> stats
    static bool bmWas;
    static readonly Dictionary<int, float> corpses = new Dictionary<int, float>();

    static BmStat BmFor(ThrallRecord r)
    {
        Dictionary<string, BmStat> d;
        if (!bmStats.TryGetValue(r.OwnerKey, out d)) { d = new Dictionary<string, BmStat>(); bmStats[r.OwnerKey] = d; }
        BmStat s; if (!d.TryGetValue(r.Id, out s)) { s = new BmStat(); d[r.Id] = s; }
        return s;
    }

    public static int BmKills(ThrallRecord r)
    {
        Dictionary<string, BmStat> d; BmStat s;
        return bmWas && r != null && bmStats.TryGetValue(r.OwnerKey, out d) && d.TryGetValue(r.Id, out s) ? s.Kills : 0;
    }

    static void Batch5Kill(LiveThrall lt, ThrallRecord rec, EntityAlive killer, EntityAlive victim, bool shared)
    {
        if (bmWas) BmFor(rec).Kills++;
        if (!shared && BaitConfig.BountyKills > 0)
        {
            int n = PI(PGet(rec.OwnerKey, "kb")) + 1;
            if (n >= BaitConfig.BountyKills)
            {
                var p = W.GetEntity(lt.OwnerEntityId) as EntityPlayer;
                if (p != null && GiveItems(p, BaitCheck.BaitItem, 1)) { n = 0; NotifyLow(p.entityId, "Kill bounty: your thralls earned 1 bait (" + BaitConfig.BountyKills + " kills)."); }
                else n = BaitConfig.BountyKills;   // paid as soon as the owner can take it
            }
            PSet(rec.OwnerKey, "kb", n.ToString());
        }
        if (!shared && BaitConfig.CorpseCleanupSeconds > 0f && victim != null && !(victim is EntityPlayer))
        {
            var o = W.GetEntity(lt.OwnerEntityId) as EntityPlayer;
            try
            {
                var pd = o != null ? GameManager.Instance.GetPersistentPlayerList().GetPlayerDataFromEntityID(o.entityId) : null;
                if (pd != null && W.GetLandClaimOwner(new Vector3i(victim.position), pd) == EnumLandClaimOwner.Self)
                    corpses[victim.entityId] = Time.time + BaitConfig.CorpseCleanupSeconds;
            }
            catch { }
        }
    }

    static void Batch5Down(ThrallRecord rec) { if (bmWas && rec != null) BmFor(rec).Downs++; }

    static void CorpseTick(World world, float now)
    {
        if (corpses.Count == 0) return;
        foreach (var kv in new List<KeyValuePair<int, float>>(corpses))
        {
            if (now < kv.Value) continue;
            corpses.Remove(kv.Key);
            var e = world.GetEntity(kv.Key) as EntityAlive;
            if (e != null && e.IsDead() && !Live.ContainsKey(kv.Key)) RemoveFromWorld(e);   // the loot bag is its own entity and stays
        }
    }

    static void BmReportTick(World world)
    {
        bool now = BloodMoonNow(world);
        if (now && !bmWas) bmStats.Clear();
        if (!now && bmWas && BaitConfig.BloodMoonReport)
        {
            foreach (var kv in bmStats)
            {
                var p = OnlineByKey(kv.Key);
                if (p == null) continue;
                int total = 0, downs = 0; ThrallRecord top = null; int topK = -1;
                var parts = new List<string>();
                foreach (var s in kv.Value)
                {
                    var r = Find(s.Key);
                    if (r == null) continue;
                    total += s.Value.Kills; downs += s.Value.Downs;
                    if (s.Value.Kills > topK) { topK = s.Value.Kills; top = r; }
                    parts.Add(Label(r) + " " + s.Value.Kills + (s.Value.Downs > 0 ? " (down x" + s.Value.Downs + ")" : ""));
                }
                if (parts.Count == 0) continue;
                Notify(p.entityId, "Blood moon over: your thralls killed " + total + (downs > 0 ? ", " + downs + " went down" : ", none went down") + (top != null && topK > 0 ? ". Top: " + Label(top) + " (" + topK + ")." : "."));
                Tell(p.entityId, "Blood moon report: " + string.Join(", ", parts.ToArray()) + ".");
            }
            bmStats.Clear();
        }
        bmWas = now;
    }

    // ------------------------------------------------------------------ S43 taming events
    // /thrall event <hours> half|double | stop: half = half the meals to tame, double = double kill XP. Admins only.
    static long eventUntil; static string eventKind = "";
    
    static string EventKind() { if (eventUntil > 0 && NowSec() >= eventUntil) { eventUntil = 0; eventKind = ""; SaveEvent(); EventEnded(); } return eventKind; }
    public static bool HalfMealsEvent { get { return loaded && EventKind() == "half"; } }
    public static bool DoubleXpEvent { get { return loaded && EventKind() == "double"; } }
    static void LoadEvent() { eventKind = PGet(ServerKey, "ev") ?? ""; long.TryParse(PGet(ServerKey, "evu") ?? "0", out eventUntil); if (eventUntil <= 0) eventKind = ""; }
    static void SaveEvent() { PSet(ServerKey, "ev", eventKind.Length > 0 ? eventKind : null); PSet(ServerKey, "evu", eventUntil > 0 ? eventUntil.ToString() : null); }
    static void EventEnded() { foreach (var p in W != null ? W.GetPlayers() : new List<EntityPlayer>()) if (p != null) Notify(p.entityId, "The taming event is over."); }

    static void EventCommand(int me, string[] a)
    {
        string sub = a.Length > 2 ? a[2].ToLowerInvariant() : null;
        string k = EventKind();
        if (sub == null)
        {
            Tell(me, k.Length == 0 ? "No taming event is on." : "Taming event: " + (k == "half" ? "half the meals to tame" : "double kill XP") + ", " + Mathf.CeilToInt((eventUntil - NowSec()) / 60f) + " min left.");
            if (IsAdmin(me)) Tell(me, "Admins: /thrall event <hours> half|double   or   /thrall event stop");
            return;
        }
        if (!IsAdmin(me)) { Tell(me, "Admins only."); return; }
        if (sub == "stop") { eventUntil = 0; eventKind = ""; SaveEvent(); Audit(me, "event stop"); EventEnded(); return; }
        float hours;
        string kind = a.Length > 3 ? a[3].ToLowerInvariant() : "";
        if (!float.TryParse(sub, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hours) || hours <= 0f || (kind != "half" && kind != "double"))
        { Tell(me, "Usage: /thrall event <hours> half|double   or   /thrall event stop"); return; }
        eventKind = kind; eventUntil = NowSec() + (long)(hours * 3600f); SaveEvent();
        Audit(me, "event " + kind + " for " + hours + "h");
        string msg = "Taming event for " + hours.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "h: " + (kind == "half" ? "taming takes half the meals!" : "thralls get double kill XP!");
        foreach (var p in W.GetPlayers()) if (p != null) Notify(p.entityId, msg);
    }

    // ------------------------------------------------------------------ S77 real tiers for PROJECT Z
    // Elites (elite tag) and bosses (boss in a tag or the class name) count as their own tiers: an elite tames and
    // levels like a radiated one, a boss like a charged one, and both need extra meals (EliteMeals, BossMeals).
    static readonly Dictionary<string, int> tagTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public static int TagTier(string cls)   // 0 none, 1 elite, 2 boss
    {
        if (!BaitConfig.EliteBossTiers || string.IsNullOrEmpty(cls) || IsAnimalClass(cls)) return 0;
        int t;
        if (tagTier.TryGetValue(cls, out t)) return t;
        t = 0;
        try
        {
            if (cls.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) t = 2;
            EntityClass ec;
            if (t == 0 && EntityClass.list.TryGetValue(EntityClass.FromString(cls), out ec) && ec != null && ec.Properties != null && ec.Properties.Values.ContainsKey("Tags"))
            {
                string tags = "," + ec.Properties.Values["Tags"].Replace(" ", "") + ",";
                if (tags.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) t = 2;
                else if (tags.IndexOf(",elite,", StringComparison.OrdinalIgnoreCase) >= 0) t = 1;
            }
        }
        catch { }
        tagTier[cls] = t;
        return t;
    }
    static string TierWord(string cls) { int t = TagTier(cls); return t == 2 ? "boss" : t == 1 ? "elite" : ""; }

    // ------------------------------------------------------------------ S82 on-demand backups
    // /thrall admin backup [name] | backup list | backup restore <name> [yes]
    static void BackupCommand(int me, string[] a)
    {
        string sub = a.Length > 3 ? a[3].ToLowerInvariant() : null;
        string dir = KeepDir;
        try { Directory.CreateDirectory(dir); } catch { }
        if (sub == "list")
        {
            var files = new List<string>(Directory.GetFiles(dir, "AzraelBaitThralls-*.tsv"));
            files.Sort(StringComparer.Ordinal); files.Reverse();
            if (files.Count == 0) { Tell(me, "No backups yet."); return; }
            int shown = 0;
            foreach (var f in files)
            {
                if (shown++ >= 15) break;
                int n = 0; try { foreach (var l in File.ReadAllLines(f)) if (l.Length > 0) n++; } catch { }
                Tell(me, "  " + Path.GetFileNameWithoutExtension(f).Substring("AzraelBaitThralls-".Length) + "   (" + n + " thralls, " + File.GetLastWriteTimeUtc(f).ToString("yyyy-MM-dd HH:mm") + " UTC)");
            }
            Tell(me, "Restore one: /thrall admin backup restore <name>");
            return;
        }
        if (sub == "restore")
        {
            string name = a.Length > 4 ? a[4] : null;
            if (string.IsNullOrEmpty(name)) { Tell(me, "Usage: /thrall admin backup restore <name> [yes]   (/thrall admin backup list shows the names)"); return; }
            string path = Path.Combine(dir, "AzraelBaitThralls-" + SafeName(name) + ".tsv");
            if (!File.Exists(path)) { Tell(me, "No backup called " + name + "."); return; }
            var got = new List<ThrallRecord>();
            if (!ReadRoster(path, got) || got.Count == 0) { Tell(me, "That backup is empty or unreadable."); return; }
            if (a.Length < 6 || !a[5].Equals("yes", StringComparison.OrdinalIgnoreCase)) { Tell(me, "This replaces every player's thralls with the " + got.Count + " in backup " + name + " (the current roster is backed up first). To do it: /thrall admin backup restore " + name + " yes"); return; }
            string before = TakeBackup("before-restore-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
            foreach (var lt in new List<LiveThrall>(Live.Values)) DespawnLive(lt.RecordId);
            roster.Clear();
            foreach (var r in got) RosterOf(r.OwnerKey).Add(r);
            dirty = true; Flush();
            Audit(me, "restored backup " + name + " (" + got.Count + " thralls)");
            Tell(me, "Restored " + got.Count + " thralls from " + name + ". The roster from before is saved as " + before + ".");
            return;
        }
        string nm = sub ?? DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        string done = TakeBackup("manual-" + SafeName(nm));
        Audit(me, "backup " + done);
        Tell(me, done == null ? "Backup failed (see the server log)." : "Roster saved as backup " + done + " (" + CountAll() + " thralls).");
    }

    static string TakeBackup(string name)
    {
        try
        {
            Flush();
            if (!File.Exists(FilePath)) File.WriteAllText(FilePath, "");
            string dest = Path.Combine(KeepDir, "AzraelBaitThralls-" + name + ".tsv");
            File.Copy(FilePath, dest, true);
            return name;
        }
        catch (Exception e) { Log.Warning("[Bait] backup failed: " + e.Message); return null; }
    }

    // ------------------------------------------------------------------ S83 mod clash check
    // On start: other mods that patch the same game methods as Bait, and buffs and items Bait needs that are missing
    // (or were changed). Printed to the log; admins see it once when they join.
    static readonly List<string> clashes = new List<string>();
    static readonly HashSet<string> clashTold = new HashSet<string>();

    static void ClashCheck()
    {
        clashes.Clear();
        try
        {
            foreach (var m in HarmonyLib.Harmony.GetAllPatchedMethods())
            {
                var info = HarmonyLib.Harmony.GetPatchInfo(m);
                if (info == null || !info.Owners.Contains("azrael.bait")) continue;
                var others = new List<string>();
                foreach (string o in info.Owners) if (o != "azrael.bait" && !o.StartsWith("azrael", StringComparison.OrdinalIgnoreCase)) others.Add(o);
                if (others.Count > 0) clashes.Add((m.DeclaringType != null ? m.DeclaringType.Name + "." : "") + m.Name + " is also patched by " + string.Join(", ", others.ToArray()));
            }
        }
        catch (Exception e) { Dbg("clash check (patches): " + e.Message); }
        try
        {
            foreach (string b in new[] { WardBuff, "azraelTreatDamage1", "azraelTreatSpeed1" })
                if (BuffManager.GetBuff(b) == null) clashes.Add("buff " + b + " is missing (another mod's buffs.xml may have replaced Bait's)");
            foreach (string i in new[] { BaitCheck.BaitItem, BaitCheck.RichItem, BaitCheck.FeastItem })
                if (ItemClass.GetItemClass(i, true) == null) clashes.Add("item " + i + " is missing");
        }
        catch (Exception e) { Dbg("clash check (config): " + e.Message); }
        if (clashes.Count == 0) Log.Out("[Bait] mod clash check: nothing found.");
        else foreach (string c in clashes) Log.Warning("[Bait] mod clash check: " + c);
    }

    static void ClashTell(EntityPlayer p, string key)
    {
        if (clashes.Count == 0 || key == null || !clashTold.Add(key) || !IsAdmin(p.entityId)) return;
        Tell(p.entityId, "Mod clash check found " + clashes.Count + " thing" + (clashes.Count == 1 ? "" : "s") + " (admins only, full list in the server log):");
        for (int i = 0; i < clashes.Count && i < 5; i++) Tell(p.entityId, "  " + clashes[i]);
    }

    // ------------------------------------------------------------------ commands, ticks, UI
    // True when the verb was one of these.
    static bool Batch5Command(int me, EntityPlayer owner, string key, string verb, string arg, string arg2, string[] a, List<ThrallRecord> list)
    {
        switch (verb)
        {
            case "retreat": RetreatCommand(me, owner); return true;
            case "assist":
                if (arg == "on" || arg == "off") PSet(key, "assist", arg == "on" ? "1" : null);
                Tell(me, "Party assist: " + (AssistOn(key) ? "on. Your thralls also go for what's hitting a party member near you." : "off.") + (BaitConfig.PartyAssist ? "" : " (turned off on this server)") + "   (/thrall assist on|off)");
                return true;
            case "sentry":
                if (arg == "on" || arg == "off") PSet(key, "sentry", arg == "off" ? "0" : null);
                Tell(me, "Sentry alerts: " + (SentryOn(key) ? "on" : "off") + (BaitConfig.SentryAlerts ? "" : " (turned off on this server)") + ".   (/thrall sentry on|off)");
                return true;
            case "swap": SwapCommand(me, key, a, list); return true;
            case "prestige": PrestigeCommand(me, arg, arg2, list); return true;
            case "daynight": DayNightCommand(me, a, list); return true;
            case "event": EventCommand(me, a); return true;
        }
        return false;
    }

    static void Batch5Second(World world, float now)
    {
        foreach (var kv in new List<KeyValuePair<int, float>>(retreatUntil)) if (now > kv.Value) { retreatUntil.Remove(kv.Key); retreatShield.Remove(kv.Key); }
        foreach (var kv in new List<KeyValuePair<int, int>>(assistFoe))
        {
            var e = world.GetEntity(kv.Key) as EntityAlive; var t = e != null ? e.GetAttackTarget() : null;
            if (t == null || t.entityId != kv.Value) assistFoe.Remove(kv.Key);
        }
        AssistTick(world);
        SentryTick(world, now);
        AfkTick(world, now);
        CorpseTick(world, now);
        LeashTick(world);
        UiRareTick(world, now);
    }

    // a thrall already chasing something past the leash lets it go
    static void LeashTick(World world)
    {
        if (BaitConfig.ClaimLeash < 0) return;
        foreach (var lt in Live.Values)
        {
            var e = world.GetEntity(lt.EntityId) as EntityAlive;
            var t = e != null ? e.GetAttackTarget() : null;
            if (t != null && LeashBlocks(lt, t)) e.SetAttackTarget(null, 0);
        }
    }

    static void Batch5Slow(World world, float now)
    {
        StuckTick(world, now);
        DayNightTick(world);
        BmReportTick(world);
        EventKind();
        if (BaitConfig.BountyKills > 0)   // a bounty that couldn't be handed over earlier
            foreach (var p in world.GetPlayers())
            {
                string k = p != null ? KeyOf(p) : null;
                if (k == null || PI(PGet(k, "kb")) < BaitConfig.BountyKills) continue;
                if (GiveItems(p, BaitCheck.BaitItem, 1)) { PSet(k, "kb", "0"); NotifyLow(p.entityId, "Kill bounty: your thralls earned 1 bait."); }
            }
    }

    // ------------------------------------------------------------------ U32 rare creature alert (data for Bait UI)
    // RA|eid:class:x:y:z,... radiated, charged, infernal, elite or boss creatures within 30 m that you could tame.
    static readonly Dictionary<int, string> uiRare = new Dictionary<int, string>();
    static float nextRare;
    static void UiRareTick(World world, float now)
    {
        if (uiClients.Count == 0 || now < nextRare) return;
        nextRare = now + 2f;
        foreach (int id in new List<int>(uiClients))
        {
            var p = world.GetEntity(id) as EntityPlayer;
            if (p == null) continue;
            world.GetEntitiesInBounds(typeof(EntityAlive), new Bounds(p.position, new Vector3(60f, 20f, 60f)), b5Tmp);
            var sb = new StringBuilder("RA|");
            bool first = true;
            foreach (var o in b5Tmp)
            {
                var z = o as EntityAlive;
                if (z == null || z is EntityPlayer || z.IsDead() || IsThrall(z.entityId) || (z.position - p.position).magnitude > 30f) continue;
                if (!(z is EntityEnemy || z is EntityAnimal)) continue;
                string cls = ClassName(z);
                if (BaitConfig.Exclude.Contains(cls) || (TierOf(cls) < 2 && TagTier(cls) == 0)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(z.entityId).Append(':').Append(Clean(cls).Replace(':', ' ').Replace(',', ' ')).Append(':').Append(F(z.position.x)).Append(':').Append(F(z.position.y)).Append(':').Append(F(z.position.z));
            }
            b5Tmp.Clear();
            string sig = sb.ToString(), old;
            if (uiRare.TryGetValue(id, out old) && old == sig) continue;
            uiRare[id] = sig;
            UiSend(id, new List<string> { sig });
        }
    }

    // BM|<1 while the blood moon is on>|<roster number>:<kills this blood moon>,...
    static string UiBmRecord(string key)
    {
        var sb = new StringBuilder("BM|" + (bmWas ? 1 : 0) + "|");
        if (bmWas)
        {
            var list = RosterOf(key); bool first = true;
            for (int i = 0; i < list.Count; i++) { int k = BmKills(list[i]); if (k <= 0) continue; if (!first) sb.Append(','); first = false; sb.Append(i + 1).Append(':').Append(k); }
        }
        return sb.ToString();
    }

    static void Batch5Reset()
    {
        retreatUntil.Clear(); retreatShield.Clear(); retreatReady.Clear(); assistFoe.Clear(); sentrySeen.Clear(); stuck.Clear(); afk.Clear();
        corpses.Clear(); leash.Clear(); bmStats.Clear(); bmWas = false; lastDay = null; uiRare.Clear(); clashTold.Clear(); tagTier.Clear();
    }
}
