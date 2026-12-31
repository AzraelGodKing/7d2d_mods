using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace AzraelSmartBoxes.BigMagicBox;

// Where a box's range comes from, first match wins, always capped at MaxRange:
//   1. "Range 15" on that box's own label        (PlayerRange on)
//   2. the closer's own /bmb range               (PlayerRange on)
//   3. the closer's range cvar (sorterRange) > 0 (perks, buffs in an overhaul)
//   4. the block's MagicSorterRange / SorterRange
//   5. DefaultRange in settings.txt
// Player picks are saved per player id in <save>/AzraelBigMagicBox/ranges.txt.
public static class MagicRanges
{
    static readonly Regex LabelRange = new Regex(@"\brange\s*[:=]?\s*(\d{1,4})\s*m?\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    static readonly Dictionary<string, int> playerRanges = new Dictionary<string, int>();

    static string FilePath
    {
        get
        {
            string dir = GameIO.GetSaveGameDir();
            return string.IsNullOrEmpty(dir) ? null : Path.Combine(Path.Combine(dir, "AzraelBigMagicBox"), "ranges.txt");
        }
    }

    public static void Load()
    {
        playerRanges.Clear();
        if (!AzraelBigMagicBox.IsServer) return;
        try
        {
            string path = FilePath;
            if (path == null || !File.Exists(path)) return;
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.LastIndexOf('=');
                if (eq <= 0) continue;
                if (int.TryParse(line.Substring(eq + 1).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int m) && m > 0)
                    playerRanges[line.Substring(0, eq).Trim()] = m;
            }
        }
        catch (Exception e) { Log.Warning(AzraelBigMagicBox.Tag + " could not read ranges.txt: " + e.Message); }
    }

    static void Save()
    {
        try
        {
            string path = FilePath;
            if (path == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var lines = new List<string> { "# Big Magic Box: each player's own /bmb range (player id = metres)" };
            foreach (var kv in playerRanges) lines.Add(kv.Key + "=" + kv.Value.ToString(CultureInfo.InvariantCulture));
            File.WriteAllLines(path, lines.ToArray());
        }
        catch (Exception e) { Log.Warning(AzraelBigMagicBox.Tag + " could not write ranges.txt: " + e.Message); }
    }

    static string Key(PersistentPlayerData ppd) => ppd?.PrimaryId?.CombinedString;

    public static int GetPlayerRange(PersistentPlayerData ppd)
    {
        string k = Key(ppd);
        return k != null && playerRanges.TryGetValue(k, out int m) ? m : 0;
    }

    // 0 clears it.
    public static void SetPlayerRange(PersistentPlayerData ppd, int metres)
    {
        string k = Key(ppd);
        if (k == null) return;
        if (metres <= 0) playerRanges.Remove(k);
        else playerRanges[k] = metres;
        Save();
    }

    // The number written on a label as "Range 15", or 0.
    public static int FromLabel(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        var m = LabelRange.Match(text);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
    }

    public static string LabelOf(TileEntityComposite comp)
    {
        var sign = comp != null ? comp.GetFeature<TEFeatureSignable>() : null;
        var text = sign != null ? sign.GetAuthoredText() : null;
        return text != null ? text.Text : null;
    }

    public static int Resolve(TileEntityComposite box, MagicBlockDef def, EntityPlayer closer, PersistentPlayerData ppd, out string source)
    {
        int range = 0;
        source = null;
        if (MagicConfig.PlayerRange)
        {
            range = FromLabel(LabelOf(box));
            if (range > 0) source = "box label";
            else
            {
                range = GetPlayerRange(ppd);
                if (range > 0) source = "your /bmb range";
            }
        }
        if (range <= 0 && closer != null && !string.IsNullOrEmpty(MagicConfig.RangeCvar))
        {
            float cv = closer.Buffs.GetCustomVar(MagicConfig.RangeCvar);
            if (cv > 0f) { range = (int)Math.Round(cv); source = "skill"; }
        }
        if (range <= 0 && def != null && def.Range > 0f) { range = (int)Math.Round(def.Range); source = "box"; }
        if (range <= 0) { range = MagicConfig.DefaultRange; source = "default"; }

        if (range > MagicConfig.MaxRange) { range = MagicConfig.MaxRange; source += ", server max"; }
        return Math.Max(1, range);
    }
}
