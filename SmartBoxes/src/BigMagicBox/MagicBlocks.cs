using System;
using System.Collections.Generic;
using System.Globalization;

namespace AzraelSmartBoxes.BigMagicBox;

// Which blocks are magic boxes, and their own range / slots / delay.
// Reads our MagicSorter* properties and, for overhauls written for tehAon's Sorting Box, its Sorter* ones.
public sealed class MagicBlockDef
{
    public string Name;
    public float Range;   // 0 = not set on the block
    public int Slots;     // 0 = use the loot list size
    public float Delay;   // < 0 = not set on the block
}

public static class MagicBlocks
{
    static readonly Dictionary<int, MagicBlockDef> byType = new Dictionary<int, MagicBlockDef>();
    static bool built;

    public static void Build()
    {
        byType.Clear();
        built = true;
        if (Block.list == null) return;
        foreach (Block b in Block.list)
        {
            if (b == null || b.Properties == null) continue;
            if (!Flag(b, "MagicSorter") && !Flag(b, "SorterBlock")) continue;
            byType[b.blockID] = new MagicBlockDef
            {
                Name = b.GetBlockName(),
                Range = Num(b, "MagicSorterRange", "SorterRange", 0f),
                Slots = (int)Math.Round(Num(b, "MagicSorterSlots", "SorterSlots", 0f)),
                Delay = Num(b, "MagicSorterDelay", "SorterDelay", -1f),
            };
        }
    }

    public static MagicBlockDef At(Vector3i pos)
    {
        if (!built) Build();
        var world = GameManager.Instance != null ? GameManager.Instance.World : null;
        if (world == null) return null;
        BlockValue bv = world.GetBlock(pos);
        return byType.TryGetValue(bv.type, out var def) ? def : null;
    }

    public static string Describe()
    {
        if (!built) Build();
        if (byType.Count == 0) return "none";
        var parts = new List<string>();
        foreach (var d in byType.Values)
            parts.Add(d.Name + " (" + (d.Range > 0 ? d.Range.ToString("0.#", CultureInfo.InvariantCulture) + " m" : "default range")
                + ", " + (d.Slots > 0 ? d.Slots + " slots" : "loot list slots") + ")");
        return string.Join(", ", parts);
    }

    static bool Flag(Block b, string prop)
    {
        if (!b.Properties.Contains(prop)) return false;
        string v = (b.Properties.GetString(prop) ?? "").Trim();
        return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    static float Num(Block b, string prop, string oldProp, float fallback)
    {
        foreach (var p in new[] { prop, oldProp })
        {
            if (b.Properties.Contains(p)
                && float.TryParse(b.Properties.GetString(p), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                return v;
        }
        return fallback;
    }
}
