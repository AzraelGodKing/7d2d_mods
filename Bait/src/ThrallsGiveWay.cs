using System.Collections.Generic;
using UnityEngine;

// 1.18.0: thralls stay out of the player's way.
// - Followers walk to their own spot behind and to the side of the owner, not onto the owner (FollowSpot).
// - EAIGiveWay: a thrall that is not fighting steps aside when a player comes within GiveWayRadius of it, or when it
//   stands in front of a player who is walking or aiming its way (GiveWayAhead metres, GiveWayAngle degrees each side).
//   Followers, held, daycare and patrol thralls all do it; the follow, tether and patrol tasks bring them back after.
public static partial class Thralls
{
    class PlayerTrack { public Vector3 Pos, Vel; public float Time; }
    static readonly Dictionary<int, PlayerTrack> playerTracks = new Dictionary<int, PlayerTrack>();

    // Flat walking velocity of a player, from its position over the last quarter second (a remote player's
    // motion is not reliable on the server).
    public static Vector3 PlayerVelocity(EntityPlayer p)
    {
        float now = Time.time;
        PlayerTrack t;
        if (!playerTracks.TryGetValue(p.entityId, out t))
        {
            if (playerTracks.Count > 256) playerTracks.Clear();
            playerTracks[p.entityId] = new PlayerTrack { Pos = p.position, Time = now };
            return Vector3.zero;
        }
        float dt = now - t.Time;
        if (dt >= 0.25f)
        {
            Vector3 d = p.position - t.Pos; d.y = 0f;
            t.Vel = dt > 2f ? Vector3.zero : d / dt;
            t.Pos = p.position;
            t.Time = now;
        }
        return t.Vel;
    }

    // Which way a player is heading: walking direction when moving, else where it looks.
    public static Vector3 PlayerHeading(EntityPlayer p, out bool moving)
    {
        Vector3 v = PlayerVelocity(p);
        moving = v.sqrMagnitude > 0.8f * 0.8f;
        Vector3 f = moving ? v : Quaternion.Euler(0f, p.rotation.y, 0f) * Vector3.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) f = Vector3.forward;
        return f.normalized;
    }

    static bool Aiming(EntityPlayer p)
    {
        try { return p.AimingGun; } catch { return false; }
    }

    // The player this thrall is in the way of, if any, and how far it should get from them.
    public static EntityPlayer InWayOf(EntityAlive e)
    {
        if (!BaitConfig.GiveWay || e == null || e.world == null) return null;
        EntityPlayer best = null;
        float bestD = float.MaxValue;
        float near = Mathf.Max(0.5f, BaitConfig.GiveWayRadius);
        float ahead = Mathf.Max(near, BaitConfig.GiveWayAhead);
        float cos = Mathf.Cos(Mathf.Clamp(BaitConfig.GiveWayAngle, 1f, 89f) * Mathf.Deg2Rad);
        foreach (var p in e.world.Players.list)
        {
            if (p == null || p.IsDead() || p.AttachedToEntity != null || p.IsSpectator) continue;
            Vector3 d = e.position - p.position;
            if (Mathf.Abs(d.y) > 2.5f) continue;   // another floor
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > ahead) continue;
            bool inWay = dist < near;
            if (!inWay && dist > 0.01f)
            {
                bool moving;
                Vector3 h = PlayerHeading(p, out moving);
                if (moving || Aiming(p)) inWay = Vector3.Dot(h, d / dist) >= cos;
            }
            if (inWay && dist < bestD) { bestD = dist; best = p; }
        }
        return best;
    }

    // How far a follower may be before it walks back: the player's follow distance, but never so close that its own
    // spot behind the owner would count as in the way.
    public static float FollowStartDistance(EntityAlive e)
    {
        float fd = FollowDistanceFor(e.entityId);
        return BaitConfig.GiveWay ? Mathf.Max(fd, BaitConfig.GiveWayRadius + 2f) : fd;
    }

    // A spot to step to: off to the side of the player's path (the side the thrall is already on) and a bit back.
    public static Vector3 AsideSpot(EntityAlive e, EntityPlayer p)
    {
        bool moving;
        Vector3 h = PlayerHeading(p, out moving);
        Vector3 side = new Vector3(-h.z, 0f, h.x);
        Vector3 d = e.position - p.position; d.y = 0f;
        float s = Vector3.Dot(d, side);
        if (Mathf.Abs(s) < 0.2f) s = (e.entityId & 1) == 0 ? 1f : -1f;
        float out_ = Mathf.Max(BaitConfig.GiveWayRadius + 1.5f, 3f);
        Vector3 goal = p.position + side * Mathf.Sign(s) * out_ - h * 1.5f;
        return Standable(e.world, goal, e.position);
    }

    // Each follower gets its own spot behind the owner, fanned out to the sides by entity id, so they don't pile onto
    // the owner or each other. Falls back to the owner's position when that spot is inside a wall or over a drop.
    public static Vector3 FollowSpot(EntityAlive e, EntityAlive o, float followDist)
    {
        if (!BaitConfig.FollowBehind) return o.position;
        var op = o as EntityPlayer;
        bool moving = false;
        Vector3 h = op != null ? PlayerHeading(op, out moving) : Quaternion.Euler(0f, o.rotation.y, 0f) * Vector3.forward;
        h.y = 0f; if (h.sqrMagnitude < 0.0001f) h = Vector3.forward; h.Normalize();
        Vector3 side = new Vector3(-h.z, 0f, h.x);
        int slot = Mathf.Abs(e.entityId) % 5 - 2;   // -2..2
        float back = Mathf.Clamp(followDist * 0.5f, 2f, 6f);
        if (BaitConfig.GiveWay) back = Mathf.Max(back, BaitConfig.GiveWayRadius + 1f);   // never inside the give-way circle
        Vector3 goal = o.position - h * back + side * (slot * 1.2f);
        return Standable(o.world, goal, o.position);
    }

    // Nearest standable spot (air for two blocks over something solid) within a block or two up or down of goal.
    static Vector3 Standable(World w, Vector3 goal, Vector3 fallback)
    {
        if (w == null) return fallback;
        try
        {
            int x = Mathf.FloorToInt(goal.x), z = Mathf.FloorToInt(goal.z), y0 = Mathf.FloorToInt(goal.y + 0.1f);
            foreach (int dy in new[] { 0, 1, -1, 2, -2 })
            {
                int y = y0 + dy;
                if (Solid(w, x, y, z) || Solid(w, x, y + 1, z) || !Solid(w, x, y - 1, z)) continue;
                if (w.GetBlock(x, y, z).isWater) continue;
                return new Vector3(x + 0.5f, y, z + 0.5f);
            }
        }
        catch { }
        return fallback;
    }

    static bool Solid(World w, int x, int y, int z)
    {
        var bv = w.GetBlock(x, y, z);
        return !bv.isair && bv.Block != null && bv.Block.IsCollideMovement;
    }
}

// Step aside for players (see Thralls.InWayOf). Runs before follow/tether/patrol, never while fighting or scouting.
public class EAIGiveWay : EAIBase
{
    EntityPlayer player;
    Vector3 goal;
    float until, nextRepath, cooldown;

    public EAIGiveWay() { MutexBits = 3; }

    public override void Init(EntityAlive _theEntity) { base.Init(_theEntity); executeDelay = 0.25f; }

    bool Free()
    {
        Vector3 g;
        return theEntity.GetAttackTarget() == null && !Thralls.ScoutGoal(theEntity.entityId, out g) && !theEntity.IsDead();
    }

    public override bool CanExecute()
    {
        if (Time.time < cooldown || !Free()) return false;
        player = Thralls.InWayOf(theEntity);
        return player != null;
    }

    public override bool Continue()
    {
        if (!Free() || Time.time > until || player == null || player.IsDead()) return false;
        if (Thralls.InWayOf(theEntity) == player) return true;
        // clear of them: finish the step unless it is already there
        Vector3 d = goal - theEntity.position; d.y = 0f;
        return d.sqrMagnitude > 0.6f * 0.6f;
    }

    public override void Start()
    {
        until = Time.time + 3f;
        nextRepath = 0f;
    }

    public override void Update()
    {
        if (player == null || Time.time < nextRepath) return;
        nextRepath = Time.time + 0.5f;
        goal = Thralls.AsideSpot(theEntity, player);
        theEntity.FindPath(goal, theEntity.GetMoveSpeedPanic(), false, this);
    }

    public override void Reset()
    {
        theEntity.navigator?.clearPath();
        player = null;
        cooldown = Time.time + 0.75f;
    }
}
