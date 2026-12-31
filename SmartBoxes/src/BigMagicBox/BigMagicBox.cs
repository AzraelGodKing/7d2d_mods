using System;
using HarmonyLib;
using AzraelSmartBoxes;

namespace AzraelSmartBoxes.BigMagicBox;

// Big Magic Box: a storage box that files its contents into the nearby crates that already hold the same items.
// Server only. Players install nothing: the block, recipe and loot list are plain XML the game sends to clients.
//
// The sorting itself is driven by three server-side hooks on the vanilla lock flow:
//   - TEFeatureStorage.OnUnlockedServer   = a player closed a container: remember when, and if it is a magic
//                                           box, queue a sort run for that player.
//   - TEFeatureStorage.OnLockResponseServer = a player is opening a container: an open box stops its run, and
//                                           the owner opening it lets it grow to its slot count.
//   - LockManager.UnlockRequestServer     = tells a normal close apart from the server forcing one (keep-alive
//                                           timeout). A forced close never sorts, because the client may still
//                                           send its old copy of the box afterwards.
//
// Idea credit: tehAon's Sorting Box (MIT). This is an independent rewrite; the block keeps that mod's
// "sortingBox" name and loot list so a server can swap mods without losing placed boxes.
public class AzraelBigMagicBox
{
    public const string Tag = "[BigMagicBox]";
    // From <Version> in the Smart Boxes csproj, so there is no second copy to keep in step.
    public static string Version { get { return typeof(AzraelBigMagicBox).Assembly.GetName().Version.ToString(3); } }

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
        MagicConfig.ModPath = featurePath;
        MagicConfig.Load();

        var harmony = new Harmony("azrael.bigmagicbox");
        foreach (Type t in Features.TypesOf(typeof(AzraelBigMagicBox)))
        {
            if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try { harmony.CreateClassProcessor(t).Patch(); }
            catch (Exception e) { Log.Warning(Tag + " BROKEN: patch " + t.Name + " failed (the game may have changed): " + e.Message); }
        }

        ModEvents.GameStartDone.RegisterHandler(OnGameStartDone);
        ModEvents.GameUpdate.RegisterHandler(OnGameUpdate);
        ModEvents.WorldShuttingDown.RegisterHandler(OnWorldShuttingDown);
        ModEvents.ChatMessage.RegisterHandler(MagicCommands.OnChat);

        Log.Out(Tag + " " + Version + " loaded. " + MagicConfig.Describe() + " Players do not install this mod.");
    }

    static void OnGameStartDone(ref ModEvents.SGameStartDoneData _data)
    {
        MagicSorter.Reset();
        MagicBlocks.Build();
        MagicRanges.Load();
        if (IsServer) Log.Out(Tag + " Magic box blocks: " + MagicBlocks.Describe() + ".");
    }

    static void OnGameUpdate(ref ModEvents.SGameUpdateData _data)
    {
        if (!IsServer) return;
        try { MagicSorter.Tick(); }
        catch (Exception e) { Log.Warning(Tag + " update failed: " + e); }
    }

    static void OnWorldShuttingDown(ref ModEvents.SWorldShuttingDownData _data)
    {
        MagicSorter.Reset();
    }
}

[HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnUnlockedServer))]
public static class MagicPatchClosed
{
    static void Prefix(TEFeatureStorage __instance, int _unlockingPlayerId)
    {
        if (!AzraelBigMagicBox.IsServer || __instance == null) return;
        try { MagicSorter.OnContainerClosed(__instance, _unlockingPlayerId); }
        catch (Exception e) { Log.Warning(AzraelBigMagicBox.Tag + " close hook failed: " + e); }
    }
}

[HarmonyPatch(typeof(TEFeatureStorage), nameof(TEFeatureStorage.OnLockResponseServer))]
public static class MagicPatchOpening
{
    // Prefix: runs before the server writes the grid to the opening client, so a resize is what they see.
    static void Prefix(TEFeatureStorage __instance, int _lockingPlayerID)
    {
        if (!AzraelBigMagicBox.IsServer || __instance == null) return;
        try { MagicSorter.OnContainerOpening(__instance, _lockingPlayerID); }
        catch (Exception e) { Log.Warning(AzraelBigMagicBox.Tag + " open hook failed: " + e); }
    }
}

[HarmonyPatch(typeof(LockManager), nameof(LockManager.UnlockRequestServer))]
public static class MagicPatchForcedUnlock
{
    static void Prefix(bool _isForceUnlocked) { MagicSorter.InForcedUnlock = _isForceUnlocked; }
    static void Finalizer() { MagicSorter.InForcedUnlock = false; }
}
