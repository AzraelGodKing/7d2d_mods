using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AzraelSmartBoxes.ButcherBlock;

// One thing the block butchers: an item (a coop chicken) and the animal whose harvest it gives.
public sealed class ButcherAnimal
{
    public string ItemName;
    public string EntityName;
    public int ItemType;                                   // 0 = item not found
    public string Noun;                                    // "chicken", "rabbit" or "animal", for messages
    public readonly List<Block.SItemDropProb> Drops = new List<Block.SItemDropProb>();
    public readonly List<int> DropTypes = new List<int>(); // item type of each drop, same order
}

public static class ButcherConfig
{
    public const string HarvestTag = "butcherHarvest";

    public static string ModPath = "";
    public const string DefaultAnimals = "domesticatedChicken:animalChicken,azrDomesticRabbit:animalRabbit";
    public static string AnimalsSetting = DefaultAnimals;
    public static float SecondsPerAnimal = 2f;
    public static bool UsePerks = true;
    public static float YieldMultiplier = 1f;
    public static bool UseWorldHarvestSetting = true;
    public static bool Notify = true;
    public static bool LogRuns = true;

    // Item type -> animal. Filled by Resolve() once items and entity classes are loaded.
    public static readonly Dictionary<int, ButcherAnimal> ByItem = new Dictionary<int, ButcherAnimal>();
    static readonly List<string> problems = new List<string>();

    static string SettingsPath => Path.Combine(ModPath, "settings.txt");

    public static void Load()
    {
        AnimalsSetting = DefaultAnimals;
        SecondsPerAnimal = 2f;
        UsePerks = true;
        YieldMultiplier = 1f;
        UseWorldHarvestSetting = true;
        Notify = true;
        LogRuns = true;
        try
        {
            if (!File.Exists(SettingsPath))
            {
                Log.Warning(AzraelButcherBlock.Tag + " settings.txt not found, using defaults.");
                return;
            }
            foreach (var raw in File.ReadAllLines(SettingsPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string value = line.Substring(eq + 1).Trim();
                string lower = value.ToLowerInvariant();
                switch (key)
                {
                    case "animals":
                        if (value.Length > 0) AnimalsSetting = value; else Warn(key, value, "item:entity pairs");
                        break;
                    case "secondsperanimal":
                        if (TryNum(value, out float s) && s >= 0f) SecondsPerAnimal = s; else Warn(key, value, "a number of seconds, 0 or more");
                        break;
                    case "useperks":
                        if (TryBool(lower, out bool up)) UsePerks = up; else Warn(key, value, "on or off");
                        break;
                    case "yieldmultiplier":
                        if (TryNum(value, out float ym) && ym > 0f) YieldMultiplier = ym; else Warn(key, value, "a number above 0");
                        break;
                    case "useworldharvestsetting":
                        if (TryBool(lower, out bool uw)) UseWorldHarvestSetting = uw; else Warn(key, value, "on or off");
                        break;
                    case "notify":
                        if (TryBool(lower, out bool n)) Notify = n; else Warn(key, value, "on or off");
                        break;
                    case "logruns":
                        if (TryBool(lower, out bool lr)) LogRuns = lr; else Warn(key, value, "on or off");
                        break;
                    default:
                        Log.Warning(AzraelButcherBlock.Tag + " unknown setting '" + line.Substring(0, eq).Trim() + "'.");
                        break;
                }
            }
        }
        catch (Exception e)
        {
            Log.Warning(AzraelButcherBlock.Tag + " could not read settings.txt: " + e.Message);
        }
    }

    // Looks up the items and the animals' harvest drops. Needs ItemClass and EntityClass loaded (game start).
    public static void Resolve()
    {
        ByItem.Clear();
        problems.Clear();
        if (ItemClass.list == null || EntityClass.list == null) return;
        foreach (string pairRaw in AnimalsSetting.Split(','))
        {
            string pair = pairRaw.Trim();
            if (pair.Length == 0) continue;
            int colon = pair.IndexOf(':');
            if (colon <= 0 || colon == pair.Length - 1) { problems.Add("'" + pair + "' is not item:entity"); continue; }
            var a = new ButcherAnimal { ItemName = pair.Substring(0, colon).Trim(), EntityName = pair.Substring(colon + 1).Trim() };

            ItemClass ic = ItemClass.GetItemClass(a.ItemName, true);
            if (ic == null)
            {
                // Not an error: an item from another mod (azrDomesticRabbit = Azrael Tame Rabbits) that this server
                // doesn't run. It is skipped, so the block works with or without that mod.
                Log.Out(AzraelButcherBlock.Tag + " " + a.ItemName + " is not in this game (its mod isn't installed), skipped.");
                continue;
            }
            a.ItemType = ic.Id;

            int classId = EntityClass.FromString(a.EntityName);
            if (!EntityClass.list.TryGetValue(classId, out EntityClass ec) || ec == null)
            {
                problems.Add("entity '" + a.EntityName + "' does not exist");
                continue;
            }
            if (ec.itemsToDrop != null && ec.itemsToDrop.TryGetValue(EnumDropEvent.Harvest, out var drops) && drops != null)
            {
                foreach (var d in drops)
                {
                    if (d.maxCount <= 0 || string.IsNullOrEmpty(d.tag) || !HasTag(d.tag, HarvestTag)) continue;
                    ItemClass dc = ItemClass.GetItemClass(d.name, true);
                    if (dc == null) continue;
                    a.Drops.Add(d);
                    a.DropTypes.Add(dc.Id);
                }
            }
            if (a.Drops.Count == 0) { problems.Add("entity '" + a.EntityName + "' has no " + HarvestTag + " drops"); continue; }
            string en = a.EntityName.ToLowerInvariant();
            a.Noun = en.Contains("chicken") ? "chicken" : en.Contains("rabbit") ? "rabbit" : "animal";
            ByItem[a.ItemType] = a;
        }
        foreach (var p in problems) Log.Warning(AzraelButcherBlock.Tag + " Animals setting: " + p + ".");
    }

    public static string Describe()
    {
        var sb = new StringBuilder();
        if (ByItem.Count == 0) sb.Append("Butchers nothing (check Animals in settings.txt).");
        foreach (var a in ByItem.Values)
        {
            sb.Append(a.ItemName).Append(" -> ");
            for (int i = 0; i < a.Drops.Count; i++)
            {
                var d = a.Drops[i];
                if (i > 0) sb.Append(", ");
                sb.Append(d.minCount == d.maxCount ? d.minCount.ToString() : d.minCount + "-" + d.maxCount).Append(' ').Append(d.name);
                if (d.prob < 0.999f) sb.Append(" (").Append((d.prob * 100f).ToString("0", CultureInfo.InvariantCulture)).Append("%)");
            }
            sb.Append(" at x1. ");
        }
        sb.Append(SecondsPerAnimal.ToString("0.##", CultureInfo.InvariantCulture)).Append(" s each, perks ")
          .Append(UsePerks ? "on" : "off").Append(", multiplier ").Append(YieldMultiplier.ToString("0.##", CultureInfo.InvariantCulture))
          .Append(", world harvest setting ").Append(UseWorldHarvestSetting ? "on" : "off").Append('.');
        return sb.ToString();
    }

    static bool HasTag(string tags, string want)
    {
        foreach (var t in tags.Split(','))
            if (t.Trim().Equals(want, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    static bool TryNum(string v, out float f) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f);

    static bool TryBool(string v, out bool b)
    {
        b = v == "on" || v == "true" || v == "1" || v == "yes";
        return b || v == "off" || v == "false" || v == "0" || v == "no";
    }

    static void Warn(string key, string value, string expected)
    {
        Log.Warning(AzraelButcherBlock.Tag + " setting " + key + "=" + value + " ignored, expected " + expected + ".");
    }
}
