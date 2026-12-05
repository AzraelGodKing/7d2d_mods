using System;
using System.Collections.Generic;
using UnityEngine;

// Bait 1.17.0: giving and lending thralls to another player. All server side; Bait UI adds buttons, a player picker and
// an accept/decline popup on top of these commands.
//
//   /thrall give <n|name> <player>   hands one thrall over for good, once the other player accepts
//   /thrall lend <n|name> <player>   the other player commands it until you take it back
//   /thrall accept | decline         answer the offer waiting for you
//   /thrall reclaim [n|all]          take lent thralls back, from anywhere (no number: list what you lent out)
//   /thrall return [n|all]           hand borrowed thralls back to their owner
//
// Both players have to be online and within TransferRange of each other, when the offer is made and when it is accepted.
// The receiver has to have room (MaxOwned and any per-creature cap); a thrall you lent out still counts toward yours.
// A lent thrall moves to the borrower's roster with LentBy set to its owner, so every normal command works on it, but the
// borrower can't give, lend, release, kill, retire, rename or evolve it.
public static partial class Thralls
{
    class Offer { public string FromKey, RecId; public int FromId; public bool Lend; public float Until; }
    static readonly Dictionary<string, Offer> offers = new Dictionary<string, Offer>();   // receiver key -> the offer waiting for them

    // Thralls a player holds plus the ones they lent out (those come back, so they keep their place).
    static int HeldCount(string key) { return RosterOf(key).Count + LentOut(key).Count; }

    static int HeldOfClass(string key, string cls)
    {
        int n = 0;
        foreach (var r in RosterOf(key)) if (string.Equals(r.ClassName, cls, StringComparison.OrdinalIgnoreCase)) n++;
        foreach (var r in LentOut(key)) if (string.Equals(r.ClassName, cls, StringComparison.OrdinalIgnoreCase)) n++;
        return n;
    }

    // Everything this owner lent out, in a stable order (roster order of each borrower).
    static List<ThrallRecord> LentOut(string key)
    {
        var l = new List<ThrallRecord>();
        if (key == null) return l;
        foreach (var kv in roster) if (kv.Key != key) foreach (var r in kv.Value) if (r.LentBy == key) l.Add(r);
        return l;
    }

    static bool IsBorrowed(ThrallRecord r) { return r != null && !string.IsNullOrEmpty(r.LentBy) && r.LentBy != r.OwnerKey; }

    // Why this player can't take one more of this creature (null = room).
    static string RoomProblem(string key, string cls, string who)
    {
        int max = MaxOwnedFor(key);
        if (HeldCount(key) >= max) return who + " already hold" + (who == "You" ? "" : "s") + " " + max + " thralls (the limit).";
        int cap = BaitConfig.CapFor(cls);
        if (cap > 0 && HeldOfClass(key, cls) >= cap) return who + " already hold" + (who == "You" ? "" : "s") + " the most " + Pretty(cls) + " this server allows (" + cap + ").";
        return null;
    }

    static EntityPlayer OnlineByKey(string key)
    {
        if (W == null || key == null) return null;
        foreach (var p in W.GetPlayers()) if (p != null && KeyOf(p) == key) return p;
        return null;
    }

    // A player named in a command: "#<entity id>" (what Bait UI sends) or a name (or part of one). Online only.
    static EntityPlayer OnlinePlayer(string s)
    {
        if (W == null || string.IsNullOrEmpty(s)) return null;
        int eid;
        if (s.StartsWith("#") && int.TryParse(s.Substring(1), out eid)) return W.GetEntity(eid) as EntityPlayer;
        EntityPlayer hit = null;
        foreach (var p in W.GetPlayers())
        {
            if (p == null) continue;
            string n = p.EntityName ?? "";
            if (string.Equals(n, s, StringComparison.OrdinalIgnoreCase)) return p;
            if (hit == null && n.IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0) hit = p;
        }
        return hit;
    }

    static bool Near(EntityPlayer a, EntityPlayer b)
    {
        return a != null && b != null && (a.position - b.position).magnitude <= Mathf.Max(1f, BaitConfig.TransferRange);
    }

    static string RangeText() { return Mathf.RoundToInt(Mathf.Max(1f, BaitConfig.TransferRange)) + "m"; }

    // /thrall give|lend <n|name> <player>
    static void OfferCommand(int me, EntityPlayer owner, string key, string[] a, List<ThrallRecord> list, bool lend)
    {
        string verb = lend ? "lend" : "give";
        if (!BaitConfig.ThrallTransfer) { Tell(me, "Giving and lending thralls is turned off on this server."); return; }
        if (a.Length < 4) { Tell(me, "Usage: /thrall " + verb + " <number|name> <player>   (they have to be within " + RangeText() + " and type /thrall accept)"); return; }
        var t = Pick(a[2].ToLowerInvariant(), list);
        if (t.Count != 1) { Tell(me, "Pick one thrall by number or name: /thrall " + verb + " <number|name> <player>"); return; }
        var r = t[0];
        if (IsBorrowed(r)) { Tell(me, Label(r) + " is borrowed from " + NameOfKey(r.LentBy) + ". Hand it back with /thrall return instead."); return; }
        var to = OnlinePlayer(string.Join(" ", a, 3, a.Length - 3));
        string toKey = to != null ? KeyOf(to) : null;
        if (to == null || toKey == null) { Tell(me, "No online player called " + string.Join(" ", a, 3, a.Length - 3) + "."); return; }
        if (toKey == key) { Tell(me, "That's you."); return; }
        if (!Near(owner, to)) { Tell(me, to.EntityName + " has to be within " + RangeText() + " of you."); return; }
        string room = RoomProblem(toKey, r.ClassName, to.EntityName);
        if (room != null) { Tell(me, room); return; }
        // one offer per receiver; a newer one from the same giver replaces theirs
        Offer old;
        if (offers.TryGetValue(toKey, out old) && Time.time <= old.Until && old.FromKey != key) { Tell(me, to.EntityName + " already has an offer waiting. Try again in a moment."); return; }
        int secs = Mathf.Max(10, BaitConfig.TransferOfferSeconds);
        offers[toKey] = new Offer { FromKey = key, FromId = me, RecId = r.Id, Lend = lend, Until = Time.time + secs };
        string what = Label(r);
        Tell(me, (lend ? "Offered to lend " : "Offered ") + what + (lend ? " to " : " to ") + to.EntityName + ". They have " + secs + "s to accept.");
        Notify(to.entityId, owner.EntityName + (lend ? " wants to lend you " : " wants to give you ") + what + ". /thrall accept or /thrall decline (" + secs + "s)");
        Tell(to.entityId, owner.EntityName + (lend ? " wants to lend you " : " wants to give you ") + what + (lend ? " (they can take it back any time)" : " for good") + ". Type /thrall accept or /thrall decline within " + secs + "s.");
    }

    static Offer OfferFor(string key)
    {
        Offer o;
        if (key == null || !offers.TryGetValue(key, out o)) return null;
        if (Time.time > o.Until) { offers.Remove(key); return null; }
        return o;
    }

    // /thrall accept | decline
    static void AnswerCommand(int me, EntityPlayer p, string key, bool accept)
    {
        var o = OfferFor(key);
        if (o == null) { Tell(me, "Nobody is offering you a thrall right now."); return; }
        offers.Remove(key);
        var giver = OnlineByKey(o.FromKey);
        string giverName = giver != null ? giver.EntityName : NameOfKey(o.FromKey);
        if (!accept)
        {
            Tell(me, "Declined.");
            if (giver != null) Notify(giver.entityId, p.EntityName + " declined your thrall.");
            return;
        }
        var r = Find(o.RecId);
        if (r == null || r.OwnerKey != o.FromKey || IsBorrowed(r)) { Tell(me, "That thrall is no longer " + giverName + "'s to hand over."); return; }
        if (giver == null) { Tell(me, giverName + " went offline, so the offer is off."); return; }
        if (!Near(p, giver)) { Tell(me, "You have to be within " + RangeText() + " of " + giverName + " to accept."); Tell(giver.entityId, p.EntityName + " tried to accept, but is too far from you."); return; }
        string room = RoomProblem(key, r.ClassName, "You");
        if (room != null) { Tell(me, room); Tell(giver.entityId, p.EntityName + " has no room for it."); return; }

        Hand(r, key, o.Lend ? o.FromKey : null);
        string label = Label(r);
        if (o.Lend)
        {
            Tell(me, giverName + " lent you " + label + ". It's in your list now; /thrall return hands it back.");
            Notify(giver.entityId, p.EntityName + " borrowed " + label + ". /thrall reclaim takes it back.");
        }
        else
        {
            Tell(me, label + " is yours now, a gift from " + giverName + ".");
            Notify(giver.entityId, p.EntityName + " took " + label + ". It's theirs now.");
        }
        Audit(o.FromId, (o.Lend ? "lent " : "gave ") + label + " to " + p.EntityName);
    }

    // Moves one record to another roster. lentBy: the real owner while it's on loan, null when it's given (or back home).
    static void Hand(ThrallRecord r, string toKey, string lentBy)
    {
        string fromKey = r.OwnerKey;
        DespawnLive(r.Id);
        RosterOf(fromKey).Remove(r);
        if (lentBy == null)
            foreach (var tm in TeamsOf(fromKey)) if (tm.Ids.Remove(r.Id)) teamsDirty = true;   // the old owner's teams forget it
        r.OwnerKey = toKey;
        r.LentBy = lentBy;
        var dst = RosterOf(toKey);
        dst.Add(r);
        // it comes out for the new owner if they have a free active slot (a tethered one stays where it is)
        if (r.Active && !r.Tether && ActiveCount(toKey) > MaxActiveFor(toKey)) r.Active = false;
        nextSpawn.Remove(r.Id); nextSlow = 0f;
        dirty = true;
    }

    // /thrall reclaim [n|all]: the owner takes lent thralls back, wherever they are
    static void ReclaimCommand(int me, string key, string arg)
    {
        var lent = LentOut(key);
        if (lent.Count == 0) { Tell(me, "You have no thralls lent out."); return; }
        if (arg == null)
        {
            Tell(me, "Lent out:");
            for (int i = 0; i < lent.Count; i++) Tell(me, "  " + (i + 1) + ". " + Label(lent[i]) + " with " + NameOfKey(lent[i].OwnerKey));
            Tell(me, "Take one back: /thrall reclaim <number|all>");
            return;
        }
        var t = Pick(arg, lent);
        if (t.Count == 0) { Tell(me, "Usage: /thrall reclaim <number|all>   (/thrall reclaim lists them)"); return; }
        foreach (var r in t)
        {
            string borrower = r.OwnerKey;
            Hand(r, key, null);
            var bp = OnlineByKey(borrower);
            if (bp != null) Notify(bp.entityId, NameOfKey(key) + " took " + Label(r) + " back.");
        }
        Tell(me, t.Count == 1 ? Label(t[0]) + " is back with you." : t.Count + " thralls are back with you.");
    }

    // /thrall return [n|all]: the borrower hands borrowed thralls back
    static void ReturnCommand(int me, EntityPlayer p, string key, string arg, List<ThrallRecord> list)
    {
        var borrowed = list.FindAll(IsBorrowed);
        if (borrowed.Count == 0) { Tell(me, "You have no borrowed thralls."); return; }
        var t = arg == null || arg == "all" ? borrowed : Pick(arg, list).FindAll(IsBorrowed);
        if (t.Count == 0) { Tell(me, "That one isn't borrowed. Usage: /thrall return <number|name|all>"); return; }
        foreach (var r in t)
        {
            string owner = r.LentBy;
            Hand(r, owner, null);
            var op = OnlineByKey(owner);
            if (op != null) Notify(op.entityId, p.EntityName + " gave " + Label(r) + " back.");
        }
        Tell(me, t.Count == 1 ? "Gave " + Label(t[0]) + " back." : "Gave " + t.Count + " thralls back.");
    }

    // Commands a borrower may not use on a borrowed thrall. True (and a reply sent) when this one is refused.
    static readonly string[] OwnerOnlyVerbs = { "release", "kill", "retire", "name", "evolve" };
    static bool BorrowedRefused(int me, string verb, string arg, List<ThrallRecord> list)
    {
        if (Array.IndexOf(OwnerOnlyVerbs, verb) < 0 || arg == null) return false;
        var t = Pick(arg, list);
        var b = t.Find(IsBorrowed);
        if (b == null) return false;
        Tell(me, Label(b) + " is borrowed from " + NameOfKey(b.LentBy) + ", so you can't " + verb + " it. /thrall return hands it back.");
        return true;
    }

    // Once a second: tell the giver when an offer ran out.
    static void TransferTick()
    {
        if (offers.Count == 0) return;
        foreach (var kv in new List<KeyValuePair<string, Offer>>(offers))
        {
            if (Time.time <= kv.Value.Until) continue;
            offers.Remove(kv.Key);
            var giver = OnlineByKey(kv.Value.FromKey);
            if (giver != null) Notify(giver.entityId, NameOfKey(kv.Key) + " didn't answer your thrall offer in time.");
            var rcv = OnlineByKey(kv.Key);
            if (rcv != null) Tell(rcv.entityId, "The thrall offer from " + (giver != null ? giver.EntityName : NameOfKey(kv.Value.FromKey)) + " ran out.");
        }
    }

    // Bait UI records (1.17.0):
    //   OF|<give|lend>|<from>|<thrall>|<seconds left>   the offer waiting for you (OF| when none)
    //   LO|label:borrower,...                            what you lent out, in /thrall reclaim order
    //   PL|eid:name:near,...                             other online players, for the Give/Lend picker (near = within TransferRange)
    static void UiTransferRecords(string key, int me, List<string> l)
    {
        var o = OfferFor(key);
        if (o == null) l.Add("OF|");
        else
        {
            var r = Find(o.RecId);
            // seconds left in 5s steps, so the record (and the push) doesn't change every second
            int left = Mathf.Max(0, Mathf.CeilToInt((o.Until - Time.time) / 5f) * 5);
            l.Add("OF|" + (o.Lend ? "lend" : "give") + "|" + Clean(NameOfKey(o.FromKey)) + "|" + Clean(r != null ? Label(r) : "a thrall") + "|" + left);
        }
        var lo = new List<string>();
        foreach (var r in LentOut(key)) lo.Add(Clean(Label(r)).Replace(',', ' ').Replace(':', ' ') + ":" + Clean(NameOfKey(r.OwnerKey)).Replace(',', ' ').Replace(':', ' '));
        l.Add("LO|" + string.Join(",", lo.ToArray()));
        var pl = new List<string>();
        var meP = W != null ? W.GetEntity(me) as EntityPlayer : null;
        if (W != null && BaitConfig.ThrallTransfer)
            foreach (var p in W.GetPlayers())
            {
                if (p == null || p.entityId == me) continue;
                pl.Add(p.entityId + ":" + Clean(p.EntityName).Replace(',', ' ').Replace(':', ' ') + ":" + (Near(meP, p) ? 1 : 0));
            }
        l.Add("PL|" + string.Join(",", pl.ToArray()));
    }
}
