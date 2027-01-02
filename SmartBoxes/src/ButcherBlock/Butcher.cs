using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace AzraelSmartBoxes.ButcherBlock;

// One batch per closed Butcher Block: every SecondsPerAnimal the server takes one chicken out of the box and puts
// its meat, feathers and bone in. Opening the box pauses it (the batch ends; closing it again starts a new one).
public sealed class ButcherRun
{
    public Vector3i Pos;
    public int EntityId;
    public string PlayerName;
    public float NextAt;
    public int Done;
    public int Started;
    public string Noun = "animal";
    public readonly Dictionary<int, int> Made = new Dictionary<int, int>();
}

public static class Butcher
{
    const float SettleSeconds = 1f;          // the closing client's last slot writes arrive first
    const float ForcedQuietSeconds = 60f;    // after a forced close the client may still send its old copy
    static readonly FastTags<TagGroup.Global> harvestTags = FastTags<TagGroup.Global>.Parse(ButcherConfig.HarvestTag);
    static readonly System.Random rng = new System.Random();

    public static bool InForcedUnlock;

    static readonly Dictionary<Vector3i, ButcherRun> runs = new Dictionary<Vector3i, ButcherRun>();
    static readonly Dictionary<Vector3i, float> quietUntil = new Dictionary<Vector3i, float>();
    static readonly List<Vector3i> scratch = new List<Vector3i>();

    public static void Reset()
    {
        runs.Clear();
        quietUntil.Clear();
    }

    // ---------------------------------------------------------------- hooks

    public static void OnContainerClosed(TEFeatureStorage st, int entityId)
    {
        Vector3i pos = st.ToWorldPos();
        if (!IsButcherBlock(pos)) return;
        float now = Time.time;
        if (InForcedUnlock)
        {
            quietUntil[pos] = now + ForcedQuietSeconds;
            return;
        }
        TileEntityComposite comp = st.Parent;
        if (comp == null || comp.Owner == null || !st.ItemGrid.PlayerOwned) return;

        int animals = CountAnimals(st.ItemGrid, out string noun);
        if (animals == 0) return;

        var ppd = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(entityId);
        runs[pos] = new ButcherRun
        {
            Pos = pos,
            EntityId = entityId,
            PlayerName = ppd?.PlayerName?.DisplayName ?? ("entity " + entityId),
            NextAt = now + SettleSeconds,
            Started = animals,
            Noun = noun,
        };
        Tell(entityId, "Butchering " + animals + " " + Plural(noun, animals) + "...");
    }

    public static void OnContainerOpening(TEFeatureStorage st, int entityId)
    {
        Vector3i pos = st.ToWorldPos();
        if (!runs.TryGetValue(pos, out ButcherRun run)) return;
        runs.Remove(pos);
        if (run.Done > 0) Finish(run, "paused: opened");
    }

    // ---------------------------------------------------------------- update loop

    public static void Tick()
    {
        if (runs.Count == 0) return;
        float now = Time.time;
        scratch.Clear();
        foreach (var kv in runs) if (now >= kv.Value.NextAt) scratch.Add(kv.Key);
        foreach (var p in scratch)
        {
            if (!runs.TryGetValue(p, out ButcherRun run)) continue;
            bool finished;
            try { finished = Step(run, now); }
            catch (Exception e)
            {
                Log.Warning(AzraelButcherBlock.Tag + " butchering at " + p + " failed: " + e);
                finished = true;
            }
            if (finished) runs.Remove(p);
        }
    }

    // true = the batch is over.
    static bool Step(ButcherRun run, float now)
    {
        World world = GameManager.Instance.World;
        TEFeatureStorage box = StorageAt(world, run.Pos);
        if (box == null || !IsButcherBlock(run.Pos)) return true;                     // block gone
        if (LockManager.Instance.IsLockedServer(box)) return true;                    // someone opened it
        if (quietUntil.TryGetValue(run.Pos, out float until))
        {
            if (now < until) { run.NextAt = now + 1f; return false; }
            quietUntil.Remove(run.Pos);
        }

        float mult = Multiplier(world, run.EntityId);
        bool allAtOnce = ButcherConfig.SecondsPerAnimal <= 0f;
        bool changed = false;
        string stop = null;
        bool oldReading = box.isReading;
        box.isReading = true;   // one network update for the whole step (SetModified below), not one per slot
        try
        {
            do
            {
                int slot = NextAnimalSlot(box.ItemGrid, out ButcherAnimal animal);
                if (slot < 0) { stop = "done"; break; }

                List<(int type, int count)> yield = Roll(animal, mult);
                if (!Fits(box.ItemGrid, slot, yield)) { stop = "full"; break; }

                ItemStack s = box.ItemGrid[slot];
                box.ItemGrid.SetItem(slot, s.count > 1 ? new ItemStack(s.itemValue.Clone(), s.count - 1) : ItemStack.Empty.Clone());
                foreach (var (type, count) in yield)
                {
                    int left = Insert(box.ItemGrid, new ItemValue(type), count);
                    if (left > 0)   // never expected (Fits checked), but never lose anything either
                        GameManager.Instance.ItemDropServer(new ItemStack(new ItemValue(type), left),
                            run.Pos.ToVector3() + new Vector3(0.5f, 1.5f, 0.5f), Vector3.zero);
                    run.Made.TryGetValue(type, out int had);
                    run.Made[type] = had + count;
                }
                run.Done++;
                changed = true;
            } while (allAtOnce);
        }
        finally
        {
            box.isReading = oldReading;
            if (changed) box.SetModified();
        }

        if (stop == null)
        {
            run.NextAt = now + ButcherConfig.SecondsPerAnimal;
            return false;
        }
        Finish(run, stop);
        return true;
    }

    // ---------------------------------------------------------------- yield

    // The closer's harvest bonus for butchering: perks (The Huntsman), buffs and armor, with a hunting knife's x1
    // as the base. The item in their hands is left out, so holding something else never changes the result.
    static float Multiplier(World world, int entityId)
    {
        float m = ButcherConfig.YieldMultiplier;
        if (ButcherConfig.UseWorldHarvestSetting) m *= XUiM_Recipes.HarvestingOutputModifier;
        if (ButcherConfig.UsePerks && world.GetEntity(entityId) is EntityPlayer player)
        {
            float perk = EffectManager.GetValue(PassiveEffects.HarvestCount, null, 1f, player, null, harvestTags,
                calcEquipment: true, calcHoldingItem: false);
            if (perk > 0f) m *= perk;
        }
        return m;
    }

    static List<(int, int)> Roll(ButcherAnimal animal, float mult)
    {
        var list = new List<(int, int)>();
        for (int i = 0; i < animal.Drops.Count; i++)
        {
            var d = animal.Drops[i];
            if (d.prob < 0.999f && rng.NextDouble() > d.prob) continue;
            int baseCount = rng.Next(d.minCount, d.maxCount + 1);
            int count = Mathf.FloorToInt(baseCount * mult + 0.0001f);
            if (count < 1 && baseCount > 0) count = 1;
            if (count > 0) list.Add((animal.DropTypes[i], count));
        }
        return list;
    }

    // ---------------------------------------------------------------- box contents

    // noun = "chicken" or "rabbit" when the box holds only that kind, else "animal".
    static int CountAnimals(ItemStackGrid g, out string noun)
    {
        int n = 0;
        noun = null;
        for (int i = 0; i < g.Length; i++)
        {
            ItemStack s = g[i];
            if (s == null || s.IsEmpty() || g.IsSlotLocked(i)) continue;
            if (!ButcherConfig.ByItem.TryGetValue(s.itemValue.type, out ButcherAnimal a)) continue;
            n += s.count;
            noun = noun == null || noun == a.Noun ? a.Noun : "animal";
        }
        noun = noun ?? "animal";
        return n;
    }

    static int NextAnimalSlot(ItemStackGrid g, out ButcherAnimal animal)
    {
        for (int i = 0; i < g.Length; i++)
        {
            ItemStack s = g[i];
            if (s == null || s.IsEmpty() || g.IsSlotLocked(i)) continue;
            if (ButcherConfig.ByItem.TryGetValue(s.itemValue.type, out animal)) return i;
        }
        animal = null;
        return -1;
    }

    // Would the yield fit once the chicken in animalSlot is gone? Plain resources only stack with the same type.
    static bool Fits(ItemStackGrid g, int animalSlot, List<(int type, int count)> yield)
    {
        int n = g.Length;
        var types = new int[n];
        var counts = new int[n];
        for (int i = 0; i < n; i++)
        {
            ItemStack s = g[i];
            if (i == animalSlot && s.count <= 1) continue;   // freed by this chicken
            if (s == null || s.IsEmpty()) continue;
            types[i] = s.itemValue.type;
            counts[i] = i == animalSlot ? s.count - 1 : s.count;
            if (g.IsSlotLocked(i)) types[i] = -1;
        }
        foreach (var (type, total) in yield)
        {
            int count = total;
            int max = StackMax(type);
            for (int i = 0; i < n && count > 0; i++)
            {
                if (types[i] != type || counts[i] >= max || !Stackable(g[i], type)) continue;
                int add = Math.Min(max - counts[i], count);
                counts[i] += add;
                count -= add;
            }
            for (int i = 0; i < n && count > 0; i++)
            {
                if (types[i] != 0 || counts[i] != 0 || g.IsSlotLocked(i)) continue;
                int put = Math.Min(max, count);
                types[i] = type;
                counts[i] = put;
                count -= put;
            }
            if (count > 0) return false;
        }
        return true;
    }

    // Tops up partial stacks first, then uses empty slots. Returns what did not fit.
    static int Insert(ItemStackGrid g, ItemValue value, int count)
    {
        int max = StackMax(value.type);
        for (int i = 0; i < g.Length && count > 0; i++)
        {
            ItemStack s = g[i];
            if (s == null || s.IsEmpty() || g.IsSlotLocked(i) || s.count >= max || !Stackable(s, value.type)) continue;
            int add = Math.Min(max - s.count, count);
            g.SetItem(i, new ItemStack(s.itemValue.Clone(), s.count + add));
            count -= add;
        }
        for (int i = 0; i < g.Length && count > 0; i++)
        {
            ItemStack s = g[i];
            if ((s != null && !s.IsEmpty()) || g.IsSlotLocked(i)) continue;
            int put = Math.Min(max, count);
            g.SetItem(i, new ItemStack(value.Clone(), put));
            count -= put;
        }
        return count;
    }

    static bool Stackable(ItemStack s, int type)
    {
        return s != null && s.itemValue.type == type && !s.itemValue.HasQuality && !s.itemValue.HasModSlots;
    }

    static int StackMax(int type)
    {
        ItemClass ic = ItemClass.GetForId(type);
        return Math.Max(1, ic != null ? ic.Stacknumber.Value : 1);
    }

    // ---------------------------------------------------------------- helpers

    static bool IsButcherBlock(Vector3i pos)
    {
        var world = GameManager.Instance?.World;
        if (world == null) return false;
        Block b = world.GetBlock(pos).Block;
        if (b == null || b.Properties == null || !b.Properties.Contains("ButcherBlock")) return false;
        string v = (b.Properties.GetString("ButcherBlock") ?? "").Trim();
        return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    static TEFeatureStorage StorageAt(World world, Vector3i pos)
    {
        return (world.GetTileEntity(pos) as TileEntityComposite)?.GetFeature<TEFeatureStorage>();
    }

    static void Finish(ButcherRun run, string why)
    {
        string made = MadeText(run);
        int left = run.Started - run.Done;
        string text;
        if (run.Done == 0 && why == "full") text = "No room left in the Butcher Block. Take out some meat, feathers or bone.";
        else if (why == "full") text = "Butchered " + run.Done + " " + Plural(run.Noun, run.Done) + ": " + made + ". The box is full, " + Math.Max(0, left) + " left.";
        else if (why == "done") text = "Butchered " + run.Done + " " + Plural(run.Noun, run.Done) + ": " + made + ".";
        else text = "Paused after " + run.Done + " " + Plural(run.Noun, run.Done) + ": " + made + ".";
        if (run.Done > 0 || why == "full") Tell(run.EntityId, text);
        if (ButcherConfig.LogRuns && run.Done > 0)
            Log.Out(AzraelButcherBlock.Tag + " " + run.PlayerName + " at " + run.Pos + ": " + run.Done + " butchered (" + why + "), " + made + ".");
    }

    static string MadeText(ButcherRun run)
    {
        var sb = new StringBuilder();
        foreach (var kv in run.Made)
        {
            if (sb.Length > 0) sb.Append(", ");
            ItemClass ic = ItemClass.GetForId(kv.Key);
            sb.Append(kv.Value).Append(' ').Append(ic != null ? ic.GetLocalizedItemName() : "?");
        }
        return sb.Length > 0 ? sb.ToString() : "nothing";
    }

    static string Plural(string noun, int n) => n == 1 ? noun : noun + "s";

    // Toolbelt tooltip to one player, straight to their client.
    static void Tell(int entityId, string text)
    {
        if (!ButcherConfig.Notify) return;
        var world = GameManager.Instance.World;
        if (world == null) return;
        if (!GameManager.IsDedicatedServer && world.GetPrimaryPlayerId() == entityId)
        {
            GameManager.ShowTooltip(world.GetPrimaryPlayer(), text, string.Empty, null);
            return;
        }
        var client = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(entityId);
        client?.SendPackage(NetPackageManager.GetPackage<NetPackageShowToolbeltMessage>().Setup(text, string.Empty));
    }
}
