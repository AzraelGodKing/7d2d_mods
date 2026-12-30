using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzraelSmartBoxes.BigMagicBox;

// One sort run per closed magic box. A run waits SettleSeconds, then walks the crates in range (the closer's own
// padlocked crates first, then nearest first) and tops up every crate that already holds an item from the box.
// Crates that are open, or were closed a moment ago, are retried about once a second for BusyWaitSeconds.
public sealed class MagicRun
{
    public Vector3i Pos;
    public MagicCloser Closer;
    public int EntityId;
    public bool HadItems;
    public int Range;
    public string RangeSource;
    public float Delay;
    public float NextAt;
    public float GiveUpAt;
    public List<Vector3i> Targets;
    public int Index;
    public readonly List<Vector3i> Busy = new List<Vector3i>();
    public int Stacks;
    public int Crates;
    public float NextSoundAt;
}

public static class MagicSorter
{
    const float ForcedQuietSeconds = 60f;
    const float RetryEvery = 1f;
    const float SweepEvery = 60f;
    const int MaxColumns = 9, MinColumns = 5, MaxRows = 10;

    // Set by the LockManager.UnlockRequestServer patch while the server force-closes a container.
    public static bool InForcedUnlock;

    static readonly Dictionary<Vector3i, MagicRun> runs = new Dictionary<Vector3i, MagicRun>();
    // Container position -> time until which nothing is written into it (it was just closed).
    static readonly Dictionary<Vector3i, float> quietUntil = new Dictionary<Vector3i, float>();
    static readonly List<(float at, Vector3i pos, string clip)> sounds = new List<(float, Vector3i, string)>();
    static readonly List<Vector3i> scratch = new List<Vector3i>();
    static float nextSweep;

    public static int ActiveRuns => runs.Count;

    public static void Reset()
    {
        runs.Clear();
        quietUntil.Clear();
        sounds.Clear();
        nextSweep = 0f;
    }

    // ---------------------------------------------------------------- hooks

    public static void OnContainerClosed(TEFeatureStorage st, int entityId)
    {
        Vector3i pos = st.ToWorldPos();
        float now = Time.time;
        bool forced = InForcedUnlock;
        quietUntil[pos] = now + (forced ? ForcedQuietSeconds : MagicConfig.SettleSeconds);

        MagicBlockDef def = MagicBlocks.At(pos);
        if (def == null) return;
        if (forced)
        {
            // The player's game may still send its old copy of this box: sorting now could duplicate items.
            MagicConfig.DebugLog("box at " + pos + " was force-closed, not sorting");
            return;
        }
        TileEntityComposite comp = st.Parent;
        if (comp == null || comp.Owner == null || !st.ItemGrid.PlayerOwned)
        {
            MagicConfig.DebugLog("box at " + pos + " was not placed by a player, not sorting");
            return;
        }
        var ppd = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(entityId);
        if (ppd == null) return;

        World world = GameManager.Instance.World;
        var player = world.GetEntity(entityId) as EntityPlayer;
        var closer = new MagicCloser { Player = ppd };
        if (player != null && player.Party != null)
        {
            foreach (var member in player.Party.MemberList)
            {
                var mp = member != null ? GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(member.entityId) : null;
                if (mp != null) closer.Party.Add(mp);
            }
        }

        bool hasItems = CountMovable(st.ItemGrid) > 0;
        if (!MagicClaims.IsFriendly(world, pos, closer))
        {
            if (hasItems) MagicTell.Player(entityId, "I only work inside your land claim or an ally's. Nothing moved.", "ui_denied");
            MagicConfig.DebugLog("box at " + pos + " closed by " + Name(ppd) + " outside a friendly claim");
            return;
        }

        int range = MagicRanges.Resolve(comp, def, player, ppd, out string source);
        float delay = PlayerNumber(player, MagicConfig.DelayCvar);
        if (delay <= 0f) delay = def.Delay >= 0f ? def.Delay : MagicConfig.DefaultDelay;

        runs[pos] = new MagicRun
        {
            Pos = pos,
            Closer = closer,
            EntityId = entityId,
            HadItems = hasItems,
            Range = range,
            RangeSource = source,
            Delay = Mathf.Max(0f, delay),
            NextAt = now + MagicConfig.SettleSeconds,
            GiveUpAt = now + MagicConfig.SettleSeconds + MagicConfig.BusyWaitSeconds,
        };
        MagicConfig.DebugLog("box at " + pos + " closed by " + Name(ppd) + ": range " + range + " m (" + source + ")");
    }

    public static void OnContainerOpening(TEFeatureStorage st, int entityId)
    {
        Vector3i pos = st.ToWorldPos();
        MagicBlockDef def = MagicBlocks.At(pos);
        if (def == null) return;
        if (runs.Remove(pos)) MagicConfig.DebugLog("box at " + pos + " opened, sort stopped");
        GrowForOwner(st, def, entityId);
    }

    // ---------------------------------------------------------------- update loop

    public static void Tick()
    {
        float now = Time.time;
        if (now >= nextSweep)
        {
            nextSweep = now + SweepEvery;
            scratch.Clear();
            foreach (var kv in quietUntil) if (now >= kv.Value) scratch.Add(kv.Key);
            foreach (var p in scratch) quietUntil.Remove(p);
        }

        for (int i = sounds.Count - 1; i >= 0; i--)
        {
            if (now < sounds[i].at) continue;
            PlaySound(sounds[i].pos, sounds[i].clip);
            sounds.RemoveAt(i);
        }

        if (runs.Count == 0) return;
        scratch.Clear();
        foreach (var kv in runs) if (now >= kv.Value.NextAt) scratch.Add(kv.Key);
        foreach (var p in scratch)
        {
            if (!runs.TryGetValue(p, out MagicRun run)) continue;
            bool finished;
            try { finished = Step(run, now); }
            catch (Exception e)
            {
                Log.Warning(AzraelBigMagicBox.Tag + " sorting at " + p + " failed: " + e);
                finished = true;
            }
            if (finished) runs.Remove(p);
        }
    }

    // true = the run is over.
    static bool Step(MagicRun run, float now)
    {
        World world = GameManager.Instance.World;
        TEFeatureStorage box = StorageAt(world, run.Pos);
        if (box == null || MagicBlocks.At(run.Pos) == null) return true;      // box gone
        if (LockManager.Instance.IsLockedServer(box)) return true;            // someone opened it
        if (IsQuiet(run.Pos, now)) { run.NextAt = now + 0.5f; return false; }

        if (run.Targets == null) run.Targets = FindCrates(world, run);

        HashSet<int> wanted = MovableTypes(box.ItemGrid);
        bool boxChanged = false;
        try
        {
            while (run.Index < run.Targets.Count && wanted.Count > 0)
            {
                Vector3i at = run.Targets[run.Index++];
                TEFeatureStorage crate = StorageAt(world, at);
                if (crate == null || !HoldsAnyOf(crate.ItemGrid, wanted)) continue;

                switch (Check(world, at, crate, run, now))
                {
                    case CrateCheck.No:
                        continue;
                    case CrateCheck.Busy:
                        if (!run.Busy.Contains(at)) run.Busy.Add(at);
                        continue;
                }

                int moved = Transfer(box, crate);
                if (moved == 0) continue;
                crate.SetModified();
                boxChanged = true;
                run.Stacks += moved;
                run.Crates++;
                QueueCrateSound(at, crate, run, now);
                wanted = MovableTypes(box.ItemGrid);
                MagicConfig.DebugLog("  " + moved + " stack(s) into " + at);

                if (run.Delay > 0f)
                {
                    run.NextAt = now + run.Delay;
                    return false;
                }
            }
        }
        finally
        {
            // Mark the box saved even if something threw, so a restart can't bring back items already handed out.
            if (boxChanged) box.SetModified();
        }

        bool leftovers = CountMovable(box.ItemGrid) > 0;
        if (run.Busy.Count > 0 && leftovers && now < run.GiveUpAt)
        {
            run.Targets = new List<Vector3i>(run.Busy);
            run.Busy.Clear();
            run.Index = 0;
            run.NextAt = now + RetryEvery;
            return false;
        }

        MagicConfig.DebugLog("box at " + run.Pos + " done: " + run.Stacks + " stack(s) into " + run.Crates + " crate(s)"
            + (run.Busy.Count > 0 ? ", gave up on " + run.Busy.Count + " crate(s) in use" : ""));
        if (run.HadItems) MagicTell.Player(run.EntityId, Summary(run, leftovers));
        return true;
    }

    static string Summary(MagicRun run, bool leftovers)
    {
        string reach = " (range " + run.Range + " m)";
        if (run.Crates == 0)
        {
            if (run.Busy.Count > 0)
                return "Nothing moved: the crates for these items were in use. Close me again to retry.";
            return "Nothing moved: no crate within " + run.Range + " m holds these items. Put one of an item in the crate where it should live.";
        }
        string done = "Sorted " + run.Stacks + (run.Stacks == 1 ? " stack" : " stacks") + " into " + run.Crates + (run.Crates == 1 ? " crate" : " crates");
        return leftovers ? done + ". Items with no home stay in me." + reach : done + ". All sorted!" + reach;
    }

    // ---------------------------------------------------------------- crates

    enum CrateCheck { Yes, No, Busy }

    static CrateCheck Check(World world, Vector3i at, TEFeatureStorage crate, MagicRun run, float now)
    {
        if (at == run.Pos || MagicBlocks.At(at) != null) return CrateCheck.No;   // never into another magic box
        TileEntityComposite comp = crate.Parent;
        if (comp == null || comp.Owner == null || !crate.ItemGrid.PlayerOwned) return CrateCheck.No; // POI loot
        if (HasIgnoreWord(MagicRanges.LabelOf(comp))) return CrateCheck.No;
        var padlock = comp.GetFeature<TEFeatureLockable>();
        if (padlock != null && padlock.IsLocked() && !padlock.IsUserAllowed(run.Closer.Player.PrimaryId)) return CrateCheck.No;
        if (!MagicClaims.IsFriendly(world, at, run.Closer)) return CrateCheck.No;
        if (LockManager.Instance.IsLockedServer(crate) || IsQuiet(at, now)) return CrateCheck.Busy;
        return CrateCheck.Yes;
    }

    static List<Vector3i> FindCrates(World world, MagicRun run)
    {
        int r = run.Range;
        int r2 = r * r;
        Vector3i o = run.Pos;
        var found = new List<(int d2, bool mine, Vector3i pos)>();
        for (int cx = (o.x - r) >> 4; cx <= (o.x + r) >> 4; cx++)
        {
            for (int cz = (o.z - r) >> 4; cz <= (o.z + r) >> 4; cz++)
            {
                var chunk = world.GetChunkSync(cx, cz) as Chunk;
                var tes = chunk?.GetTileEntities();
                if (tes == null) continue;
                foreach (TileEntity te in tes.list)
                {
                    if (!(te is TileEntityComposite comp) || comp.GetFeature<TEFeatureStorage>() == null) continue;
                    Vector3i p = te.ToWorldPos();
                    int dx = p.x - o.x, dy = p.y - o.y, dz = p.z - o.z;
                    int d2 = dx * dx + dy * dy + dz * dz;
                    if (d2 > r2) continue;
                    var padlock = comp.GetFeature<TEFeatureLockable>();
                    bool mine = padlock != null && padlock.IsLocked() && padlock.IsOwner(run.Closer.Player.PrimaryId);
                    found.Add((d2, mine, p));
                }
            }
        }
        // The closer's own padlocked crates (their private stash) first, then nearest first.
        found.Sort((a, b) => a.mine != b.mine ? (a.mine ? -1 : 1) : a.d2.CompareTo(b.d2));
        var list = new List<Vector3i>(found.Count);
        foreach (var f in found) list.Add(f.pos);
        return list;
    }

    static bool HasIgnoreWord(string label)
    {
        if (string.IsNullOrEmpty(label) || MagicConfig.IgnoreLabels.Count == 0) return false;
        int start = -1;
        for (int i = 0; i <= label.Length; i++)
        {
            bool word = i < label.Length && char.IsLetterOrDigit(label[i]);
            if (word && start < 0) start = i;
            else if (!word && start >= 0)
            {
                if (MagicConfig.IgnoreLabels.Contains(label.Substring(start, i - start))) return true;
                start = -1;
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- moving items

    // Moves every unlocked stack of the box whose item the crate already holds. Returns how many box slots changed.
    static int Transfer(TEFeatureStorage box, TEFeatureStorage crate)
    {
        ItemStackGrid from = box.ItemGrid, to = crate.ItemGrid;
        bool oldBox = box.isReading, oldCrate = crate.isReading;
        // isReading stops a network update per slot; the run sends each container once with SetModified.
        box.isReading = true;
        crate.isReading = true;
        bool ok = false;
        try
        {
            int changed = 0;
            for (int i = 0; i < from.Length; i++)
            {
                ItemStack s = from[i];
                if (s == null || s.IsEmpty() || from.IsSlotLocked(i) || !Holds(to, s.itemValue.type)) continue;
                ItemValue value = s.itemValue.Clone();
                int count = s.count;
                int left = Insert(to, value, count);
                if (left == count) continue;
                from.SetItem(i, left > 0 ? new ItemStack(value.Clone(), left) : null);
                changed++;
            }
            ok = true;
            return changed;
        }
        finally
        {
            box.isReading = oldBox;
            crate.isReading = oldCrate;
            if (!ok) { box.SetModified(); crate.SetModified(); }
        }
    }

    // Tops up partial stacks first, then uses empty slots. Returns what did not fit.
    static int Insert(ItemStackGrid grid, ItemValue value, int count)
    {
        ItemClass ic = ItemClass.GetForId(value.type);
        int max = Math.Max(1, ic != null ? ic.Stacknumber.Value : 1);
        var probe = new ItemStack(value, count);
        if (max > 1)
        {
            for (int i = 0; i < grid.Length && count > 0; i++)
            {
                ItemStack s = grid[i];
                if (s.IsEmpty() || grid.IsSlotLocked(i)) continue;
                if (!s.CanStackPartlyWith(probe, out int room) || room <= 0) continue;
                int add = Math.Min(room, count);
                grid.SetItem(i, new ItemStack(s.itemValue.Clone(), s.count + add));
                count -= add;
                probe.count = count;
            }
        }
        for (int i = 0; i < grid.Length && count > 0; i++)
        {
            if (!grid[i].IsEmpty() || grid.IsSlotLocked(i)) continue;
            int put = Math.Min(max, count);
            grid.SetItem(i, new ItemStack(value.Clone(), put));
            count -= put;
        }
        return count;
    }

    static HashSet<int> MovableTypes(ItemStackGrid g)
    {
        var set = new HashSet<int>();
        for (int i = 0; i < g.Length; i++)
            if (!g[i].IsEmpty() && !g.IsSlotLocked(i)) set.Add(g[i].itemValue.type);
        return set;
    }

    static bool HoldsAnyOf(ItemStackGrid g, HashSet<int> types)
    {
        for (int i = 0; i < g.Length; i++)
            if (!g[i].IsEmpty() && types.Contains(g[i].itemValue.type)) return true;
        return false;
    }

    static bool Holds(ItemStackGrid g, int type)
    {
        for (int i = 0; i < g.Length; i++)
            if (!g[i].IsEmpty() && g[i].itemValue.type == type) return true;
        return false;
    }

    static int CountMovable(ItemStackGrid g)
    {
        int n = 0;
        for (int i = 0; i < g.Length; i++)
            if (!g[i].IsEmpty() && !g.IsSlotLocked(i)) n++;
        return n;
    }

    // ---------------------------------------------------------------- box size

    // When its owner opens it, a box grows to the owner's slots cvar (or the block's MagicSorterSlots), in place.
    static void GrowForOwner(TEFeatureStorage st, MagicBlockDef def, int entityId)
    {
        TileEntityComposite comp = st.Parent;
        var ppd = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(entityId);
        if (comp == null || comp.Owner == null || ppd == null || !comp.Owner.Equals(ppd.PrimaryId)) return;

        var player = GameManager.Instance.World.GetEntity(entityId) as EntityPlayer;
        int want = (int)Math.Round(PlayerNumber(player, MagicConfig.SlotsCvar));
        if (want <= 0) want = def.Slots;
        if (want <= 0) return;

        Vector2i shape = ShapeFor(want);
        ItemStackGrid grid = st.ItemGrid;
        int have = grid.Length;
        int target = shape.x * shape.y;
        if (target == have && grid.ContainerSize == shape) return;
        if (target < have && !MagicConfig.AllowShrink) return;

        List<ItemStack> overflow;
        st.isReading = true;
        try { overflow = grid.Resize(shape); }
        finally { st.isReading = false; }

        if (overflow != null && overflow.Count > 0)
        {
            Vector3 drop = st.ToWorldPos().ToVector3() + new Vector3(0.5f, 1.4f, 0.5f);
            GameManager.Instance.DropContentInLootContainerServer(-1, "DroppedLootContainer", drop, overflow.ToArray(), true);
        }
        st.SetModified();
        MagicConfig.DebugLog("box at " + st.ToWorldPos() + " resized to " + shape.x + "x" + shape.y + " for its owner");
    }

    // Columns 5-9 (the loot window draws at most 9 x 10). Least wasted slots wins; on a tie, 6+ columns (the
    // window's lock/sort buttons need them) and then wider.
    public static Vector2i ShapeFor(int slots)
    {
        slots = Mathf.Clamp(slots, 1, MaxColumns * MaxRows);
        Vector2i best = new Vector2i(MaxColumns, MaxRows);
        int bestTotal = int.MaxValue;
        for (int cols = MinColumns; cols <= MaxColumns; cols++)
        {
            int rows = (slots + cols - 1) / cols;
            if (rows > MaxRows) continue;
            int total = cols * rows;
            bool better = total < bestTotal
                || (total == bestTotal && (best.x < 6 && cols >= 6 || (best.x >= 6) == (cols >= 6) && cols > best.x));
            if (better) { best = new Vector2i(cols, rows); bestTotal = total; }
        }
        return best;
    }

    // ---------------------------------------------------------------- helpers

    static void QueueCrateSound(Vector3i at, TEFeatureStorage crate, MagicRun run, float now)
    {
        if (!MagicConfig.PlaySounds || string.IsNullOrEmpty(crate.lootListName)) return;
        var lc = LootContainer.GetLootContainer(crate.lootListName, false);
        if (lc == null) return;
        float t = Mathf.Max(now, run.NextSoundAt);
        run.NextSoundAt = t + MagicConfig.SoundSpacing;
        AddSound(t, at, lc.soundOpen);
        AddSound(t + 0.4f, at, lc.soundClose);
    }

    static void AddSound(float at, Vector3i pos, string clip)
    {
        if (string.IsNullOrEmpty(clip) || clip == "silencefiller") return;
        sounds.Add((at, pos, clip));
    }

    static void PlaySound(Vector3i pos, string clip)
    {
        GameManager.Instance.PlaySoundAtPositionServer(pos.ToVector3() + new Vector3(0.5f, 0.5f, 0.5f), clip,
            AudioRolloffMode.Logarithmic, MagicConfig.SoundDistance, -1, MagicConfig.SoundVolume);
    }

    static bool IsQuiet(Vector3i pos, float now)
    {
        if (!quietUntil.TryGetValue(pos, out float until)) return false;
        if (now < until) return true;
        quietUntil.Remove(pos);
        return false;
    }

    public static TEFeatureStorage StorageAt(World world, Vector3i pos)
    {
        return (world.GetTileEntity(pos) as TileEntityComposite)?.GetFeature<TEFeatureStorage>();
    }

    static float PlayerNumber(EntityPlayer player, string cvar)
    {
        if (player == null || string.IsNullOrEmpty(cvar)) return 0f;
        float v = player.Buffs.GetCustomVar(cvar);
        return v > 0f ? v : 0f;
    }

    static string Name(PersistentPlayerData ppd) => ppd?.PlayerName?.DisplayName ?? "?";
}
