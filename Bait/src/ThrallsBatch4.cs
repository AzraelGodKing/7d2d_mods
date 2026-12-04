using System;
using System.Collections.Generic;
using UnityEngine;

// Bait 1.15.0: treats (S5), loot fetch (S9), hunger (S14) and the daily taming bonus (S16). All server side.
public static partial class Thralls
{
    static int Today() { var w = W; return w != null ? GameUtils.WorldTimeToDays(w.worldTime) : 0; }

    // ------------------------------------------------------------------ S5 treats
    // /thrall treat <n|all> [damage|speed] [plain|rich|feast]: one bait per thrall for a short buff. Rich and Feast give a
    // stronger one. A treat also counts as a meal for hunger.
    static void TreatCommand(int me, EntityPlayer owner, string[] a, List<ThrallRecord> list)
    {
        if (BaitConfig.TreatSeconds <= 0) { Tell(me, "Treats are turned off on this server."); return; }
        var t = Pick(a.Length > 2 ? a[2].ToLowerInvariant() : null, list);
        bool speed = false; string item = BaitCheck.BaitItem; int tier = 1;
        for (int i = 3; i < a.Length; i++)
        {
            string w = a[i].ToLowerInvariant();
            if (w.StartsWith("sp") || w.StartsWith("fast")) speed = true;
            else if (w.StartsWith("dam") || w.StartsWith("hit")) speed = false;
            else if (w.StartsWith("rich")) { item = BaitCheck.RichItem; tier = 2; }
            else if (w.StartsWith("feast")) { item = BaitCheck.FeastItem; tier = 3; }
            else if (w.StartsWith("plain")) { item = BaitCheck.BaitItem; tier = 1; }
        }
        if (t.Count == 0) { Tell(me, "Usage: /thrall treat <number|name|all> [damage|speed] [plain|rich|feast]   (1 bait each, a " + BaitConfig.TreatSeconds + "s buff; Rich and Feast give a stronger one)"); return; }
        var outNow = t.FindAll(r => LiveEntity(r) != null);
        if (outNow.Count == 0) { Tell(me, "None of those are out right now."); return; }
        int b, g;
        if (ItemCount(owner, item, out b, out g) < outNow.Count)
        {
            Tell(me, "You need " + outNow.Count + " " + (tier == 1 ? "Zombie and Animal Bait" : tier == 2 ? "Rich Bait" : "Feast Bait") + " for that.");
            return;
        }
        if (!TakeItems(owner, item, outNow.Count)) { Tell(me, "Could not take the bait from your inventory."); return; }
        string buff = (speed ? "azraelTreatSpeed" : "azraelTreatDamage") + tier;
        int pct = speed ? (tier == 1 ? 15 : tier == 2 ? 25 : 40) : (tier == 1 ? 15 : tier == 2 ? 30 : 50);
        foreach (var r in outNow)
        {
            var e = LiveEntity(r);
            try
            {
                foreach (string old in new[] { "azraelTreatDamage1", "azraelTreatDamage2", "azraelTreatDamage3", "azraelTreatSpeed1", "azraelTreatSpeed2", "azraelTreatSpeed3" })
                    if (old != buff && e.Buffs.HasBuff(old) && old.StartsWith(speed ? "azraelTreatSpeed" : "azraelTreatDamage")) e.Buffs.RemoveBuff(old);
                e.Buffs.AddBuff(buff, -1, true, false, BaitConfig.TreatSeconds);
            }
            catch (Exception ex) { Dbg("treat buff failed: " + ex.Message); }
            FedNow(r);
        }
        Tell(me, (outNow.Count == 1 ? Label(outNow[0]) : outNow.Count + " thralls") + " got a treat: +" + pct + "% " + (speed ? "speed" : "damage") + " for " + BaitConfig.TreatSeconds + "s.");
    }

    // ------------------------------------------------------------------ S14 hunger
    // Server setting (off by default). A thrall needs a meal every HungerDays game days. A hungry thrall goes passive
    // (its chosen mode is kept and comes back once it is fed). /thrall feed and a treat count as meals.
    static readonly HashSet<string> hungry = new HashSet<string>();

    static void FedNow(ThrallRecord r)
    {
        if (r == null) return;
        int d = Today();
        if (r.LastFed != d) { r.LastFed = d; dirty = true; }
        if (hungry.Remove(r.Id)) SyncLive(r);
    }

    public static bool IsHungry(ThrallRecord r) { return r != null && hungry.Contains(r.Id); }

    static void FeedCommand(int me, EntityPlayer owner, string arg, List<ThrallRecord> list)
    {
        if (!BaitConfig.Hunger) { Tell(me, "Thralls don't get hungry on this server (an admin turns it on with /thrall config Hunger true)."); return; }
        var t = Pick(arg ?? "all", list);
        var need = t.FindAll(r => DaysSinceFed(r) > 0 || hungry.Contains(r.Id));
        if (t.Count == 0) { Tell(me, "Usage: /thrall feed <number|name|all>   (1 bait meal each)"); return; }
        if (need.Count == 0) { Tell(me, "They have all eaten today."); return; }
        if (!TakeBait(owner, need.Count)) { Tell(me, "You need " + need.Count + " meals of bait (plain = 1, Rich = " + BaitCheck.Meals(BaitCheck.RichItem) + ", Feast = " + BaitCheck.Meals(BaitCheck.FeastItem) + ")."); return; }
        foreach (var r in need) FedNow(r);
        Tell(me, (need.Count == 1 ? Label(need[0]) + " is" : need.Count + " thralls are") + " fed. Next meal due in " + Math.Max(1, BaitConfig.HungerDays) + " game days.");
    }

    static int DaysSinceFed(ThrallRecord r)
    {
        int d = Today();
        if (r.LastFed <= 0 || r.LastFed > d) { r.LastFed = d; dirty = true; }   // tamed before 1.15.0, or a world reset: start counting now
        return d - r.LastFed;
    }

    static int hungerSeen = -1;   // -1 unknown (just started), 0 was off, 1 was on

    static void HungerTick()
    {
        if (BaitConfig.Hunger && hungerSeen == 0)
        {
            // an admin just turned hunger on: everyone starts with a full belly today
            int d0 = Today();
            foreach (var kv0 in roster) foreach (var r0 in kv0.Value) r0.LastFed = d0;
            dirty = true;
        }
        hungerSeen = BaitConfig.Hunger ? 1 : 0;
        if (!BaitConfig.Hunger)
        {
            // while hunger is off every thrall counts as fed today, so turning it on later (even by editing the cfg and
            // restarting) never makes the whole roster hungry at once
            int td = Today();
            foreach (var kvf in roster) foreach (var rf in kvf.Value) if (rf.LastFed != td) { rf.LastFed = td; dirty = true; }
            if (hungry.Count > 0) { var ids = new List<string>(hungry); hungry.Clear(); foreach (var id in ids) { var r0 = Find(id); if (r0 != null) SyncLive(r0); } }
            return;
        }
        int days = Math.Max(1, BaitConfig.HungerDays);
        foreach (var kv in roster)
            foreach (var r in kv.Value)
            {
                bool h = DaysSinceFed(r) >= days;
                if (h && hungry.Add(r.Id))
                {
                    int lid;
                    if (liveByRecord.TryGetValue(r.Id, out lid))
                    {
                        LiveThrall lt;
                        if (Live.TryGetValue(lid, out lt)) Notify(lt.OwnerEntityId, Label(r) + " is hungry and won't fight until it's fed: /thrall feed " + Label(r));
                    }
                }
                else if (!h && hungry.Remove(r.Id)) SyncLive(r);
                if (h)
                {
                    int lid; LiveThrall lt;
                    if (liveByRecord.TryGetValue(r.Id, out lid) && Live.TryGetValue(lid, out lt) && lt.Mode < 2 && !duelOf.ContainsKey(lid))
                    {
                        lt.Mode = 2;
                        var e = W != null ? W.GetEntity(lid) as EntityAlive : null;
                        if (e != null) e.SetAttackTarget(null, 0);
                    }
                }
            }
    }

    // ------------------------------------------------------------------ S16 daily taming bonus
    // Until a player finishes a tame on a game day, their meals count double, so the first tame each day takes half the bait.
    static int DailyBonus(string key, int meals)
    {
        if (!BaitConfig.DailyTameBonus || key == null) return meals;
        return PGet(key, "dtd") == Today().ToString() ? meals : meals * 2;
    }
    static void DailyTamed(string key) { if (BaitConfig.DailyTameBonus && key != null) PSet(key, "dtd", Today().ToString()); }

    // ------------------------------------------------------------------ S9 loot fetch
    // Animal thralls that follow you pick up items lying near you and drop them at your feet. Server setting LootFetch,
    // and each player turns it on with /thrall fetch on. Bait, items a player dropped and items near other players are left.
    class Fetch { public int ItemId, Owner; public ItemStack Carry; public float Until; }
    static readonly Dictionary<int, Fetch> fetches = new Dictionary<int, Fetch>();
    static readonly List<Entity> fetchTmp = new List<Entity>();

    public static bool FetchGoal(int entityId, out Vector3 goal)
    {
        goal = Vector3.zero;
        Fetch f;
        if (!fetches.TryGetValue(entityId, out f) || W == null) return false;
        if (f.Carry != null) { var o = W.GetEntity(f.Owner); if (o == null) return false; goal = o.position; return true; }
        var it = W.GetEntity(f.ItemId);
        if (it == null || it.IsDead()) return false;
        goal = it.position; return true;
    }

    static void FetchCommand(int me, string key, string arg)
    {
        if (!BaitConfig.LootFetch) { Tell(me, "Loot fetch is turned off on this server."); return; }
        bool on = arg == null ? PGet(key, "fetch") != "1" : arg == "on" || arg == "1" || arg == "true";
        PSet(key, "fetch", on ? "1" : null);
        Tell(me, "Loot fetch " + (on ? "on: animal thralls following you bring you items lying within " + Mathf.RoundToInt(BaitConfig.FetchRange) + "m." : "off.") + "   (/thrall fetch on|off)");
    }

    static void FetchTick(World world, float now)
    {
        // jobs in progress
        foreach (var kv in new List<KeyValuePair<int, Fetch>>(fetches))
        {
            var f = kv.Value;
            var e = world.GetEntity(kv.Key) as EntityAlive;
            var o = world.GetEntity(f.Owner) as EntityPlayer;
            if (e == null || e.IsDead() || !Live.ContainsKey(kv.Key) || o == null || o.IsDead() || now > f.Until)
            {
                if (f.Carry != null && e != null) GameManager.Instance.ItemDropServer(f.Carry, e.position + Vector3.up * 0.5f, Vector3.zero, -1, 300f);
                fetches.Remove(kv.Key); continue;
            }
            if (f.Carry == null)
            {
                var it = world.GetEntity(f.ItemId) as EntityItem;
                if (it == null || it.IsDead() || it.itemStack == null || it.itemStack.IsEmpty()) { fetches.Remove(kv.Key); continue; }
                if ((it.position - e.position).magnitude > 2f) continue;
                f.Carry = it.itemStack.Clone();
                world.RemoveEntity(it.entityId, EnumRemoveEntityReason.Despawned);
                f.Until = now + 30f;
            }
            else if ((o.position - e.position).magnitude <= 3f)
            {
                GameManager.Instance.ItemDropServer(f.Carry, o.position + Vector3.up * 0.5f, Vector3.zero, -1, 300f);
                fetches.Remove(kv.Key);
            }
        }
        if (!BaitConfig.LootFetch) return;

        // new jobs: one per idle animal following an owner who has fetch on
        foreach (var lt in Live.Values)
        {
            if (fetches.ContainsKey(lt.EntityId) || lt.Hold || lt.Guard) continue;
            var e = world.GetEntity(lt.EntityId) as EntityAnimal;
            var o = world.GetEntity(lt.OwnerEntityId) as EntityPlayer;
            if (e == null || o == null || e.IsDead() || o.IsDead() || o.AttachedToEntity != null || e.GetAttackTarget() != null) continue;
            if (PGet(lt.OwnerKey, "fetch") != "1") continue;
            var rec = Find(lt.RecordId);
            if (rec == null || rec.Tether) continue;
            Vector3 dummy;
            if (ScoutGoal(lt.EntityId, out dummy)) continue;
            float range = Mathf.Max(3f, BaitConfig.FetchRange);
            fetchTmp.Clear();
            world.GetEntitiesInBounds(typeof(EntityItem), new Bounds(o.position, new Vector3(range * 2f, 8f, range * 2f)), fetchTmp);
            EntityItem best = null; float bestD = float.MaxValue;
            foreach (var en in fetchTmp)
            {
                var it = en as EntityItem;
                if (it == null || it.IsDead() || it.itemClass == null || it.itemStack == null || it.itemStack.IsEmpty()) continue;
                if (BaitCheck.IsBait(it.itemClass.GetItemName())) continue;
                if (it.OwnerId != -1 && world.GetEntity(it.OwnerId) is EntityPlayer) continue;   // someone dropped or threw it
                float d = (it.position - o.position).magnitude;
                if (d > range || d < 2.5f || d >= bestD) continue;
                if (Taken(it.entityId) || NearOtherPlayer(world, it.position, o)) continue;
                best = it; bestD = d;
            }
            fetchTmp.Clear();
            if (best != null) fetches[lt.EntityId] = new Fetch { ItemId = best.entityId, Owner = o.entityId, Until = now + 20f };
        }
    }

    static bool Taken(int itemId) { foreach (var f in fetches.Values) if (f.ItemId == itemId && f.Carry == null) return true; return false; }

    static bool NearOtherPlayer(World world, Vector3 pos, EntityPlayer owner)
    {
        foreach (var p in world.Players.list)
            if (p != null && p != owner && !p.IsDead() && (p.position - pos).magnitude < 4f) return true;
        return false;
    }

    // ------------------------------------------------------------------ bosses need Feast Bait (like Alphas)
    // A boss is a creature whose entity class tags or name say so: PROJECT Z uses boss, bossMajor, bigBoss, miniboss,
    // smallboss, mediumBoss, hardBoss, ultraboss and boss<Name> tags.
    static readonly Dictionary<int, bool> bossCache = new Dictionary<int, bool>();
    public static bool IsBoss(EntityAlive z)
    {
        if (z == null) return false;
        bool b;
        if (bossCache.TryGetValue(z.entityClass, out b)) return b;
        b = false;
        try
        {
            string cls = ClassName(z) ?? "";
            if (cls.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) b = true;
            EntityClass ec;
            if (!b && EntityClass.list.TryGetValue(z.entityClass, out ec) && ec != null && ec.Properties != null && ec.Properties.Values.ContainsKey("Tags"))
                b = ec.Properties.Values["Tags"].IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        catch (Exception ex) { Dbg("boss check failed: " + ex.Message); }
        bossCache[z.entityClass] = b;
        return b;
    }

    // ------------------------------------------------------------------ per-player follow distance (1.16.0)
    // /thrall distance <blocks>|default: how close a player's followers stay. Saved per player (fd=), the server's
    // FollowDistance is the default, and PlayerFollowMin / PlayerFollowMax bound what players may pick.
    public static float FollowDistanceFor(int thrallEntityId)
    {
        LiveThrall lt;
        return Live.TryGetValue(thrallEntityId, out lt) ? FollowDistanceOf(lt.OwnerKey) : BaitConfig.FollowDistance;
    }

    public static float FollowDistanceOf(string key)
    {
        float v;
        string s = PGet(key, "fd");
        if (s != null && float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
            return Mathf.Clamp(v, Mathf.Max(1f, BaitConfig.PlayerFollowMin), Mathf.Max(BaitConfig.PlayerFollowMin, BaitConfig.PlayerFollowMax));
        return BaitConfig.FollowDistance;
    }

    static void DistanceCommand(int me, string key, string arg)
    {
        float lo = Mathf.Max(1f, BaitConfig.PlayerFollowMin), hi = Mathf.Max(lo, BaitConfig.PlayerFollowMax);
        string cur = PGet(key, "fd");
        if (arg == null)
        {
            Tell(me, "Follow distance: " + (cur ?? F(BaitConfig.FollowDistance) + " (server default)") + " blocks.   /thrall distance <" + F(lo) + "-" + F(hi) + ">|default   (also near = " + F(lo) + ", far = " + F(hi) + ")");
            return;
        }
        if (arg == "default" || arg == "reset" || arg == "off") { PSet(key, "fd", null); Tell(me, "Follow distance back to the server default, " + F(BaitConfig.FollowDistance) + " blocks."); return; }
        float v;
        if (arg == "near") v = lo;
        else if (arg == "far") v = hi;
        else if (arg == "mid") v = (lo + hi) / 2f;
        else if (!float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v))
        { Tell(me, "Usage: /thrall distance <" + F(lo) + "-" + F(hi) + ">|near|mid|far|default"); return; }
        v = Mathf.Clamp(v, lo, hi);
        PSet(key, "fd", v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture));
        Tell(me, "Your thralls now follow within " + F(v) + " blocks.");
    }

    // ------------------------------------------------------------------ ticks
    static void Batch4Second(World world, float now) { FetchTick(world, now); }
    static void Batch4Slow() { HungerTick(); }
}
