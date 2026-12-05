using System;
using System.Collections.Generic;
using UnityEngine;

// Bait UI 1.11.0: giving and lending thralls (needs Bait 1.17.0 on the server, which does the real work).
// One window, three uses: pick the player to give or lend a thrall to, accept or decline an offer, take back what you lent.
public static class Transfer
{
    public class OfferInfo { public bool Lend; public string From, Thrall; public int Secs; public float At; public int Left { get { return Mathf.Max(0, Secs - (int)(Time.time - At)); } } }
    public class PlayerInfo { public int EntityId; public string Name; public bool Near; }

    public static OfferInfo Offer;                 // the offer waiting for you (null = none)
    public static string OfferSig = "";
    public static bool OfferNew;                   // a new offer came in: open the popup once nothing else is on screen
    public static readonly List<KeyValuePair<string, string>> LentOut = new List<KeyValuePair<string, string>>();   // thrall, borrower
    public static readonly List<PlayerInfo> Players = new List<PlayerInfo>();   // other online players

    public enum Use { Pick, Offer, Lent }
    public static Use Mode;
    public static bool PickLend;   // Pick: lend (true) or give (false)
    public static int PickIdx;     // Pick: the thrall's roster number

    public static void Clear() { Offer = null; OfferSig = ""; OfferNew = false; LentOut.Clear(); Players.Clear(); }

    public const string Group = "azraelBaitTransfer";

    public static void OpenPick(XUi xui, UiThrall t, bool lend)
    {
        if (t == null) return;
        if (!BaitData.ServerHasTransfer) { BaitData.SetStatus("Giving and lending needs Bait " + BaitData.TransferNeed + " or newer on the server."); return; }
        if (t.Borrowed) { BaitData.SetStatus(t.Label + " is borrowed from " + t.LentBy + ". Use Return instead."); return; }
        Mode = Use.Pick; PickLend = lend; PickIdx = t.Idx;
        Open(xui);
    }

    public static void OpenLent(XUi xui)
    {
        if (!BaitData.ServerHasTransfer) { BaitData.SetStatus("Lending needs Bait " + BaitData.TransferNeed + " or newer on the server."); return; }
        Mode = Use.Lent;
        Open(xui);
    }

    static void Open(XUi xui)
    {
        var wm = xui.playerUI.windowManager;
        foreach (string g in BaitData.RosterGroups) if (wm.IsWindowOpen(g)) wm.Close(g);
        if (wm.IsWindowOpen("azraelBaitStats")) wm.Close("azraelBaitStats");
        BaitXui.TryRegister(xui.playerUI);
        wm.Open(Group, true);
    }

    // Every frame from the HUD: a new offer opens the accept popup when no other window is in the way.
    public static void Tick(LocalPlayerUI ui)
    {
        if (!OfferNew) return;
        if (Offer == null || Offer.Left <= 0) { OfferNew = false; return; }
        var wm = ui.windowManager;
        if (wm.IsCursorWindowOpen() || wm.IsModalWindowOpen() || wm.IsInputActive()) return;
        OfferNew = false;
        Mode = Use.Offer;
        BaitXui.TryRegister(ui);
        wm.Open(Group, true);
        try { Audio.Manager.PlayInsidePlayerHead("ui_skill_purchase"); } catch { }
    }
}

// Referenced as controller="AzraelBaitTransfer, AzraelBaitUI".
public class XUiC_AzraelBaitTransfer : XUiController
{
    const int Rows = 8;
    int page, seen = -1;
    float nextRefresh;

    void Hook(string id, Action a)
    {
        var c = GetChildById(id);
        if (c == null) { Log.Warning("[BaitUI] transfer window: no button " + id); return; }
        c.OnPress += (s, b) => { try { a(); seen = -1; RefreshBindings(); } catch (Exception e) { Log.Warning("[BaitUI] click " + id + ": " + e.Message); } };
    }

    void Close() { xui.playerUI.windowManager.Close(Transfer.Group); }

    static UiThrall Picked { get { return BaitData.Thralls.Find(t => t.Idx == Transfer.PickIdx); } }

    int Count { get { return Transfer.Mode == Transfer.Use.Pick ? Transfer.Players.Count : Transfer.Mode == Transfer.Use.Lent ? Transfer.LentOut.Count : 0; } }

    void Row(int i)
    {
        int n = page * Rows + i;
        if (Transfer.Mode == Transfer.Use.Pick)
        {
            if (n >= Transfer.Players.Count) return;
            var p = Transfer.Players[n];
            var t = Picked;
            if (t == null) { BaitData.SetStatus("That thrall is gone."); return; }
            if (!p.Near) { BaitData.SetStatus(p.Name + " is too far away. Stand next to them first."); return; }
            BaitData.Cmd("/thrall " + (Transfer.PickLend ? "lend " : "give ") + t.Idx + " #" + p.EntityId);
            Close();
            BaitData.TryOpenRoster();
        }
        else if (Transfer.Mode == Transfer.Use.Lent)
        {
            if (n >= Transfer.LentOut.Count) return;
            BaitData.Cmd("/thrall reclaim " + (n + 1));
        }
    }

    public override void Init()
    {
        base.Init();
        for (int i = 0; i < Rows; i++) { int k = i; Hook("tr" + i, () => Row(k)); }
        Hook("tprev", () => { if (page > 0) page--; });
        Hook("tnext", () => { if ((page + 1) * Rows < Count) page++; });
        Hook("taccept", () =>
        {
            if (Transfer.Mode == Transfer.Use.Offer) { BaitData.Cmd("/thrall accept"); Transfer.Offer = null; Close(); }
            else if (Transfer.Mode == Transfer.Use.Lent && Transfer.LentOut.Count > 0) BaitData.Cmd("/thrall reclaim all");
        });
        Hook("tdecline", () =>
        {
            if (Transfer.Mode == Transfer.Use.Offer) { BaitData.Cmd("/thrall decline"); Transfer.Offer = null; }
            Close();
        });
    }

    public override void OnOpen()
    {
        base.OnOpen();
        page = 0; seen = -1;
        Extras.ApplyScale(ViewComponent);
        BaitData.Cmd("/thrall ui", false);
        RefreshBindings();
    }

    public override void Update(float _dt)
    {
        base.Update(_dt);
        if (Transfer.Mode == Transfer.Use.Offer && (Transfer.Offer == null || Transfer.Offer.Left <= 0)) { Close(); return; }
        if (seen != BaitData.Version || Time.time > nextRefresh) { seen = BaitData.Version; nextRefresh = Time.time + 0.5f; RefreshBindings(); }
    }

    string Title()
    {
        switch (Transfer.Mode)
        {
            case Transfer.Use.Pick:
            {
                var t = Picked;
                string what = t == null ? "a thrall" : t.Idx + ". " + t.Label + (t.Level > 0 ? " Lv " + t.Level : "");
                return (Transfer.PickLend ? L.T("Lend") : L.T("Give")) + " " + what + " " + L.T("to") + "...";
            }
            case Transfer.Use.Offer: return Transfer.Offer == null ? L.T("Thrall offer") : (Transfer.Offer.Lend ? L.T("Lend offer") : L.T("Gift offer"));
            default: return L.T("Lent out") + " (" + Transfer.LentOut.Count + ")";
        }
    }

    string Body()
    {
        switch (Transfer.Mode)
        {
            case Transfer.Use.Pick:
                if (Transfer.Players.Count == 0) return "Nobody else is online.";
                return Transfer.PickLend
                    ? "Pick who borrows it. They can use it until you take it back (Lent out, on the thrall page). They have to accept, and be close to you."
                    : "Pick who gets it for good. They have to accept, be close to you and have room for it.";
            case Transfer.Use.Offer:
            {
                var o = Transfer.Offer;
                if (o == null) return "";
                return o.From + (o.Lend ? " wants to lend you " : " wants to give you ") + o.Thrall + "."
                     + (o.Lend ? "\nIt's yours to command until they take it back." : "\nIt becomes yours for good.")
                     + "\nYou have " + o.Left + "s to answer, and you have to stay close to " + o.From + ".";
            }
            default:
                return Transfer.LentOut.Count == 0 ? "You have nothing lent out." : "Click one to take it back now, wherever it is.";
        }
    }

    string RowText(int i)
    {
        int n = page * Rows + i;
        if (Transfer.Mode == Transfer.Use.Pick)
        {
            if (n >= Transfer.Players.Count) return "";
            var p = Transfer.Players[n];
            return p.Name + (p.Near ? "" : "   (" + L.T("too far") + ")");
        }
        if (Transfer.Mode == Transfer.Use.Lent)
        {
            if (n >= Transfer.LentOut.Count) return "";
            var kv = Transfer.LentOut[n];
            return (n + 1) + ". " + kv.Key + "   " + L.T("with") + " " + kv.Value + "   - " + L.T("take back");
        }
        return "";
    }

    public override bool GetBindingValueInternal(ref string value, string name)
    {
        if (name.Length == 6 && name.StartsWith("trtxt", StringComparison.Ordinal) && char.IsDigit(name[5])) { value = RowText(name[5] - '0'); return true; }
        switch (name)
        {
            case "bgcol": value = UiSettings.BgCol; return true;
            case "textcol": value = UiSettings.TextCol; return true;
            case "ttitle": value = Title(); return true;
            case "tbody": value = Body(); return true;
            case "tpage":
            {
                int pages = Mathf.Max(1, (Count + Rows - 1) / Rows);
                value = Count > Rows ? (page + 1) + " / " + pages : "";
                return true;
            }
            case "tprevtxt": value = Count > Rows ? "<" : ""; return true;
            case "tnexttxt": value = Count > Rows ? ">" : ""; return true;
            case "taccepttxt": value = Transfer.Mode == Transfer.Use.Offer ? L.T("Accept") : Transfer.Mode == Transfer.Use.Lent && Transfer.LentOut.Count > 1 ? L.T("Take all back") : ""; return true;
            case "tdeclinetxt": value = Transfer.Mode == Transfer.Use.Offer ? L.T("Decline") : L.T("Close"); return true;
            case "status": value = BaitData.StatusText; return true;
        }
        return base.GetBindingValueInternal(ref value, name);
    }
}
