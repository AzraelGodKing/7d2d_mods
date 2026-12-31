using System;
using System.Collections.Generic;
using HarmonyLib;
using AzraelSmartBoxes;

namespace AzraelSmartBoxes.ButcherBlock;

// Butcher Block: a box that turns the chickens your chicken coops raise into raw meat, feathers and bone.
// Server only. Players install nothing: the block, recipe and loot list are plain XML the game sends to clients.
//
// The butchering runs on the server from two hooks on the vanilla container lock flow:
//   - TEFeatureStorage.OnUnlockedServer     = a player closed a container: if it is a Butcher Block holding
//                                             chickens, start butchering them one by one.
//   - TEFeatureStorage.OnLockResponseServer = a player is opening a container: an open block pauses.
//   - LockManager.UnlockRequestServer       = tells a normal close apart from the server forcing one (keep-alive
//                                             timeout). A forced close never butchers, because the client may
//                                             still send its old copy of the box afterwards.
public class AzraelButcherBlock
{
    public const string Tag = "[ButcherBlock]";
    // From <Version> in the Smart Boxes csproj, so there is no second copy to keep in step.
    public static string Version { get { return typeof(AzraelButcherBlock).Assembly.GetName().Version.ToString(3); } }

    public static bool IsServer
    {
        get
        {
            var cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            return cm != null && cm.IsServer;
        }
    }

    public void InitMod(string featurePath)
    {
        ButcherConfig.ModPath = featurePath;
        ButcherConfig.Load();

        var harmony = new Harmony("azrael.butcherblock");
        foreach (Type t in Features.TypesOf(typeof(AzraelButcherBlock)))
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
        Butcher.Reset();
        ButcherConfig.Resolve();
        if (IsServer) Log.Out(Tag + " " + ButcherConfig.Describe());
    }

    static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (!IsServer) return;
        try { Butcher.Tick(); }
        catch (Exception e) { Log.Warning(Tag + " update failed: " + e); }
    }

    static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _data)
    {
        Butcher.Reset();
    }
}

[HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnUnlockedServer))]
public static class ButcherPatchClosed
{
    static void Prefix(TEFeatureStorage __instance, int _unlockingPlayerId)
    {
        if (!AzraelButcherBlock.IsServer || __instance == null) return;
        try { Butcher.OnContainerClosed(__instance, _unlockingPlayerId); }
        catch (Exception e) { Log.Warning(AzraelButcherBlock.Tag + " close hook failed: " + e); }
    }
}

[HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseServer))]
public static class ButcherPatchOpening
{
    static void Prefix(TEFeatureStorage __instance, int _lockingPlayerID)
    {
        if (!AzraelButcherBlock.IsServer || __instance == null) return;
        try { Butcher.OnContainerOpening(__instance, _lockingPlayerID); }
        catch (Exception e) { Log.Warning(AzraelButcherBlock.Tag + " open hook failed: " + e); }
    }
}

[HarmonyPatch(typeof(LockManager), nameof(LockManager.UnlockRequestServer))]
public static class ButcherPatchForcedUnlock
{
    static void Prefix(bool _isForceUnlocked) { Butcher.InForcedUnlock = _isForceUnlocked; }
    static void Finalizer() { Butcher.InForcedUnlock = false; }
}

public class ConsoleCmdButcherBlock : ConsoleCmdAbstract
{
    public override int DefaultPermissionLevel => 0;
    public override string[] getCommands() => new[] { "butcher", "butcherblock" };
    public override string getDescription() => "Butcher Block: show or reload the settings";
    public override string getHelp() =>
        "butcher          - show how the Butcher Block is set up and what one chicken gives\n" +
        "butcher reload   - re-read settings.txt (takes effect right away)";

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        var con = SingletonMonoBehaviour<SdtdConsole>.Instance;
        if (_params.Count > 0 && _params[0].Equals("reload", StringComparison.OrdinalIgnoreCase))
        {
            ButcherConfig.Load();
            ButcherConfig.Resolve();
            con.Output("Butcher Block reloaded. " + ButcherConfig.Describe());
            return;
        }
        con.Output(ButcherConfig.Describe());
    }
}
