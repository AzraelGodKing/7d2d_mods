using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;

// 1.1.0: nothing in a Storage Backpack is lost to a POI reset, and lost backpacks are listed for admins.
//
// A POI reset (quest start, a reset command, a game event) copies the prefab back over its chunks directly. The
// game never tells the blocks it removes, so a backpack placed in a POI vanished with everything in it. Now the
// server saves every Storage Backpack inside the POI just before the reset, as a normal packed backpack record,
// and hands the owner a Storage Backpack (Packed) at their feet: right away if they are online, else when they
// next join. Every rescue, and every packed backpack whose contents can't be found, goes on the lost list
// (<save>/AzraelStorageBackpack/lost.txt and `sbp lost`) with its id, owner and contents.

// Who owns each placed backpack: the player who placed it. Backpacks placed before 1.1.0 get the last player
// who closed them. Kept in <save>/AzraelStorageBackpack/placers.tsv.
public static class Placers
{
    static Dictionary<Vector3i, (string key, string name)> map;
    static string File => Path.Combine(PackStore.Dir, "placers.tsv");

    public static void Reset() => map = null;

    static Dictionary<Vector3i, (string, string)> Map
    {
        get
        {
            if (map != null) return map;
            map = new Dictionary<Vector3i, (string, string)>();
            try
            {
                if (System.IO.File.Exists(File))
                    foreach (string line in System.IO.File.ReadAllLines(File))
                    {
                        string[] f = line.Split('\t');
                        if (f.Length < 5) continue;
                        if (!int.TryParse(f[0], out int x) || !int.TryParse(f[1], out int y) || !int.TryParse(f[2], out int z)) continue;
                        map[new Vector3i(x, y, z)] = (f[3], f[4]);
                    }
            }
            catch (Exception e) { Log.Warning($"{AzraelStorageBackpack.Tag} Could not read placers: {e.Message}"); }
            return map;
        }
    }

    static void Save()
    {
        try
        {
            Directory.CreateDirectory(PackStore.Dir);
            var sb = new StringBuilder();
            foreach (var kv in Map) sb.Append($"{kv.Key.x}\t{kv.Key.y}\t{kv.Key.z}\t{kv.Value.Item1}\t{kv.Value.Item2}\n");
            System.IO.File.WriteAllText(File + ".tmp", sb.ToString());
            if (System.IO.File.Exists(File)) System.IO.File.Delete(File);
            System.IO.File.Move(File + ".tmp", File);
        }
        catch (Exception e) { Log.Warning($"{AzraelStorageBackpack.Tag} Could not save placers: {e.Message}"); }
    }

    public static void Set(Vector3i pos, EntityPlayer player, bool onlyIfUnknown = false)
    {
        string key = Packs.OwnerKey(player);
        if (key == null) return;
        if (onlyIfUnknown && Map.ContainsKey(pos)) return;
        string name = Lost.Clean(player.EntityName);
        if (Map.TryGetValue(pos, out var old) && old.Item1 == key && old.Item2 == name) return;
        Map[pos] = (key, name);
        Save();
    }

    public static bool TryGet(Vector3i pos, out string key, out string name)
    {
        key = name = null;
        if (!Map.TryGetValue(pos, out var v)) return false;
        key = v.Item1; name = v.Item2;
        return true;
    }

    public static void Remove(Vector3i pos)
    {
        if (Map.Remove(pos)) Save();
    }
}

// Lost list: one line per backpack that was rescued or whose contents couldn't be found.
public class LostEntry
{
    public string Id;          // packed backpack id ("-" if none)
    public DateTime Time;      // UTC
    public string OwnerKey;    // platform id, "" if unknown
    public string OwnerName;   // "" if unknown
    public string Pos;
    public string Reason;
    public bool Given;         // a Packed item with this id was handed to the owner
    public string Contents;    // "3x Steel Pickaxe (Q5); 120x 9mm Round"

    // waiting = not handed out yet, given = Packed item handed out but not placed yet, unpacked = done,
    // missing = there are no contents to give back (see Reason).
    public string State
    {
        get
        {
            if (Id == "-" || Contents == "") return "missing";
            if (PackStore.IsUsedOrGone(Id)) return "unpacked";
            return Given ? "given" : "waiting";
        }
    }
}

public static class Lost
{
    static List<LostEntry> list;
    static string File => Path.Combine(PackStore.Dir, "lost.tsv");
    static string Report => Path.Combine(PackStore.Dir, "lost.txt");

    public static void Reset() => list = null;

    public static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

    public static List<LostEntry> All
    {
        get
        {
            if (list != null) return list;
            list = new List<LostEntry>();
            try
            {
                if (System.IO.File.Exists(File))
                    foreach (string line in System.IO.File.ReadAllLines(File))
                    {
                        string[] f = line.Split('\t');
                        if (f.Length < 8) continue;
                        list.Add(new LostEntry
                        {
                            Id = f[0],
                            Time = DateTime.TryParse(f[1], null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime t) ? t : DateTime.MinValue,
                            OwnerKey = f[2], OwnerName = f[3], Pos = f[4], Reason = f[5], Given = f[6] == "1", Contents = f[7],
                        });
                    }
            }
            catch (Exception e) { Log.Warning($"{AzraelStorageBackpack.Tag} Could not read the lost list: {e.Message}"); }
            return list;
        }
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(PackStore.Dir);
            var sb = new StringBuilder();
            foreach (LostEntry e in All)
                sb.Append(string.Join("\t", e.Id, e.Time.ToString("o"), e.OwnerKey, e.OwnerName, e.Pos, e.Reason, e.Given ? "1" : "0", e.Contents)).Append('\n');
            System.IO.File.WriteAllText(File + ".tmp", sb.ToString());
            if (System.IO.File.Exists(File)) System.IO.File.Delete(File);
            System.IO.File.Move(File + ".tmp", File);
            System.IO.File.WriteAllText(Report, BuildReport(true));
        }
        catch (Exception e) { Log.Warning($"{AzraelStorageBackpack.Tag} Could not save the lost list: {e.Message}"); }
    }

    public static string BuildReport(bool all)
    {
        var sb = new StringBuilder();
        sb.Append("Storage Backpack - lost backpacks (newest first). Give one back: sbp give <player> <id>\n");
        sb.Append("waiting = not handed out yet | given = Packed backpack handed to the owner, not placed yet | unpacked = done | missing = no contents to give back\n\n");
        int n = 0;
        foreach (LostEntry e in All.OrderByDescending(x => x.Time))
        {
            string state = e.State;
            if (!all && state == "unpacked") continue;
            n++;
            sb.Append($"{e.Time.ToLocalTime():yyyy-MM-dd HH:mm}  {state,-8}  id {e.Id}\n");
            sb.Append($"  owner: {(e.OwnerName == "" ? "unknown" : e.OwnerName)}{(e.OwnerKey == "" ? "" : $" ({e.OwnerKey})")}\n");
            sb.Append($"  where: {e.Pos}   why: {e.Reason}\n");
            sb.Append($"  contents: {(e.Contents == "" ? "(none)" : e.Contents)}\n\n");
        }
        if (n == 0) sb.Append(all ? "Nothing lost.\n" : "Nothing waiting. 'sbp lost all' shows the finished ones too.\n");
        return sb.ToString();
    }

    public static LostEntry Add(string id, string ownerKey, string ownerName, Vector3i pos, string reason, ItemStack[] items)
    {
        var e = new LostEntry
        {
            Id = string.IsNullOrEmpty(id) ? "-" : id,
            Time = DateTime.UtcNow,
            OwnerKey = Clean(ownerKey),
            OwnerName = Clean(ownerName),
            Pos = $"{pos.x} {pos.y} {pos.z}",
            Reason = Clean(reason),
            Contents = Clean(Describe(items)),
        };
        All.Add(e);
        Save();
        Log.Out($"{AzraelStorageBackpack.Tag} Lost list: {e.Id} owner {(e.OwnerName == "" ? "unknown" : e.OwnerName)} at {e.Pos}: {e.Reason}. Contents: {(e.Contents == "" ? "(none)" : e.Contents)}");
        return e;
    }

    public static void MarkGiven(string id)
    {
        bool changed = false;
        foreach (LostEntry e in All) if (e.Id == id && !e.Given) { e.Given = true; changed = true; }
        if (changed) Save();
    }

    public static string Describe(ItemStack[] items)
    {
        if (items == null) return "";
        var parts = new List<string>();
        foreach (ItemStack s in items)
        {
            if (s == null || s.IsEmpty()) continue;
            ItemClass ic = s.itemValue.ItemClass;
            string name = null;
            try { name = ic?.GetLocalizedItemName(); } catch { }
            if (string.IsNullOrEmpty(name)) name = ic?.GetItemName() ?? $"item {s.itemValue.type}";
            string q = s.itemValue.HasQuality && s.itemValue.Quality > 0 ? $" (Q{s.itemValue.Quality})" : "";
            string packed = s.itemValue.type == Packs.PackedType && s.itemValue.TryGetMetadata(Packs.MetaKey, out string pid) ? $" [id {pid}]" : "";
            parts.Add($"{s.count}x {name}{q}{packed}");
        }
        return string.Join("; ", parts);
    }

    // Hand out a Packed backpack for every waiting rescue that belongs to this player.
    public static void Deliver(EntityPlayer player)
    {
        string key = Packs.OwnerKey(player);
        if (key == null) return;
        int n = 0;
        foreach (LostEntry e in All)
        {
            if (e.OwnerKey != key || e.State != "waiting") continue;
            Packs.DropPacked(player, e.Id);
            e.Given = true;
            n++;
            Log.Out($"{AzraelStorageBackpack.Tag} Gave rescued packed backpack {e.Id} to {player.EntityName}.");
        }
        if (n == 0) return;
        Save();
        Packs.Tell(player, n == 1
            ? "A POI reset took one of your Storage Backpacks. Everything in it is saved: pick up the Storage Backpack (Packed) at your feet and place it."
            : $"A POI reset took {n} of your Storage Backpacks. Everything in them is saved: pick up the {n} Storage Backpack (Packed) at your feet and place them.");
    }
}

public static class Rescue
{
    // Save every Storage Backpack inside a POI that is about to reset.
    public static void BeforeReset(PrefabInstance poi, World world)
    {
        if (world == null || poi == null || Packs.BlockType < 0) return;
        Vector3i min = poi.boundingBoxPosition, max = poi.boundingBoxPosition + poi.boundingBoxSize;
        var found = new List<(Vector3i pos, TEFeatureStorage st)>();
        foreach (long key in poi.GetOccupiedChunks())
        {
            Chunk chunk = world.ChunkCache.GetChunkSync(key);
            if (chunk == null) continue;
            foreach (TileEntity te in chunk.GetTileEntities().list)
            {
                if (te == null) continue;
                Vector3i pos = te.ToWorldPos();
                if (pos.x < min.x || pos.y < min.y || pos.z < min.z || pos.x >= max.x || pos.y >= max.y || pos.z >= max.z) continue;
                if (!Packs.IsOurs(world.GetBlock(pos).type)) continue;
                if (!te.TryGetSelfOrFeature(out TEFeatureStorage st)) continue;
                found.Add((pos, st));
            }
        }
        foreach (var (pos, st) in found)
        {
            try { Save(pos, st, poi.name); }
            catch (Exception e) { Log.Error($"{AzraelStorageBackpack.Tag} Could not save the backpack at {pos} before the POI reset: {e}"); }
        }
    }

    static void Save(Vector3i pos, TEFeatureStorage st, string poiName)
    {
        ItemStack[] items = st.ItemGrid.CloneItems();
        bool any = items.Any(s => s != null && !s.IsEmpty());
        Placers.TryGet(pos, out string ownerKey, out string ownerName);
        Placers.Remove(pos);
        if (!any) return; // an empty backpack has nothing to lose

        string id = PackStore.Save(items);
        st.SetEmpty();
        LostEntry e = Lost.Add(id, ownerKey, ownerName, pos, $"POI reset ({poiName})", items);
        Log.Out($"{AzraelStorageBackpack.Tag} Saved backpack at {pos} into {id} before the POI reset of {poiName}" +
                (string.IsNullOrEmpty(ownerName) ? " (owner unknown: give it with sbp give)." : $" for {ownerName}."));

        // Owner online: hand it over now.
        if (string.IsNullOrEmpty(ownerKey)) return;
        foreach (EntityPlayer p in GameManager.Instance.World.Players.list)
            if (Packs.OwnerKey(p) == ownerKey) { Lost.Deliver(p); break; }
    }
}

// Patched by hand (not [HarmonyPatch]) so a game update that changes this method only turns the rescue off,
// instead of stopping the whole mod from loading.
public static class Patch_PoiReset
{
    public static void Apply(Harmony h)
    {
        try
        {
            var m = AccessTools.Method(typeof(PrefabInstance), nameof(PrefabInstance.ResetBlocksAndRebuild));
            if (m == null) { Log.Warning($"{AzraelStorageBackpack.Tag} POI reset hook not found: backpacks in a POI are not saved when it resets."); return; }
            h.Patch(m, prefix: new HarmonyMethod(typeof(Patch_PoiReset), nameof(Prefix)));
        }
        catch (Exception e) { Log.Warning($"{AzraelStorageBackpack.Tag} POI reset hook failed ({e.Message}): backpacks in a POI are not saved when it resets."); }
    }

    // The method is a coroutine: this runs when the reset is started, before any block is copied back.
    public static void Prefix(PrefabInstance __instance, World _world)
    {
        if (!Packs.IsServer) return;
        try { Rescue.BeforeReset(__instance, _world); }
        catch (Exception e) { Log.Error($"{AzraelStorageBackpack.Tag} POI reset check failed: {e}"); }
    }
}
