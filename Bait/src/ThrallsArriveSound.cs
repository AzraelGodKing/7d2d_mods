using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// 1.19.0 arrival sound (ThrallArriveSound): when a tamed elite, mini-boss or boss comes into a player's render range,
// that player hears the creature's own alert sound once (snakealert for PROJECT Z's Nagaina, and so on). The game
// already replays the creature's animation state then (SyncAnimParameters), which is the "boss movements" players see;
// this adds the sound to go with it. Bait strips boss auras off thralls, so the wild boss warning sound is gone and stays
// gone: this is the creature's own voice, played once, for owner and everyone else alike.
//
// "Comes into render range" is the moment the server starts sending the creature to that player
// (NetEntityDistributionEntry.updatePlayerEntity adds the player to trackedPlayers and sends the spawn package).
// Render range is wider than a creature sound carries, so when the thrall is further away than ThrallArriveSoundNear,
// the sound is played that far from the player in the thrall's direction: audible, and from the right side.
// The sound goes only to the player who just loaded the thrall (NetPackageSoundAtPosition to their entity id), so
// players nearby don't hear it again. Server side only: players install nothing.
public static partial class Thralls
{
    struct ArriveSound { public int PlayerId, ThrallId; public float At; }
    static readonly List<ArriveSound> arriveQueue = new List<ArriveSound>();
    static readonly Dictionary<long, float> arriveLast = new Dictionary<long, float>();

    // Called on the server the moment a thrall starts being sent to a player.
    public static void OnThrallLoadedFor(Entity thrall, EntityPlayer player)
    {
        var th = thrall as EntityAlive;
        if (th == null || player == null || th.IsDead() || string.IsNullOrEmpty(th.soundAlert)) return;
        if (BigTier(th) < Math.Max(1, BaitConfig.ThrallArriveSoundMinTier)) return;
        float now = Time.time, last;
        long key = ((long)player.entityId << 32) | (uint)th.entityId;
        if (arriveLast.TryGetValue(key, out last) && now - last < BaitConfig.ThrallArriveSoundCooldown) return;
        arriveLast[key] = now;
        // a short wait so the model is on the player's screen first
        arriveQueue.Add(new ArriveSound { PlayerId = player.entityId, ThrallId = th.entityId, At = now + Mathf.Max(0f, BaitConfig.ThrallArriveSoundDelay) });
    }

    static void ArriveSoundTick(World world, float now)
    {
        for (int i = arriveQueue.Count - 1; i >= 0; i--)
        {
            var a = arriveQueue[i];
            if (now < a.At) continue;
            arriveQueue.RemoveAt(i);
            var player = world.GetEntity(a.PlayerId) as EntityPlayer;
            var th = world.GetEntity(a.ThrallId) as EntityAlive;
            if (player == null || th == null || th.IsDead() || !IsThrall(th.entityId) || string.IsNullOrEmpty(th.soundAlert)) continue;
            Vector3 pos = th.position;
            Vector3 off = pos - player.position;
            float near = Mathf.Max(2f, BaitConfig.ThrallArriveSoundNear);
            if (off.magnitude > near) pos = player.position + off.normalized * near;
            try
            {
                if (player is EntityPlayerLocal) Audio.Manager.Play(pos, th.soundAlert);   // host of a listen server
                else SingletonMonoBehaviour<ConnectionManager>.Instance.SendPackage(
                    NetPackageManager.GetPackage<NetPackageSoundAtPosition>().Setup(pos, th.soundAlert, AudioRolloffMode.Logarithmic, (int)near, th.entityId, 1f),
                    false, player.entityId);
                if (BaitConfig.Debug) Log.Out("[Bait] arrival sound " + th.soundAlert + " of thrall #" + th.entityId + " for player #" + player.entityId);
            }
            catch (Exception e) { Log.Warning("[Bait] arrival sound: " + e.Message); }
        }
        if (arriveLast.Count > 512)
        {
            var old = new List<long>();
            foreach (var kv in arriveLast) if (now - kv.Value > BaitConfig.ThrallArriveSoundCooldown) old.Add(kv.Key);
            foreach (var k in old) arriveLast.Remove(k);
        }
    }

    static void ArriveSoundReset() { arriveQueue.Clear(); arriveLast.Clear(); }
}

[HarmonyPatch(typeof(NetEntityDistributionEntry), nameof(NetEntityDistributionEntry.updatePlayerEntity))]
public static class ThrallArriveSoundPatch
{
    // Runs for every entity and player each network tick, so the prefix only does a dictionary and a set lookup.
    static void Prefix(NetEntityDistributionEntry __instance, EntityPlayer _ep, out bool __state)
    {
        __state = BaitConfig.ThrallArriveSound && _ep != null && __instance.trackedEntity != null
            && Thralls.IsThrall(__instance.trackedEntity.entityId) && !__instance.trackedPlayers.Contains(_ep);
    }

    static void Postfix(NetEntityDistributionEntry __instance, EntityPlayer _ep, bool __state)
    {
        if (!__state || !__instance.trackedPlayers.Contains(_ep)) return;
        try { Thralls.OnThrallLoadedFor(__instance.trackedEntity, _ep); }
        catch (Exception e) { Log.Warning("[Bait] arrival sound check: " + e.Message); }
    }
}
