using System;
using System.Collections.Generic;

namespace AzraelSmartBoxes.BigMagicBox;

// "Is this spot friendly land for the player who closed the box?"
// Every active land claim covering the spot is collected, and ALL of them must belong to the player or (with
// AllyClaims) an ally / party member. So where your claim overlaps a stranger's, nothing there is filled, and
// on a PvP server a box can never hand loot to someone else. Outside every claim: no.
// Trader areas follow the world's Trader Protection: only "Claimable" lets a claim count there.
public sealed class MagicCloser
{
    public PersistentPlayerData Player;
    public readonly List<PersistentPlayerData> Party = new List<PersistentPlayerData>();
}

public static class MagicClaims
{
    static readonly List<Chunk> seenChunks = new List<Chunk>();
    static readonly List<PersistentPlayerData> owners = new List<PersistentPlayerData>();

    public static bool IsFriendly(World world, Vector3i pos, MagicCloser closer)
    {
        if (GameStats.GetInt(EnumGameStats.GameModeId) != 1) return true; // creative / editor: no claims
        if (World.SandboxUseTraderArea != TraderAreaStates.Claimable && world.IsWithinTraderArea(pos)) return false;

        CollectOwners(world, pos);
        if (owners.Count == 0) return false;
        foreach (var o in owners)
            if (!Friendly(o, closer)) return false;
        return true;
    }

    static bool Friendly(PersistentPlayerData owner, MagicCloser closer)
    {
        if (owner == closer.Player) return true;
        if (!MagicConfig.AllyClaims) return false;
        if (owner.IsAlly(closer.Player)) return true;
        return MagicConfig.PartyCountsAsAlly && closer.Party.Contains(owner);
    }

    static void CollectOwners(World world, Vector3i pos)
    {
        owners.Clear();
        seenChunks.Clear();
        var players = GameManager.Instance.GetPersistentPlayerList();
        if (players == null) return;
        int size = GameStats.GetInt(EnumGameStats.LandClaimSize);
        int half = (size - 1) / 2;
        int reach = size / 16 + 1;
        try
        {
            for (int dx = -reach; dx <= reach; dx++)
            {
                for (int dz = -reach; dz <= reach; dz++)
                {
                    var chunk = world.GetChunkFromWorldPos(new Vector3i(pos.x - half + dx * 16, pos.y, pos.z - half + dz * 16)) as Chunk;
                    if (chunk == null || seenChunks.Contains(chunk)) continue;
                    seenChunks.Add(chunk);
                    List<Vector3i> claims = chunk.IndexedBlocks["lpblock"];
                    if (claims == null) continue;
                    Vector3i origin = chunk.GetWorldPos();
                    foreach (var local in claims)
                    {
                        Vector3i at = local + origin;
                        if (Math.Abs(at.x - pos.x) > half || Math.Abs(at.z - pos.z) > half) continue;
                        var lc = world.GetTileEntity(at).GetSelfOrFeature<TEFeatureLandClaim>();
                        if (lc == null || !lc.IsPrimary()) continue;
                        var owner = players.GetLandProtectionBlockOwner(at);
                        if (owner != null && world.IsLandProtectionValidForPlayer(owner) && !owners.Contains(owner))
                            owners.Add(owner);
                    }
                }
            }
        }
        finally { seenChunks.Clear(); }
    }
}
