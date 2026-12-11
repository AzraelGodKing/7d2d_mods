using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// Level-up toasts, gathered.
// The game shows toasts one after another for a few seconds each. A high-level thrall on a kill streak (or catch-up and
// boss XP) used to send one toast per level, so the client's queue grew and "reached level 157" showed up while the
// thrall was already level 266. Now level-ups wait LevelToastSeconds and go out as one toast per player with the
// latest level, so nothing piles up. Players running Bait UI see levels in its roster instead and get no toast.
public static partial class Thralls
{
    class PendingLevel { public int Owner; public ThrallRecord Rec; public int From; public float Since; }
    static readonly Dictionary<string, PendingLevel> pendingLevels = new Dictionary<string, PendingLevel>();

    static void QueueLevelToast(int ownerId, ThrallRecord rec, int from)
    {
        if (ownerId < 0 || rec == null) return;
        if (uiClients.Contains(ownerId) && !BaitConfig.LevelToastsWithUi) return;
        PendingLevel p;
        if (pendingLevels.TryGetValue(rec.Id, out p) && p.Owner == ownerId) return;   // already waiting: it reports the level at send time
        pendingLevels[rec.Id] = new PendingLevel { Owner = ownerId, Rec = rec, From = from, Since = Time.time };
    }

    // Called once a second. When a player's oldest waiting level-up is old enough, all of theirs go out as one toast.
    static void LevelToastTick(float now)
    {
        if (pendingLevels.Count == 0) return;
        var byOwner = new Dictionary<int, List<PendingLevel>>();
        foreach (var p in pendingLevels.Values)
        {
            List<PendingLevel> l;
            if (!byOwner.TryGetValue(p.Owner, out l)) byOwner[p.Owner] = l = new List<PendingLevel>();
            l.Add(p);
        }
        float wait = Mathf.Max(0f, BaitConfig.LevelToastSeconds);
        foreach (var kv in byOwner)
        {
            float oldest = float.MaxValue;
            foreach (var p in kv.Value) oldest = Mathf.Min(oldest, p.Since);
            if (now - oldest < wait) continue;
            foreach (var p in kv.Value) pendingLevels.Remove(p.Rec.Id);
            // Bait UI may have said hello while these waited.
            if (uiClients.Contains(kv.Key) && !BaitConfig.LevelToastsWithUi) continue;
            try { Notify(kv.Key, LevelToastText(kv.Value)); } catch (Exception e) { Dbg("level toast: " + e.Message); }
        }
    }

    static string LevelToastText(List<PendingLevel> ups)
    {
        if (ups.Count == 1)
        {
            var p = ups[0]; var r = p.Rec;
            int gained = r.Level - p.From;
            string s = LevelName(r) + " reached level " + r.Level + (gained > 1 ? " (+" + gained + ")" : "") + ".";
            if (PerkSlots(r.Level) > PerkSlots(p.From))
                s += " A perk slot opened: /thrall perk " + (RosterOf(r.OwnerKey).IndexOf(r) + 1) + " tough|hit|regen|taunt";
            return s;
        }
        var sb = new StringBuilder("Level ups: ");
        bool perk = false;
        for (int i = 0; i < ups.Count; i++)
        {
            var p = ups[i];
            if (i > 0) sb.Append(", ");
            if (i == 3) { sb.Append("and ").Append(ups.Count - 3).Append(" more"); break; }
            sb.Append(LevelName(p.Rec)).Append(' ').Append(p.Rec.Level);
        }
        foreach (var p in ups) if (PerkSlots(p.Rec.Level) > PerkSlots(p.From)) perk = true;
        sb.Append('.');
        if (perk) sb.Append(" A perk slot opened: /thrall perks");
        return sb.ToString();
    }

    static string LevelName(ThrallRecord r)
    {
        return string.IsNullOrEmpty(r.Name) ? Pretty(r.ClassName) : r.Name;
    }
}
