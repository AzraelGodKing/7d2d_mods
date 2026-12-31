using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace AzraelSmartBoxes.BigMagicBox;

public enum MagicNotify { Off, Chat, Tooltip, Both }

// settings.txt in the mod folder, key=value lines, # comments. Unknown keys are warned about and ignored.
public static class MagicConfig
{
    public static string ModPath = "";

    public static int DefaultRange;
    public static int MaxRange;
    public static bool PlayerRange;
    public static bool AllyClaims;
    public static bool PartyCountsAsAlly;
    public static readonly HashSet<string> IgnoreLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public static MagicNotify Notify;
    public static float SettleSeconds;
    public static float BusyWaitSeconds;
    public static float DefaultDelay;
    public static bool PlaySounds;
    public static int SoundDistance;
    public static float SoundVolume;
    public static float SoundSpacing;
    public static string RangeCvar;
    public static string SlotsCvar;
    public static string DelayCvar;
    public static bool AllowShrink;
    public static bool Debug;

    static string SettingsPath => Path.Combine(ModPath, "settings.txt");

    static void Defaults()
    {
        DefaultRange = 25;
        MaxRange = 100;
        PlayerRange = true;
        AllyClaims = true;
        PartyCountsAsAlly = false;
        IgnoreLabels.Clear();
        IgnoreLabels.Add("NoSort");
        IgnoreLabels.Add("Admin");
        Notify = MagicNotify.Chat;
        SettleSeconds = 1f;
        BusyWaitSeconds = 300f;
        DefaultDelay = 0f;
        PlaySounds = false;
        SoundDistance = 16;
        SoundVolume = 1f;
        SoundSpacing = 0.5f;
        RangeCvar = "sorterRange";
        SlotsCvar = "sorterSlots";
        DelayCvar = "sorterDelay";
        AllowShrink = false;
        Debug = false;
    }

    public static void Load()
    {
        Defaults();
        try
        {
            if (!File.Exists(SettingsPath))
            {
                Log.Warning(AzraelBigMagicBox.Tag + " settings.txt not found, using defaults.");
                return;
            }
            int lineNo = 0;
            foreach (var raw in File.ReadAllLines(SettingsPath))
            {
                lineNo++;
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) { Log.Warning(AzraelBigMagicBox.Tag + " settings.txt line " + lineNo + " has no '=': " + line); continue; }
                if (!Apply(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim()))
                    Log.Warning(AzraelBigMagicBox.Tag + " settings.txt line " + lineNo + " not understood: " + line);
            }
        }
        catch (Exception e)
        {
            Log.Warning(AzraelBigMagicBox.Tag + " could not read settings.txt, using defaults: " + e.Message);
            Defaults();
        }
        if (MaxRange < 1) MaxRange = 1;
        DefaultRange = Math.Max(1, Math.Min(DefaultRange, MaxRange));
        if (SettleSeconds < 0.5f) SettleSeconds = 0.5f;
        if (BusyWaitSeconds < 0f) BusyWaitSeconds = 0f;
        if (DefaultDelay < 0f) DefaultDelay = 0f;
    }

    static bool Apply(string key, string value)
    {
        switch (key.ToLowerInvariant())
        {
            case "defaultrange": return Int(value, ref DefaultRange);
            case "maxrange": return Int(value, ref MaxRange);
            case "playerrange": return Bool(value, ref PlayerRange);
            case "allyclaims": return Bool(value, ref AllyClaims);
            case "partycountsasally": return Bool(value, ref PartyCountsAsAlly);
            case "ignorelabels":
                IgnoreLabels.Clear();
                foreach (var w in value.Split(','))
                    if (w.Trim().Length > 0) IgnoreLabels.Add(w.Trim());
                return true;
            case "notifymode":
                switch (value.ToLowerInvariant())
                {
                    case "off": Notify = MagicNotify.Off; return true;
                    case "chat": Notify = MagicNotify.Chat; return true;
                    case "tooltip": Notify = MagicNotify.Tooltip; return true;
                    case "both": Notify = MagicNotify.Both; return true;
                }
                return false;
            case "settleseconds": return Float(value, ref SettleSeconds);
            case "busywaitseconds": return Float(value, ref BusyWaitSeconds);
            case "defaultdelay": return Float(value, ref DefaultDelay);
            case "playsounds": return Bool(value, ref PlaySounds);
            case "sounddistance": return Int(value, ref SoundDistance);
            case "soundvolume": return Float(value, ref SoundVolume);
            case "soundspacing": return Float(value, ref SoundSpacing);
            case "rangecvar": RangeCvar = value; return true;
            case "slotscvar": SlotsCvar = value; return true;
            case "delaycvar": DelayCvar = value; return true;
            case "allowshrink": return Bool(value, ref AllowShrink);
            case "debug": return Bool(value, ref Debug);
        }
        return false;
    }

    static bool Int(string s, ref int target)
    {
        if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return false;
        target = v;
        return true;
    }

    static bool Float(string s, ref float target)
    {
        if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v)) return false;
        target = v;
        return true;
    }

    static bool Bool(string s, ref bool target)
    {
        switch (s.ToLowerInvariant())
        {
            case "on": case "true": case "yes": case "1": target = true; return true;
            case "off": case "false": case "no": case "0": target = false; return true;
        }
        return false;
    }

    public static string Describe()
    {
        return "Range " + DefaultRange + " m (cap " + MaxRange + " m), player ranges " + (PlayerRange ? "on" : "off")
            + ", ally claims " + (AllyClaims ? "on" : "off") + ", messages " + Notify.ToString().ToLowerInvariant()
            + ", ignore labels: " + (IgnoreLabels.Count == 0 ? "none" : string.Join(", ", IgnoreLabels)) + ".";
    }

    public static void DebugLog(string msg)
    {
        if (Debug) Log.Out(AzraelBigMagicBox.Tag + " " + msg);
    }
}
