using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;

namespace AzraelClientTweaks;

// Azrael Client Tweaks: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
// Each part keeps its own settings files in a folder named after it (for example SpawnTuner/spawns.txt).
public class AzraelClientTweaksMod : IModApi
{
    public const string Tag = "[ClientTweaks]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "DragSpread", "NoFog", "Speedometer", "BiomeCough" });
        Run("DragSpread", typeof(AzraelClientTweaks.DragSpread.AzraelDragSpread), p => new AzraelClientTweaks.DragSpread.AzraelDragSpread().InitMod(p));
        Run("NoFog", typeof(AzraelClientTweaks.NoFog.AzraelNoFogMod), p => new AzraelClientTweaks.NoFog.AzraelNoFogMod().InitMod(p));
        Run("Speedometer", typeof(AzraelClientTweaks.Speedometer.AzraelSpeedometerMod), p => new AzraelClientTweaks.Speedometer.AzraelSpeedometerMod().InitMod(p));
        Run("BiomeCough", typeof(AzraelClientTweaks.BiomeCough.AzraelBiomeCoughMod), p => new AzraelClientTweaks.BiomeCough.AzraelBiomeCoughMod().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }

    static void Run(string feature, Type anchor, Action<string> init)
    {
        if (!Features.On(feature))
        {
            Features.SilenceCommands(anchor, feature);
            return;
        }
        try { init(Path.Combine(Features.ModPath, feature)); }
        catch (Exception e) { Log.Error(Tag + " " + feature + " failed to start: " + e); }
    }
}

public static class Features
{
    public static string ModPath;
    static readonly Dictionary<string, bool> on = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    static string[] all = new string[0];

    // A part missing from features.txt (or a missing file) counts as on.
    public static bool On(string feature) => !on.TryGetValue(feature, out bool v) || v;

    public static void Load(string modPath, string[] names)
    {
        ModPath = modPath;
        all = names;
        on.Clear();
        string path = Path.Combine(modPath, "features.txt");
        try
        {
            if (!File.Exists(path)) return;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim().ToLowerInvariant();
                if (!Known(names, key)) { Log.Warning(AzraelClientTweaksMod.Tag + " features.txt: unknown part '" + key + "'."); continue; }
                on[key] = !(val == "false" || val == "off" || val == "no" || val == "0");
            }
        }
        catch (Exception e) { Log.Warning(AzraelClientTweaksMod.Tag + " could not read features.txt, every part stays on: " + e.Message); }
    }

    static bool Known(string[] names, string key)
    {
        foreach (string n in names) if (string.Equals(n, key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static string Summary()
    {
        var parts = new List<string>();
        foreach (string n in all) parts.Add(n + (On(n) ? " on" : " OFF"));
        return string.Join(", ", parts.ToArray()) + ".";
    }

    // Only the Harmony patches of one part: the types in the same namespace as that part's entry class.
    public static IEnumerable<Type> TypesOf(Type anchor)
    {
        foreach (Type t in anchor.Assembly.GetTypes())
            if (t.Namespace == anchor.Namespace) yield return t;
    }

    // The game finds console commands by itself, so a part that is off still has its commands.
    // They only say that the part is off.
    static readonly Dictionary<Type, string> offCommands = new Dictionary<Type, string>();
    static Harmony offHarmony;

    public static void SilenceCommands(Type anchor, string feature)
    {
        foreach (Type t in TypesOf(anchor))
        {
            if (t.IsAbstract || !typeof(ConsoleCmdAbstract).IsAssignableFrom(t)) continue;
            var m = AccessTools.DeclaredMethod(t, nameof(ConsoleCmdAbstract.Execute), new[] { typeof(List<string>), typeof(CommandSenderInfo) });
            if (m == null) continue;
            try
            {
                offHarmony = offHarmony ?? new Harmony("azrael.azraelclienttweaks.off");
                offHarmony.Patch(m, prefix: new HarmonyMethod(typeof(Features).GetMethod(nameof(OffPrefix), BindingFlags.Static | BindingFlags.NonPublic)));
                offCommands[t] = feature;
            }
            catch (Exception e) { Log.Warning(AzraelClientTweaksMod.Tag + " could not switch off the commands of " + feature + ": " + e.Message); }
        }
    }

    static bool OffPrefix(object __instance)
    {
        offCommands.TryGetValue(__instance.GetType(), out string feature);
        SingletonMonoBehaviour<SdtdConsole>.Instance.Output(feature + " is turned off in Mods/" + Path.GetFileName(ModPath) + "/features.txt.");
        return false;
    }
}
