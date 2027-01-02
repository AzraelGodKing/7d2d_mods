using System;
using AzraelShared;
using HarmonyLib;
using UnityEngine;

namespace AzraelClientTweaks;

// On a multiplayer server the game sends every F1 command to the server, which answers
// "Unknown command" for commands it doesn't have. This runs fog / speedo / cough on the
// player's own PC instead. Command names match getCommands() (fog, speedo/speedometer, cough).
// Only commands for parts that are on are intercepted, so turning a part off is unchanged.
[HarmonyPatch(typeof(GUIWindowConsole), nameof(GUIWindowConsole.EnterCommand))]
public static class ClientConsolePatch
{
    static bool applied;

    // Not in a part namespace, so Features.TypesOf would miss it. Each part that has a
    // console command calls Apply() from InitMod; the first call patches, the rest no-op.
    public static void Apply()
    {
        if (applied) return;
        applied = true;
        var harmony = new Harmony("azrael.clienttweaks.console");
        try { harmony.CreateClassProcessor(typeof(ClientConsolePatch)).Patch(); }
        catch (Exception e) { Log.Error("[ClientTweaks] BROKEN: patch ClientConsolePatch failed (the game may have changed): " + e.Message); }
    }

    static bool Prefix(GUIWindowConsole __instance, string _command)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_command)) return true;
            var cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (cm == null || !cm.IsClient) return true;   // single player / host: the normal path already runs it here
            var first = _command.Trim().Split(' ')[0].ToLowerInvariant();
            if (!Local(first)) return true;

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
        catch (Exception e) { Log.Warning("[ClientTweaks] console: " + e.Message); return true; }
    }

    static bool Local(string first)
    {
        if (first == "fog") return Features.On("NoFog");
        if (first == "speedo" || first == "speedometer") return Features.On("Speedometer");
        if (first == "cough") return Features.On("BiomeCough");
        return false;
    }
}
