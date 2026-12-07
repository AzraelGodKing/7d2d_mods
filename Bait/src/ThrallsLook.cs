using System;
using UnityEngine;

// 1.17.1: a thrall comes back looking the same every time.
//
// Zombies such as Joe, Arlene, the Nurse or the Party Girl have AltMats: two or three colour
// variants of their outfit. The game picks one with a random number seeded by the entity id
// (EModelInstanceAssets.Load), on the server and on every client alike. A thrall gets a new
// entity id each time it is called, revived or reloaded, so it used to come back in a random
// colour. Now its record keeps the variant it had when it was tamed (ThrallRecord.Look), and
// Spawn picks a free entity id whose seed gives that same variant. Nothing has to be sent to
// clients: they work the variant out from the id, as they always do.
// ThrallsKeepLook=false turns it off (random colour each spawn); the look is still recorded, so
// turning it back on brings each thrall back in its own colour.
public static partial class Thralls
{
    // The variant (-1 = the class's own material, 0.. = AltMatNames index) the game shows for this id.
    static int LookFor(EntityClass ec, int entityId)
    {
        if (ec == null || ec.AltMatNames == null || ec.AltMatNames.Length == 0) return -1;
        var rnd = GameRandomManager.Instance.CreateGameRandom(entityId);
        int n = rnd.RandomRange(ec.AltMatNames.Length + 1) - 1;
        GameRandomManager.Instance.FreeGameRandom(rnd);
        return n;
    }

    static EntityClass ClassOf(string className)
    {
        EntityClass ec;
        try { return EntityClass.list.TryGetValue(EntityClass.FromString(className), out ec) ? ec : null; } catch { return null; }
    }

    // Look is stored as "<index>:<material>", or "-1:" for the plain one.
    static string LookText(EntityClass ec, int n)
    {
        return n < 0 || ec == null || ec.AltMatNames == null || n >= ec.AltMatNames.Length ? "-1:" : n + ":" + ec.AltMatNames[n];
    }

    // The first time a thrall is seen alive (when it is tamed, or for thralls tamed before 1.17.1
    // the first time they are out), remember the look it has right now.
    static void RememberLook(EntityAlive e, ThrallRecord rec)
    {
        if (rec == null || e == null || !string.IsNullOrEmpty(rec.Look)) return;
        try
        {
            var ec = ClassOf(rec.ClassName);
            rec.Look = LookText(ec, LookFor(ec, e.entityId));
            dirty = true;
        }
        catch (Exception ex) { Log.Warning("[Bait] could not read the look of " + rec.ClassName + ": " + ex.Message); }
    }

    // Which variant of this class matches the stored look: the same material if the class has it,
    // else the same slot (an evolved Joe -> Radiated Joe keeps its colour), else -1.
    static int WantedLook(ThrallRecord rec, EntityClass ec)
    {
        if (string.IsNullOrEmpty(rec.Look) || ec == null || ec.AltMatNames == null || ec.AltMatNames.Length == 0) return int.MinValue;
        int colon = rec.Look.IndexOf(':');
        string idxText = colon >= 0 ? rec.Look.Substring(0, colon) : rec.Look;
        string mat = colon >= 0 ? rec.Look.Substring(colon + 1) : "";
        int idx;
        if (!int.TryParse(idxText, out idx)) return int.MinValue;
        if (idx < 0) return -1;
        if (mat.Length > 0)
            for (int i = 0; i < ec.AltMatNames.Length; i++)
                if (string.Equals(ec.AltMatNames[i], mat, StringComparison.OrdinalIgnoreCase)) return i;
        return idx < ec.AltMatNames.Length ? idx : -1;
    }

    // A free entity id that gives the thrall its stored look, or -1 to let the game pick one.
    static int IdForLook(ThrallRecord rec, int cid)
    {
        try
        {
            EntityClass ec;
            if (!EntityClass.list.TryGetValue(cid, out ec)) return -1;
            if (!BaitConfig.ThrallsKeepLook) return -1;
            int want = WantedLook(rec, ec);
            if (want == int.MinValue) return -1;
            var w = W;
            int start = EntityFactory.nextEntityID;
            // with 2 or 3 variants one id in 3-4 matches; 500 tries cannot all miss in practice
            for (int id = start; id < start + 500; id++)
            {
                if (w != null && w.GetEntity(id) != null) continue;
                if (LookFor(ec, id) == want) return id;
            }
        }
        catch (Exception ex) { Log.Warning("[Bait] could not pick an id for the look of " + rec.ClassName + ": " + ex.Message); }
        return -1;
    }

    // True when this creature does not wear the thrall's stored look (a carried thrall put down again
    // is a new creature with a random look).
    static bool LookWrong(EntityAlive e, ThrallRecord rec)
    {
        if (!BaitConfig.ThrallsKeepLook) return false;
        try
        {
            var ec = ClassOf(rec.ClassName);
            int want = WantedLook(rec, ec);
            return want != int.MinValue && LookFor(ec, e.entityId) != want;
        }
        catch { return false; }
    }
}
