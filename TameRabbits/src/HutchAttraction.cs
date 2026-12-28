using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Rabbit Hutch attraction. Server only; clients just see ordinary wild rabbits.
//
// Every ScanSeconds the server looks for placed hutches near players. Each in-game hour, a hutch with a free rabbit
// slot and fewer than MaxRabbits wild rabbits around it has a ChancePerHour chance to attract one more:
//   - lure: a wild rabbit further out (up to LureRange) is picked, and its wandering is steered toward the hutch;
//   - spawn: if no rabbit is around to lure, a new wild rabbit appears on open ground MinDistance..Radius from it.
// Wild rabbits inside Radius get the hutch as their home, so their wandering keeps them around it.
public static class HutchAttraction
{
    sealed class Hutch
    {
        public Vector3i Pos;
        public ulong LastHour;
        public bool HasSpace;
        public int Near;
        public int Luring;
    }

    sealed class Lure
    {
        public Vector3i Hutch;
        public ulong StartHour;
    }

    const ulong LureGiveUpHours = 3;      // a lured rabbit that has not arrived after this many hours is let go
    const int SpawnMinPlayerDistance = 10; // never pop a rabbit in right next to a player

    static readonly Dictionary<Vector3i, Hutch> hutches = new Dictionary<Vector3i, Hutch>();
    static readonly Dictionary<int, Lure> lured = new Dictionary<int, Lure>();       // entity id -> walking to hutch
    static readonly Dictionary<int, Vector3i> homed = new Dictionary<int, Vector3i>(); // entity id -> home hutch
    static readonly HashSet<Vector3i> seen = new HashSet<Vector3i>();
    static readonly Dictionary<Vector3i, TileEntityCollector> seenTe = new Dictionary<Vector3i, TileEntityCollector>();
    static readonly List<Entity> found = new List<Entity>();
    static readonly List<EntityAlive> rabbits = new List<EntityAlive>();
    static readonly List<Vector3i> dropHutches = new List<Vector3i>();
    static readonly List<int> dropIds = new List<int>();
    static readonly System.Random rng = new System.Random();
    static float nextScan;

    // Gives every rabbit this mod kept or lured its normal wandering back (settings reload).
    public static void ReleaseAll()
    {
        World world = GameManager.Instance?.World;
        if (world == null) return;
        dropHutches.Clear();
        dropHutches.AddRange(hutches.Keys);
        foreach (var pos in dropHutches) Release(world, pos);
    }

    public static void Reset()
    {
        BaitThralls.Find();
        hutches.Clear();
        lured.Clear();
        homed.Clear();
        nextScan = 0f;
    }

    // ---------------------------------------------------------------- update loop

    public static void Tick()
    {
        if (!HutchConfig.Enabled || HutchConfig.HutchBlockTypes.Count == 0) return;
        float now = Time.time;
        if (now < nextScan) return;
        nextScan = now + HutchConfig.ScanSeconds;

        World world = GameManager.Instance?.World;
        if (world == null || world.Players.list.Count == 0) return;
        FindHutches(world);
        ulong hour = world.worldTime / 1000UL;

        // Hutches no player is near any more: let their rabbits go.
        dropHutches.Clear();
        foreach (var pos in hutches.Keys) if (!seen.Contains(pos)) dropHutches.Add(pos);
        foreach (var pos in dropHutches) { Release(world, pos); hutches.Remove(pos); }

        foreach (var pos in seen)
        {
            if (!hutches.TryGetValue(pos, out Hutch h))
            {
                h = new Hutch { Pos = pos, LastHour = hour };   // first roll an hour after it is found
                hutches[pos] = h;
            }
            try { Step(world, h, seenTe[pos], hour); }
            catch (Exception e) { Log.Warning(AzraelTameRabbits.Tag + " hutch at " + pos + " failed: " + e.Message); }
        }
        CleanLured(world, hour);
    }

    static void Step(World world, Hutch h, TileEntityCollector te, ulong hour)
    {
        h.HasSpace = !HutchConfig.NeedFreeSpace || HasFreeRabbitSlot(te);
        bool newHour = hour != h.LastHour;
        h.LastHour = hour;
        if (!h.HasSpace)
        {
            Release(world, h.Pos);
            h.Near = 0;
            h.Luring = 0;
            return;
        }

        Vector3 center = h.Pos.ToVector3() + new Vector3(0.5f, 0f, 0.5f);
        int reach = Math.Max(HutchConfig.Radius, HutchConfig.LureRange);
        WildRabbitsAround(world, center, reach);

        float r2 = HutchConfig.Radius * (float)HutchConfig.Radius;
        EntityAlive lureCandidate = null;
        float lureBest = float.MaxValue;
        int near = 0;
        foreach (EntityAlive rabbit in rabbits)
        {
            float d2 = DistXZ2(rabbit.position, center);
            if (d2 <= r2)
            {
                near++;
                rabbit.setHomeArea(h.Pos, HutchConfig.Radius);
                homed[rabbit.entityId] = h.Pos;
                lured.Remove(rabbit.entityId);   // arrived
            }
            else if (!lured.ContainsKey(rabbit.entityId) && !homed.ContainsKey(rabbit.entityId) && d2 < lureBest)
            {
                lureBest = d2;
                lureCandidate = rabbit;
            }
        }
        int luring = 0;
        foreach (var kv in lured) if (kv.Value.Hutch == h.Pos) luring++;
        h.Near = near;
        h.Luring = luring;

        if (!newHour || near + luring >= HutchConfig.MaxRabbits) return;
        if (rng.NextDouble() * 100.0 >= HutchConfig.ChancePerHour) return;

        if (lureCandidate != null && HutchConfig.LureRange > HutchConfig.Radius)
        {
            lured[lureCandidate.entityId] = new Lure { Hutch = h.Pos, StartHour = hour };
            lureCandidate.setHomeArea(h.Pos, HutchConfig.Radius);
            homed[lureCandidate.entityId] = h.Pos;
            h.Luring++;
            if (HutchConfig.LogActions)
                Log.Out(AzraelTameRabbits.Tag + " hutch at " + h.Pos + " lures rabbit " + lureCandidate.entityId + " from "
                    + Mathf.Sqrt(lureBest).ToString("0") + " m.");
            return;
        }
        Spawn(world, h, center);
    }

    static void Spawn(World world, Hutch h, Vector3 center)
    {
        if (HutchConfig.SpawnClassId == 0) return;
        if (!world.GetRandomSpawnPositionMinMaxToPosition(center, HutchConfig.MinDistance, HutchConfig.Radius,
                SpawnMinPlayerDistance, false, out Vector3 pos, -1, true, 30))
        {
            if (HutchConfig.LogActions) Log.Out(AzraelTameRabbits.Tag + " hutch at " + h.Pos + ": no open ground found for a rabbit this hour.");
            return;
        }
        Entity e = EntityFactory.CreateEntity(HutchConfig.SpawnClassId, pos, new Vector3(0f, (float)(rng.NextDouble() * 360.0), 0f));
        if (e == null) return;
        // Same as a rabbit the biome spawner made: it despawns when every player has left, and the hutch attracts
        // new ones when someone comes back. Chunk key 0 / hash 0 belongs to no biome spawn group, so nothing is
        // counted against the area's own animal spawns.
        e.SetSpawnerSource(EnumSpawnerSource.Biome, 0L, 0);
        world.SpawnEntityInWorld(e);
        if (e is EntityAlive ea)
        {
            ea.setHomeArea(h.Pos, HutchConfig.Radius);
            homed[ea.entityId] = h.Pos;
        }
        h.Near++;
        if (HutchConfig.LogActions)
            Log.Out(AzraelTameRabbits.Tag + " hutch at " + h.Pos + " spawned a rabbit " + Mathf.Sqrt(DistXZ2(pos, center)).ToString("0") + " m away.");
    }

    // ---------------------------------------------------------------- wandering (Harmony postfix on EAIWander)

    // A lured rabbit's next wander step goes toward its hutch instead of anywhere.
    public static void SteerWander(EAIWander wander, ref bool result)
    {
        if (!result || lured.Count == 0) return;
        EntityAlive rabbit = wander.theEntity;
        if (rabbit == null || !lured.TryGetValue(rabbit.entityId, out Lure lure)) return;
        Vector3 target = lure.Hutch.ToVector3() + new Vector3(0.5f, 0f, 0.5f);
        float keep = HutchConfig.Radius * 0.6f;
        if (DistXZ2(rabbit.position, target) <= keep * keep) return;
        Vector3 step = RandomPositionGenerator.CalcTowards(rabbit, 6, 20, 6, target);
        if (step.y != 0f) wander.position = step;
    }

    // ---------------------------------------------------------------- helpers

    // Every placed hutch within PlayerRange of a living player.
    static void FindHutches(World world)
    {
        seen.Clear();
        seenTe.Clear();
        int range = HutchConfig.PlayerRange;
        float range2 = range * (float)range;
        int chunkRange = (range + 15) / 16;
        foreach (EntityPlayer player in world.Players.list)
        {
            if (player == null || !player.Spawned || player.IsDead()) continue;
            int pcx = World.toChunkXZ(Utils.Fastfloor(player.position.x));
            int pcz = World.toChunkXZ(Utils.Fastfloor(player.position.z));
            for (int cx = pcx - chunkRange; cx <= pcx + chunkRange; cx++)
            for (int cz = pcz - chunkRange; cz <= pcz + chunkRange; cz++)
            {
                if (!(world.GetChunkSync(cx, cz) is Chunk chunk)) continue;
                var tes = chunk.GetTileEntities();
                if (tes == null || tes.list.Count == 0) continue;
                foreach (TileEntity te in tes.list)
                {
                    if (!(te is TileEntityCollector col)) continue;
                    if (!HutchConfig.HutchBlockTypes.Contains(te.blockValue.type)) continue;
                    Vector3i pos = te.ToWorldPos();
                    if (seen.Contains(pos)) continue;
                    if (DistXZ2(pos.ToVector3(), player.position) > range2) continue;
                    seen.Add(pos);
                    seenTe[pos] = col;
                }
            }
        }
    }

    // A rabbit slot that is empty or not full yet.
    static bool HasFreeRabbitSlot(TileEntityCollector te)
    {
        ItemStack[] slots = te.CatalystSlots;
        if (slots == null) return false;
        for (int i = 0; i < slots.Length; i++)
        {
            ItemStack s = slots[i];
            if (s == null || s.IsEmpty()) return true;
            ItemClass ic = ItemClass.GetForId(s.itemValue.type);
            if (ic != null && s.count < ic.Stacknumber.Value) return true;
        }
        return false;
    }

    static void WildRabbitsAround(World world, Vector3 center, int reach)
    {
        rabbits.Clear();
        found.Clear();
        var bounds = new Bounds(center, new Vector3(reach * 2f, 80f, reach * 2f));
        world.GetEntitiesInBounds(typeof(EntityAlive), bounds, found);
        float reach2 = reach * (float)reach;
        foreach (Entity e in found)
        {
            if (!(e is EntityAlive ea) || ea.IsDead() || ea.IsDespawned) continue;
            if (!HutchConfig.WildRabbitClasses.Contains(ea.entityClass)) continue;
            if (BaitThralls.IsThrall(ea.entityId)) continue;   // a Bait thrall rabbit follows its owner, leave it alone
            if (DistXZ2(ea.position, center) > reach2) continue;
            rabbits.Add(ea);
        }
        found.Clear();
    }

    // Lured rabbits that are gone, or took too long, stop being lured.
    static void CleanLured(World world, ulong hour)
    {
        dropIds.Clear();
        foreach (var kv in lured)
        {
            Entity e = world.GetEntity(kv.Key);
            if (e == null || e.IsDead() || !hutches.ContainsKey(kv.Value.Hutch) || hour - kv.Value.StartHour >= LureGiveUpHours)
                dropIds.Add(kv.Key);
        }
        foreach (int id in dropIds)
        {
            lured.Remove(id);
            if (world.GetEntity(id) is EntityAlive ea && homed.TryGetValue(id, out Vector3i hp)
                && DistXZ2(ea.position, hp.ToVector3()) > HutchConfig.Radius * (float)HutchConfig.Radius)
            {
                ea.detachHome();
                homed.Remove(id);
            }
        }
        dropIds.Clear();
        foreach (var kv in homed) if (world.GetEntity(kv.Key) == null) dropIds.Add(kv.Key);
        foreach (int id in dropIds) homed.Remove(id);
    }

    // The rabbits this hutch kept or was luring go back to wandering anywhere.
    static void Release(World world, Vector3i hutch)
    {
        dropIds.Clear();
        foreach (var kv in homed) if (kv.Value == hutch) dropIds.Add(kv.Key);
        foreach (int id in dropIds)
        {
            homed.Remove(id);
            lured.Remove(id);
            if (world.GetEntity(id) is EntityAlive ea && ea.hasHome() && ea.getHomePosition().position == hutch) ea.detachHome();
        }
    }

    static float DistXZ2(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x, dz = a.z - b.z;
        return dx * dx + dz * dz;
    }

    public static string Status()
    {
        var sb = new StringBuilder(HutchConfig.Describe());
        if (!HutchConfig.Enabled) return sb.ToString();
        if (hutches.Count == 0) { sb.Append("\nNo Rabbit Hutch near a player right now."); return sb.ToString(); }
        foreach (var h in hutches.Values)
        {
            sb.Append("\nHutch at ").Append(h.Pos).Append(": ");
            if (!h.HasSpace) { sb.Append("rabbit slots full, not attracting."); continue; }
            sb.Append(h.Near).Append(" wild rabbit(s) around, ").Append(h.Luring).Append(" on the way.");
        }
        return sb.ToString();
    }
}

// Optional: with Zombie and Animal Bait installed, rabbits that are someone's thrall are never counted, kept or lured.
// Found by name at runtime, so Tame Rabbits does not need Bait.
static class BaitThralls
{
    static Func<int, bool> isThrall;

    public static void Find()
    {
        isThrall = null;
        try
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != "AzraelBait") continue;
                var m = asm.GetType("Thralls")?.GetMethod("IsThrall", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static,
                    null, new[] { typeof(int) }, null);
                if (m != null && m.ReturnType == typeof(bool)) isThrall = (Func<int, bool>)Delegate.CreateDelegate(typeof(Func<int, bool>), m);
            }
        }
        catch (Exception e) { Log.Warning(AzraelTameRabbits.Tag + " could not look up Bait thralls: " + e.Message); }
    }

    public static bool IsThrall(int entityId)
    {
        if (isThrall == null) return false;
        try { return isThrall(entityId); }
        catch { return false; }
    }
}
