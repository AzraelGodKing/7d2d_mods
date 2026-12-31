using System;
using System.Collections.Generic;
using HarmonyLib;

// Azrael Tame Rabbits. Grabbing, taming, carry stress and the Rabbit Hutch itself are plain XML (Config/).
// This DLL adds one server-side thing: a placed Rabbit Hutch attracts wild rabbits (see HutchAttraction).
// Players install nothing: the rabbits it spawns or steers are the game's own wild rabbits.
public class AzraelTameRabbits : IModApi
{
    public const string Tag = "[TameRabbits]";
    // From <Version> in the csproj, so there is no second copy to keep in step.
    public static string Version { get { return typeof(AzraelTameRabbits).Assembly.GetName().Version.ToString(3); } }

    public static bool IsServer
    {
        get
        {
            var cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            return cm != null && cm.IsServer;
        }
    }

    public void InitMod(Mod _modInstance)
    {
        HutchConfig.ModPath = _modInstance.Path;
        HutchConfig.Load();

        var harmony = new Harmony("azrael.tamerabbits");
        foreach (Type t in typeof(AzraelTameRabbits).Assembly.GetTypes())
        {
            if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try { harmony.CreateClassProcessor(t).Patch(); }
            catch (Exception e) { Log.Warning(Tag + " BROKEN: patch " + t.Name + " failed (the game may have changed): " + e.Message); }
        }

        ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
        ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
        ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);

        Log.Out(Tag + " " + Version + " loaded. Players do not install this mod.");
    }

    static void OnGameStartDone(ref ModEvents.SGameStartDoneData _data)
    {
        HutchAttraction.Reset();
        HutchConfig.Resolve();
        if (IsServer) Log.Out(Tag + " " + HutchConfig.Describe());
    }

    static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (!IsServer) return;
        try { HutchAttraction.Tick(); }
        catch (Exception e) { Log.Warning(Tag + " update failed: " + e); }
    }

    static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _data)
    {
        HutchAttraction.Reset();
    }
}

// Wandering runs on the server (animals are server-controlled), so steering it here moves the rabbit for everyone.
[HarmonyPatch(typeof(EAIWander), nameof(EAIWander.CanExecute))]
public static class TameRabbitsPatchWander
{
    static void Postfix(EAIWander __instance, ref bool __result)
    {
        try { HutchAttraction.SteerWander(__instance, ref __result); }
        catch (Exception e) { Log.Warning(AzraelTameRabbits.Tag + " wander hook failed: " + e.Message); }
    }
}

public class ConsoleCmdRabbitHutch : ConsoleCmdAbstract
{
    public override int DefaultPermissionLevel => 0;
    public override string[] getCommands() => new[] { "hutch", "rabbithutch" };
    public override string getDescription() => "Tame Rabbits: Rabbit Hutch attraction status, or reload the settings";
    public override string getHelp() =>
        "hutch          - show the attraction settings and every hutch near a player (rabbits around, on the way)\n" +
        "hutch reload   - re-read settings.txt (takes effect right away)";

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        var con = SingletonMonoBehaviour<SdtdConsole>.Instance;
        if (_params.Count > 0 && _params[0].Equals("reload", StringComparison.OrdinalIgnoreCase))
        {
            HutchAttraction.ReleaseAll();
            HutchAttraction.Reset();
            HutchConfig.Load();
            HutchConfig.Resolve();
            con.Output("Tame Rabbits reloaded. " + HutchConfig.Describe());
            return;
        }
        con.Output(HutchAttraction.Status());
    }
}
