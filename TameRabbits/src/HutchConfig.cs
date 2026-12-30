using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

// settings.txt for the Rabbit Hutch attraction. Read at startup and by "hutch reload".
public static class HutchConfig
{
    public static string ModPath = "";

    public static bool Enabled;
    public static string HutchBlocksSetting;
    public static string WildRabbitsSetting;
    public static string SpawnRabbit;
    public static int Radius;
    public static int MinDistance;
    public static int MaxRabbits;
    public static float ChancePerHour;
    public static int LureRange;
    public static bool NeedFreeSpace;
    public static int PlayerRange;
    public static float ScanSeconds;
    public static bool LogActions;

    // Filled by Resolve() once blocks and entity classes are loaded.
    public static readonly HashSet<int> HutchBlockTypes = new HashSet<int>();
    public static readonly HashSet<int> WildRabbitClasses = new HashSet<int>();
    public static int SpawnClassId;
    static readonly List<string> problems = new List<string>();

    static string SettingsPath => Path.Combine(ModPath, "settings.txt");

    static void Defaults()
    {
        Enabled = true;
        HutchBlocksSetting = "azrRabbitHutch";
        WildRabbitsSetting = "animalRabbit";
        SpawnRabbit = "animalRabbit";
        Radius = 50;
        MinDistance = 8;
        MaxRabbits = 3;
        ChancePerHour = 25f;
        LureRange = 100;
        NeedFreeSpace = true;
        PlayerRange = 80;
        ScanSeconds = 10f;
        LogActions = false;
    }

    public static void Load()
    {
        Defaults();
        try
        {
            if (!File.Exists(SettingsPath))
            {
                Log.Warning(AzraelTameRabbits.Tag + " settings.txt not found, using defaults.");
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
                    case "enabled":
                        if (TryBool(lower, out bool en)) Enabled = en; else Warn(key, value, "on or off");
                        break;
                    case "hutchblocks":
                        if (value.Length > 0) HutchBlocksSetting = value; else Warn(key, value, "block names");
                        break;
                    case "wildrabbits":
                        if (value.Length > 0) WildRabbitsSetting = value; else Warn(key, value, "entity class names");
                        break;
                    case "spawnrabbit":
                        if (value.Length > 0) SpawnRabbit = value; else Warn(key, value, "an entity class name");
                        break;
                    case "radius":
                        if (TryInt(value, out int r) && r >= 5 && r <= 200) Radius = r; else Warn(key, value, "metres, 5 to 200");
                        break;
                    case "mindistance":
                        if (TryInt(value, out int md) && md >= 0) MinDistance = md; else Warn(key, value, "metres, 0 or more");
                        break;
                    case "maxrabbits":
                        if (TryInt(value, out int mr) && mr >= 0) MaxRabbits = mr; else Warn(key, value, "a whole number, 0 or more");
                        break;
                    case "chanceperhour":
                        if (TryNum(value.TrimEnd('%'), out float c) && c >= 0f && c <= 100f) ChancePerHour = c; else Warn(key, value, "a percent, 0 to 100");
                        break;
                    case "lurerange":
                        if (TryInt(value, out int lr) && lr >= 0 && lr <= 300) LureRange = lr; else Warn(key, value, "metres, 0 to 300");
                        break;
                    case "needfreespace":
                        if (TryBool(lower, out bool fs)) NeedFreeSpace = fs; else Warn(key, value, "on or off");
                        break;
                    case "playerrange":
                        if (TryInt(value, out int pr) && pr >= 16 && pr <= 200) PlayerRange = pr; else Warn(key, value, "metres, 16 to 200");
                        break;
                    case "scanseconds":
                        if (TryNum(value, out float ss) && ss >= 1f) ScanSeconds = ss; else Warn(key, value, "seconds, 1 or more");
                        break;
                    case "logactions":
                        if (TryBool(lower, out bool la)) LogActions = la; else Warn(key, value, "on or off");
                        break;
                    default:
                        Log.Warning(AzraelTameRabbits.Tag + " unknown setting '" + line.Substring(0, eq).Trim() + "'.");
                        break;
                }
            }
        }
        catch (Exception e)
        {
            Log.Warning(AzraelTameRabbits.Tag + " could not read settings.txt: " + e.Message);
        }
        if (MinDistance >= Radius)
        {
            Log.Warning(AzraelTameRabbits.Tag + " MinDistance must be below Radius, using " + (Radius / 4) + ".");
            MinDistance = Radius / 4;
        }
    }

    // Needs blocks and entity classes loaded (game start).
    public static void Resolve()
    {
        HutchBlockTypes.Clear();
        WildRabbitClasses.Clear();
        SpawnClassId = 0;
        problems.Clear();

        foreach (string raw in HutchBlocksSetting.Split(','))
        {
            string name = raw.Trim();
            if (name.Length == 0) continue;
            Block b = Block.GetBlockByName(name, true);
            if (b == null) { problems.Add("block '" + name + "' does not exist"); continue; }
            HutchBlockTypes.Add(b.blockID);
        }
        foreach (string raw in WildRabbitsSetting.Split(','))
        {
            string name = raw.Trim();
            if (name.Length == 0) continue;
            int id = ClassId(name);
            if (id == 0) { problems.Add("entity '" + name + "' does not exist"); continue; }
            WildRabbitClasses.Add(id);
        }
        SpawnClassId = ClassId(SpawnRabbit.Trim());
        if (SpawnClassId == 0) problems.Add("SpawnRabbit entity '" + SpawnRabbit + "' does not exist (no rabbits will be spawned, only lured)");
        foreach (var p in problems) Log.Warning(AzraelTameRabbits.Tag + " " + p + ".");
    }

    static int ClassId(string name)
    {
        if (EntityClass.list == null || name.Length == 0) return 0;
        int id = EntityClass.FromString(name);
        return EntityClass.list.TryGetValue(id, out EntityClass ec) && ec != null ? id : 0;
    }

    public static string Describe()
    {
        var sb = new StringBuilder();
        if (!Enabled) return "Rabbit Hutch attraction is off (Enabled=off in settings.txt).";
        sb.Append("Rabbit Hutch attraction: ").Append(ChancePerHour.ToString("0.#", CultureInfo.InvariantCulture))
          .Append("% each in-game hour, up to ").Append(MaxRabbits).Append(" wild rabbits within ")
          .Append(MinDistance).Append('-').Append(Radius).Append(" m of a hutch");
        sb.Append(LureRange > Radius ? ", lures rabbits from up to " + LureRange + " m, spawns one when none are around" : ", spawns only (no luring)");
        sb.Append(NeedFreeSpace ? ", only while the hutch has a free rabbit slot" : ", even when the hutch is full");
        sb.Append(", needs a player within ").Append(PlayerRange).Append(" m. Hutch blocks: ").Append(HutchBlockTypes.Count)
          .Append(", wild rabbit types: ").Append(WildRabbitClasses.Count).Append('.');
        return sb.ToString();
    }

    static bool TryInt(string v, out int i) => int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out i);

    static bool TryNum(string v, out float f) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f);

    static bool TryBool(string v, out bool b)
    {
        b = v == "on" || v == "true" || v == "1" || v == "yes";
        return b || v == "off" || v == "false" || v == "0" || v == "no";
    }

    static void Warn(string key, string value, string expected)
    {
        Log.Warning(AzraelTameRabbits.Tag + " setting " + key + "=" + value + " ignored, expected " + expected + ".");
    }
}
