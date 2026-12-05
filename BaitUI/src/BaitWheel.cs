using System;
using System.Collections.Generic;
using UnityEngine;

// Bait UI 1.11.0: the quick-actions wheel can be set up (asked for by Szendo). 4 to 8 slices, each one any action from
// the list below or a typed /thrall command. Saved on this machine with the other Bait UI settings.
public static class Wheel
{
    public class Act
    {
        public string Id, Name, Cmd;   // Cmd: the /thrall command; null = handled in Run
        public string Need;            // the Bait version it needs on the server (null = any)
    }

    public static readonly Act[] Acts =
    {
        new Act { Id = "followall", Name = "Follow all", Cmd = "follow all" },
        new Act { Id = "stayall", Name = "Stay all", Cmd = "stay all" },
        new Act { Id = "here", Name = "Bring all here", Cmd = "here", Need = BaitData.QolNeed },
        new Act { Id = "stowactive", Name = "Stow active", Cmd = "stow active" },
        new Act { Id = "stowall", Name = "Stow all", Cmd = "stow all" },
        new Act { Id = "callteam", Name = "Call team", Need = BaitData.QolNeed },
        new Act { Id = "retreat", Name = "Retreat!", Cmd = "retreat", Need = BaitData.TransferNeed },
        new Act { Id = "aggressive", Name = "All aggressive", Cmd = "mode all aggressive" },
        new Act { Id = "defensive", Name = "All defensive", Cmd = "mode all defensive" },
        new Act { Id = "passive", Name = "All passive", Cmd = "mode all passive" },
        new Act { Id = "invulnerable", Name = "All invulnerable", Cmd = "mode all invulnerable" },
        new Act { Id = "looked", Name = "Aimed thrall: follow / stay" },
        new Act { Id = "assist", Name = "Party assist on/off", Need = BaitData.TransferNeed },
        new Act { Id = "sentry", Name = "Sentry alerts on/off", Need = BaitData.TransferNeed },
        new Act { Id = "bloodmoon", Name = "Blood moon mode (next)", Need = BaitData.RolesNeed },
        new Act { Id = "pvp", Name = "PvP on/off", Need = BaitData.Batch3Need },
        new Act { Id = "kennelall", Name = "All to kennel", Cmd = "kennel all", Need = BaitData.Batch3Need },
        new Act { Id = "deaths", Name = "Last deaths (chat)", Cmd = "deaths", Need = BaitData.QolNeed },
        new Act { Id = "stats", Name = "My stats (chat)", Cmd = "stats", Need = BaitData.Batch3Need },
        new Act { Id = "roster", Name = "Open the roster" },
        new Act { Id = "custom", Name = "Custom command" },
        new Act { Id = "none", Name = "(empty)" },
    };
    static readonly string[] Defaults = { "followall", "stayall", "here", "stowactive", "callteam", "retreat", "defensive", "aggressive" };

    public const int Max = 8;
    public static int Count = 5;
    public static readonly string[] Slot = (string[])Defaults.Clone();
    public static readonly string[] Custom = { "", "", "", "", "", "", "", "" };

    public static Act Find(string id) { foreach (var a in Acts) if (a.Id == id) return a; return Acts[Acts.Length - 1]; }
    static int IndexOf(string id) { for (int i = 0; i < Acts.Length; i++) if (Acts[i].Id == id) return i; return Acts.Length - 1; }
    public static void Step(int slot, int d) { Slot[slot] = Acts[(IndexOf(Slot[slot]) + d + Acts.Length) % Acts.Length].Id; UiSettings.Save(); }
    public static void ResetAll() { Count = 5; Array.Copy(Defaults, Slot, Max); for (int i = 0; i < Max; i++) Custom[i] = ""; UiSettings.Save(); }

    static bool Ready(Act a) { return a.Need == null || (!string.IsNullOrEmpty(BaitData.ServerVersion) && !BaitData.Older(BaitData.ServerVersion, a.Need)); }

    // what the wheel shows for a slice
    public static string Label(int i)
    {
        var a = Find(Slot[i]);
        if (a.Id == "custom") return Custom[i].Length > 0 ? "/thrall " + Custom[i] : "(type a command)";
        if (a.Id == "callteam") return "Call team" + (BaitData.Teams.Count > 0 ? " " + BaitData.Teams[Mathf.Clamp(BaitData.TeamSel, 0, BaitData.Teams.Count - 1)].Key : " (none)");
        if (a.Id == "assist") return "Party assist: " + (B5.AssistOn ? "on" : "off");
        if (a.Id == "sentry") return "Sentry: " + (B5.SentryOn ? "on" : "off");
        if (a.Id == "pvp") return "PvP: " + (BaitData.PvpOn ? "on" : "off");
        if (BaitData.HasData && !Ready(a)) return a.Name + " (server too old)";
        return a.Name;
    }

    public static bool Load(string k, string v)
    {
        if (k == "wheelslices") { int n; if (int.TryParse(v, out n)) Count = Mathf.Clamp(n, 4, Max); return true; }
        if (k.StartsWith("wheel") && k.Length == 6 && char.IsDigit(k[5])) { int i = k[5] - '0'; if (i < Max) Slot[i] = Find(v.Trim()).Id; return true; }
        if (k.StartsWith("wheelcmd") && k.Length == 9 && char.IsDigit(k[8])) { int i = k[8] - '0'; if (i < Max) Custom[i] = CommandBar.Normalize(v); return true; }
        return false;
    }

    public static string SaveText()
    {
        var sb = new System.Text.StringBuilder("wheelslices=" + Count + "\n");
        for (int i = 0; i < Max; i++)
        {
            sb.Append("wheel").Append(i).Append('=').Append(Slot[i]).Append('\n');
            if (Custom[i].Length > 0) sb.Append("wheelcmd").Append(i).Append('=').Append(Custom[i]).Append('\n');
        }
        return sb.ToString();
    }

    public static void Run(int i, EntityPlayerLocal p)
    {
        if (i < 0 || i >= Count) return;
        var a = Find(Slot[i]);
        if (!Ready(a)) { BaitData.SetStatus(a.Name + " needs Bait " + a.Need + " or newer on the server."); return; }
        if (a.Cmd != null) { BaitData.Cmd("/thrall " + a.Cmd); return; }
        switch (a.Id)
        {
            case "custom": if (Custom[i].Length > 0) BaitData.Cmd("/thrall " + Custom[i]); break;
            case "callteam": if (BaitData.Teams.Count > 0) BaitData.Cmd("/thrall team call " + BaitData.Teams[Mathf.Clamp(BaitData.TeamSel, 0, BaitData.Teams.Count - 1)].Key); break;
            case "assist": BaitData.Cmd("/thrall assist " + (B5.AssistOn ? "off" : "on")); break;
            case "sentry": BaitData.Cmd("/thrall sentry " + (B5.SentryOn ? "off" : "on")); break;
            case "pvp": BaitData.Cmd("/thrall pvp " + (BaitData.PvpOn ? "off" : "on")); break;
            case "bloodmoon":
            {
                string[] modes = { "off", "call", "fight", "both" };
                int m = Array.IndexOf(modes, string.IsNullOrEmpty(BaitData.BmMode) ? "off" : BaitData.BmMode);
                BaitData.Cmd("/thrall bloodmoon " + modes[(m + 1) % modes.Length]);
                break;
            }
            case "looked":
            {
                var t = BaitHud.Aimed(p);
                if (t == null) BaitData.SetStatus("Aim at one of your thralls.");
                else BaitData.Cmd((t.Stay ? "/thrall follow " : "/thrall stay ") + t.Idx);
                break;
            }
            case "roster": BaitData.TryOpenRoster(); break;
        }
    }
}

// The wheel setup window: one row per slice with < > to pick its action and a box for a custom command.
public class XUiC_AzraelBaitWheel : XUiController
{
    readonly XUiC_TextInput[] boxes = new XUiC_TextInput[Wheel.Max];

    void Hook(string id, Action a)
    {
        var c = GetChildById(id);
        if (c == null) { Log.Warning("[BaitUI] wheel setup: no button " + id); return; }
        c.OnPress += (s, b) => { try { a(); RefreshBindings(); } catch (Exception e) { Log.Warning("[BaitUI] click " + id + ": " + e.Message); } };
    }

    public override void Init()
    {
        base.Init();
        for (int i = 0; i < Wheel.Max; i++)
        {
            int k = i;
            Hook("wp" + i, () => Wheel.Step(k, -1));
            Hook("wn" + i, () => Wheel.Step(k, 1));
            boxes[i] = GetChildById("wc" + i) as XUiC_TextInput;
            if (boxes[i] != null) boxes[i].OnChangeHandler += (s, text, fromCode) => { if (fromCode) return; Wheel.Custom[k] = CommandBar.Normalize(text); UiSettings.Save(); };
        }
        Hook("wless", () => { Wheel.Count = Mathf.Max(4, Wheel.Count - 1); UiSettings.Save(); });
        Hook("wmore", () => { Wheel.Count = Mathf.Min(Wheel.Max, Wheel.Count + 1); UiSettings.Save(); });
        Hook("wreset", () => { Wheel.ResetAll(); Fill(); });
        Hook("back", () => { xui.playerUI.windowManager.Close("azraelBaitWheel"); BaitData.TryOpenRoster(); });
        Hook("close", () => xui.playerUI.windowManager.Close("azraelBaitWheel"));
    }

    void Fill() { for (int i = 0; i < Wheel.Max; i++) if (boxes[i] != null) boxes[i].Text = Wheel.Custom[i]; }

    public override void OnOpen() { base.OnOpen(); Fill(); RefreshBindings(); }

    public override bool GetBindingValueInternal(ref string value, string name)
    {
        switch (name)
        {
            case "bgcol": value = UiSettings.BgCol; return true;
            case "textcol": value = UiSettings.TextCol; return true;
            case "wtitle": value = L.T("Wheel setup") + "   (" + L.T("hold") + " " + UiSettings.KeyText(UiSettings.WheelKey) + ")"; return true;
            case "wcounttxt": value = Wheel.Count + " " + L.T("slices"); return true;
            case "wresettxt": value = L.T("Defaults"); return true;
            case "whelp": value = "Pick an action for each slice with < and >. 'Custom command' runs what you type in its box (without /thrall, e.g. mode 2 passive). Slice 1 is at the top, then clockwise; 1-" + Wheel.Count + " also pick a slice while you hold the key."; return true;
            case "rostertxt": value = L.T("Roster"); return true;
            case "closetxt": value = L.T("Close"); return true;
        }
        if (name.Length >= 3 && char.IsDigit(name[name.Length - 1]))
        {
            int i = name[name.Length - 1] - '0';
            if (i >= 0 && i < Wheel.Max)
            {
                string f = name.Substring(0, name.Length - 1);
                switch (f)
                {
                    case "wl": value = (i + 1) + ". " + (Wheel.Slot[i] == "custom" ? L.T("Custom command") : Wheel.Find(Wheel.Slot[i]).Name); return true;
                    case "wv": value = i < Wheel.Count ? "true" : "false"; return true;
                    case "wcvis": value = i < Wheel.Count && Wheel.Slot[i] == "custom" ? "true" : "false"; return true;
                }
            }
        }
        return base.GetBindingValueInternal(ref value, name);
    }
}
