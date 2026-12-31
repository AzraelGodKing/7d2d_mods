using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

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
        ClientConsolePatch.Apply();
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

// On a multiplayer server the game sends every F1 command to the server, which answers
// "Unknown command" for commands it doesn't have. One prefix for fog / speedo / cough
// runs those on the player's own PC, so the server needs nothing. (Chat still uses
// /fog and /cough; those names are not configurable.)
[HarmonyPatch(typeof(GUIWindowConsole), nameof(GUIWindowConsole.EnterCommand))]
public static class ClientConsolePatch
{
    static readonly string[] LocalCommands = { "fog", "speedo", "speedometer", "cough" };

    public static void Apply()
    {
        if (GameManager.IsDedicatedServer) return;
        try
        {
            new Harmony("azrael.clienttweaks.console").CreateClassProcessor(typeof(ClientConsolePatch)).Patch();
        }
        catch (Exception e)
        {
            Log.Error(AzraelClientTweaksMod.Tag + " BROKEN: console patch failed (the game may have changed): " + e.Message);
        }
    }

    static bool Prefix(GUIWindowConsole __instance, string _command)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_command)) return true;
            var cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (cm == null || !cm.IsClient) return true; // single player / host: the normal path already runs it here
            var first = _command.Trim().Split(' ')[0];
            if (Array.IndexOf(LocalCommands, first.ToLowerInvariant()) < 0) return true;

            __instance.scrollRect.verticalNormalizedPosition = 0f;
            __instance.internalAddLine(new GUIWindowConsole.ConsoleLine("> " + _command, string.Empty, LogType.Log));
            GUIWindowConsole.AddLines(SingletonMonoBehaviour<SdtdConsole>.Instance.ExecuteSync(_command, null));

            var hist = __instance.lastCommands;
            if (hist.Count == 0 || !hist[hist.Count - 1].Equals(_command)) { hist.Remove(_command); hist.Add(_command); }
            __instance.lastCommandsIdx = hist.Count;
            __instance.commandField.text = "";
            __instance.commandField.Select();
            __instance.commandField.ActivateInputField();
            return false;
        }
        catch (Exception e)
        {
            Log.Warning(AzraelClientTweaksMod.Tag + " console: " + e.Message);
            return true;
        }
    }
}
