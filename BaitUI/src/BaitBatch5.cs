using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

// Bait UI 1.11.0 (batch 5 picks): creature icons and tier badges in the roster (U14, U63), drag to reorder (U15),
// multi-select (U16), help page (U20), bait counter by the toolbelt (U22), look-and-command key (U23), mode icons over
// thralls (U24), toast position and time (U27), a mini roster beside the inventory (U29), rare creature alerts (U32),
// a blood moon panel (U33), compare (U34), favourites (U35) and a boss bar (U65).
public static class B5
{
    // ---- settings (saved in AzraelBaitUI.txt with the rest)
    public static bool BaitHud = true, ModeIcons = true, InvPanel = true, RareAlert = true, BmPanel = true, BossBar = true, CreatureIcons = true, TierBadges = true;
    public static int ToastPos;   // 0 top, 1 middle, 2 bottom, 3 top left, 4 top right
    public static readonly string[] ToastPosNames = { "Top", "Middle", "Bottom", "Top left", "Top right" };
    public static float ToastSecs = 4f;
    public static KeyCode LookKey = KeyCode.End;   // aim at one of your thralls and press it: follow <-> stay
    public static bool CaptureLook;
    public static readonly HashSet<string> Favs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public static void Load(string k, string v, bool on)
    {
        if (Wheel.Load(k, v)) return;
        switch (k)
        {
            case "baithud": BaitHud = on; break;
            case "modeicons": ModeIcons = on; break;
            case "invpanel": InvPanel = on; break;
            case "rarealert": RareAlert = on; break;
            case "bmpanel": BmPanel = on; break;
            case "bossbar": BossBar = on; break;
            case "creatureicons": CreatureIcons = on; break;
            case "tierbadges": TierBadges = on; break;
            case "toastpos": { int i = Array.FindIndex(ToastPosNames, n => n.Equals(v, StringComparison.OrdinalIgnoreCase)); if (i >= 0) ToastPos = i; break; }
            case "toastsecs": { float f; if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f)) ToastSecs = Mathf.Clamp(f, 2f, 12f); break; }
            case "lookkey": { KeyCode kc; if (v.Equals("none", StringComparison.OrdinalIgnoreCase)) LookKey = KeyCode.None; else if (UiSettings.TryParseKey(v, out kc)) LookKey = kc; break; }
            case "fav": if (v.Length > 0) Favs.Add(v); break;
        }
    }

    static string O(bool b) { return b ? "on" : "off"; }
    public static string SaveText()
    {
        var sb = new StringBuilder();
        sb.Append("baithud=").Append(O(BaitHud)).Append("\nmodeicons=").Append(O(ModeIcons)).Append("\ninvpanel=").Append(O(InvPanel))
          .Append("\nrarealert=").Append(O(RareAlert)).Append("\nbmpanel=").Append(O(BmPanel)).Append("\nbossbar=").Append(O(BossBar))
          .Append("\ncreatureicons=").Append(O(CreatureIcons)).Append("\ntierbadges=").Append(O(TierBadges))
          .Append("\ntoastpos=").Append(ToastPosNames[Mathf.Clamp(ToastPos, 0, ToastPosNames.Length - 1)])
          .Append("\ntoastsecs=").Append(ToastSecs.ToString("0", CultureInfo.InvariantCulture)).Append("\nlookkey=").Append(LookKey).Append('\n');
        foreach (var f in Favs) sb.Append("fav=").Append(f).Append('\n');
        sb.Append(Wheel.SaveText());
        return sb.ToString();
    }

    // ---- favourites (U35): kept by class and taming time, so moving or renaming a thrall keeps its star
    public static string FavKey(UiThrall t) { return t.TamedAt > 0 ? t.Cls + "@" + t.TamedAt : "n" + t.Idx + "@" + t.Cls; }
    public static bool IsFav(UiThrall t) { return t != null && Favs.Count > 0 && Favs.Contains(FavKey(t)); }
    public static void ToggleFav(UiThrall t)
    {
        if (t == null) return;
        string k = FavKey(t);
        if (!Favs.Remove(k)) Favs.Add(k);
        UiSettings.Save();
        BaitData.SetStatus(t.Label + (Favs.Contains(k) ? " is a favourite: it stays at the top of the roster." : " is no longer a favourite."));
    }

    // ---- multi-select (U16): server numbers of the rows picked with Ctrl+click (this session only)
    public static readonly HashSet<int> Multi = new HashSet<int>();
    public static List<UiThrall> Picked()
    {
        var l = new List<UiThrall>();
        foreach (var t in BaitData.Thralls) if (Multi.Contains(t.Idx)) l.Add(t);
        return l;
    }
    public static string PickedText()
    {
        var l = Picked();
        if (l.Count == 0) return "";
        var names = new List<string>();
        foreach (var t in l) names.Add(t.Idx + ". " + t.Label);
        return l.Count + " picked: " + string.Join(", ", names.ToArray()) + "\nCall/Stow, Stay/Follow and Mode on a picked row act on all of them. Ctrl+click a row to pick or unpick it"
             + (l.Count == 2 ? ", or Tools > Compare." : ".");
    }

    // ---- data from the server (Bait 1.17.0)
    public static bool HasB5;            // got an EV record
    public static bool BmOn;
    public static readonly Dictionary<int, int> BmKills = new Dictionary<int, int>();   // roster number -> kills this blood moon
    public static string EventKind = "";
    public static int EventMins;
    public static bool AssistOn, SentryOn = true;
    public class Rare { public int Id; public string Cls; public Vector3 Pos; public float Seen; }
    public static readonly Dictionary<int, Rare> Rares = new Dictionary<int, Rare>();
    static readonly HashSet<int> rareTold = new HashSet<int>();

    public static void Clear()
    {
        HasB5 = false; BmOn = false; BmKills.Clear(); EventKind = ""; EventMins = 0; AssistOn = false; SentryOn = true;
        Rares.Clear(); rareTold.Clear(); Multi.Clear(); Toasts.Clear();
    }

    static int I(string s) { int v; int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v; }
    static float F(string s) { float v; float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); return v; }

    public static void ReadBm(bool on, string list)
    {
        if (on && !BmOn) Toast(L.T("Blood moon") + ": " + L.T("your thralls' kills are counted tonight"), new Color(1f, 0.35f, 0.3f));
        BmOn = on;
        BmKills.Clear();
        foreach (string s in list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { int c = s.IndexOf(':'); if (c > 0) BmKills[I(s.Substring(0, c))] = I(s.Substring(c + 1)); }
    }

    public static void ReadEvent(string kind, int mins, bool assist, bool sentry)
    {
        if (HasB5 && kind.Length > 0 && kind != EventKind) Toast(EventText(kind, mins), new Color(0.55f, 0.9f, 1f));
        HasB5 = true; EventKind = kind; EventMins = mins; AssistOn = assist; SentryOn = sentry;
    }
    public static string EventText(string kind, int mins)
    {
        if (string.IsNullOrEmpty(kind)) return "";
        string w = kind == "half" ? "Taming event: half the meals to tame" : kind == "double" ? "Taming event: double thrall XP" : "Taming event: " + kind;
        return w + (mins > 0 ? " (" + mins + " min left)" : "");
    }

    public static void ReadRare(string list)
    {
        var now = new HashSet<int>();
        foreach (string s in list.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var p = s.Split(':');
            if (p.Length < 5) continue;
            int id = I(p[0]);
            now.Add(id);
            Rare r;
            if (!Rares.TryGetValue(id, out r)) { r = new Rare { Id = id }; Rares[id] = r; }
            r.Cls = p[1]; r.Pos = new Vector3(F(p[2]), F(p[3]), F(p[4])); r.Seen = Time.time;
            if (RareAlert && rareTold.Add(id))
            {
                var me = BaitData.Me;
                string dist = me != null ? "  (" + Mathf.RoundToInt((r.Pos - me.position).magnitude) + " m)" : "";
                Toast(L.T("Rare creature nearby") + ": " + Pretty(r.Cls) + dist, new Color(1f, 0.6f, 0.2f));
                try { Audio.Manager.PlayInsidePlayerHead("ui_waypoint_add"); } catch { }
            }
        }
        foreach (int id in new List<int>(Rares.Keys)) if (!now.Contains(id)) Rares.Remove(id);
        if (rareTold.Count > 200) rareTold.Clear();
    }

    public static string Pretty(string cls) { string l = BaitData.Loc(cls); return string.IsNullOrEmpty(l) ? cls : l; }

    // ---- tiers (U63): the same test the server makes (S77): a "boss" in the name or tags, or an "elite" tag
    static readonly Dictionary<string, int> tierCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    public static int ClientTier(string cls)
    {
        if (string.IsNullOrEmpty(cls) || cls.StartsWith("animal", StringComparison.OrdinalIgnoreCase)) return 0;
        int t;
        if (tierCache.TryGetValue(cls, out t)) return t;
        t = 0;
        try
        {
            if (cls.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) t = 2;
            EntityClass ec;
            if (t == 0 && EntityClass.list.TryGetValue(EntityClass.FromString(cls), out ec) && ec != null && ec.Properties != null && ec.Properties.Values.ContainsKey("Tags"))
            {
                string tags = "," + ec.Properties.Values["Tags"].Replace(" ", "") + ",";
                if (tags.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0) t = 2;
                else if (tags.IndexOf(",elite,", StringComparison.OrdinalIgnoreCase) >= 0) t = 1;
            }
        }
        catch { }
        tierCache[cls] = t;
        return t;
    }
    public static int TierOf(UiThrall t) { return t == null ? 0 : t.Tier == "boss" ? 2 : t.Tier == "elite" ? 1 : string.IsNullOrEmpty(t.Tier) && !BaitData.ServerHasTransfer ? ClientTier(t.Cls) : 0; }
    public static string Badge(int tier) { return !TierBadges || tier == 0 ? "" : tier == 2 ? "[Boss] " : "[Elite] "; }
    public static string BadgeColored(int tier) { return !TierBadges || tier == 0 ? "" : tier == 2 ? "[ff5544][Boss][-] " : "[ffb800][Elite][-] "; }
    public static string Stars(UiThrall t) { return t != null && t.Stars > 0 ? " " + new string('*', Math.Min(5, t.Stars)) : ""; }

    // ---- creature icons (U14): vanilla UI sprites
    public static string Icon(UiThrall t)
    {
        if (t == null) return "";
        int tier = TierOf(t);
        if (tier == 2) return "ui_game_symbol_skull";
        if (t.Cls != null && t.Cls.StartsWith("animal", StringComparison.OrdinalIgnoreCase)) return "ui_game_symbol_tree";
        string c = (t.Cls ?? "").ToLowerInvariant();
        if (tier == 1 || c.EndsWith("radiated") || c.EndsWith("charged") || c.EndsWith("infernal")) return "ui_game_symbol_radiation";
        return "ui_game_symbol_zombie";
    }
    public static string IconCol(UiThrall t)
    {
        if (t == null) return "255,255,255,255";
        int tier = TierOf(t);
        if (tier == 2) return "255,90,70,255";
        if (tier == 1) return "255,190,40,255";
        if (t.Cls != null && t.Cls.StartsWith("animal", StringComparison.OrdinalIgnoreCase)) return "140,220,120,255";
        string c = (t.Cls ?? "").ToLowerInvariant();
        return c.EndsWith("radiated") || c.EndsWith("charged") || c.EndsWith("infernal") ? "120,255,120,255" : c.EndsWith("feral") ? "255,150,110,255" : "220,220,220,255";
    }

    // ---- toasts (U27): tame banner, rare creatures, blood moon and events, at one spot for a set time
    class ToastLine { public string Text; public Color Col; public float At; }
    static readonly List<ToastLine> Toasts = new List<ToastLine>();
    public static void Toast(string text, Color col)
    {
        if (string.IsNullOrEmpty(text)) return;
        Toasts.Add(new ToastLine { Text = text, Col = col, At = Time.time });
        if (Toasts.Count > 4) Toasts.RemoveAt(0);
    }
    public static void DrawToasts(float s, GUIStyle st, Color gold)
    {
        Toasts.RemoveAll(t => Time.time - t.At > ToastSecs);
        if (Toasts.Count == 0) return;
        float w = 640 * s, h = 44 * s;
        for (int i = 0; i < Toasts.Count; i++)
        {
            var t = Toasts[i];
            float age = Time.time - t.At;
            float a = age < 0.3f ? age / 0.3f : age > ToastSecs - 0.7f ? (ToastSecs - age) / 0.7f : 1f;
            float x, y;
            switch (ToastPos)
            {
                case 1: x = Screen.width / 2f - w / 2f; y = Screen.height * 0.42f; break;
                case 2: x = Screen.width / 2f - w / 2f; y = Screen.height - 230 * s - h; break;
                case 3: x = 12 * s; y = Screen.height * 0.12f; break;
                case 4: x = Screen.width - w - 12 * s; y = Screen.height * 0.3f; break;
                default: x = Screen.width / 2f - w / 2f; y = Screen.height * 0.2f; break;
            }
            float dy = (h + 6 * s) * i;
            var r = new Rect(x, ToastPos == 2 ? y - dy : y + dy, w, h);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f * a);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(t.Col.r, t.Col.g, t.Col.b, a);
            GUI.DrawTexture(new Rect(r.x, r.yMax - 3 * s, r.width, 3 * s), Texture2D.whiteTexture);
            GUI.color = new Color(0, 0, 0, 0.9f * a);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), t.Text, st);
            GUI.color = new Color(Mathf.Lerp(t.Col.r, 1f, 0.5f), Mathf.Lerp(t.Col.g, 1f, 0.5f), Mathf.Lerp(t.Col.b, 1f, 0.5f), a);
            GUI.Label(r, t.Text, st);
            GUI.color = old;
        }
    }

    // ---- the thrall page's extra line
    public static string StatsLine(UiThrall t)
    {
        if (t == null) return "";
        var parts = new List<string>();
        int tier = TierOf(t);
        if (tier > 0) parts.Add(tier == 2 ? "Boss thrall" : "Elite thrall");
        if (t.Stars > 0) parts.Add("prestige " + new string('*', Math.Min(5, t.Stars)) + " (" + t.Stars + ")");
        if (t.DayMode >= 0 || t.NightMode >= 0) parts.Add("day " + (t.DayMode >= 0 ? BaitData.ModeWord(t.DayMode) : "-") + ", night " + (t.NightMode >= 0 ? BaitData.ModeWord(t.NightMode) : "-"));
        if (IsFav(t)) parts.Add("favourite");
        if (BmOn) { int k; BmKills.TryGetValue(t.Idx, out k); parts.Add("blood moon kills " + k); }
        return parts.Count == 0 ? "" : string.Join("     ", parts.ToArray()) + "\n";
    }

    // ---- compare (U34)
    public static int CompareA = -1, CompareB = -1;
    public static bool PickCompare()
    {
        var l = Picked();
        if (l.Count >= 2) { CompareA = l[0].Idx; CompareB = l[1].Idx; return true; }
        if (BaitData.SelectedIdx >= 0 && l.Count == 1 && l[0].Idx != BaitData.SelectedIdx) { CompareA = BaitData.SelectedIdx; CompareB = l[0].Idx; return true; }
        BaitData.SetStatus("Ctrl+click two rows on the Thralls tab, then Compare.");
        return false;
    }

    static float Hp(UiThrall t, out string text)
    {
        var e = BaitData.LiveThrall(t);
        if (t.DownLeft > 0) { text = "downed"; return -1; }
        if (e == null) { text = t.Active ? "away" : "stowed"; return -1; }
        text = Mathf.CeilToInt(e.Stats.Health.Value) + " / " + e.GetMaxHealth();
        return e.GetMaxHealth();
    }

    public static string CompareSide(int idx, int other)
    {
        var t = BaitData.Thralls.Find(x => x.Idx == idx);
        var o = BaitData.Thralls.Find(x => x.Idx == other);
        if (t == null) return "(gone)";
        string hpT, hpO;
        float mt = Hp(t, out hpT), mo = o != null ? Hp(o, out hpO) : -1;
        Func<bool, string> up = b => b ? "  [80ff80]+[-]" : "";
        var sb = new StringBuilder();
        sb.Append("[ffd966]").Append(t.Idx).Append(". ").Append(Badge(TierOf(t))).Append(t.Label).Append(Stars(t)).Append("[-]\n");
        sb.Append(t.Pretty).Append('\n');
        sb.Append("Level ").Append(t.Level).Append(up(o != null && t.Level > o.Level)).Append('\n');
        sb.Append("Kills ").Append(t.Kills).Append(up(o != null && t.Kills > o.Kills)).Append('\n');
        sb.Append("Deaths ").Append(t.Deaths).Append(up(o != null && t.Deaths < o.Deaths)).Append('\n');
        sb.Append("Max HP ").Append(hpT).Append(up(o != null && mt > 0 && mo > 0 && mt > mo)).Append('\n');
        sb.Append("Perks ").Append(t.Perks.Length == 0 ? "none" : PerkList(t.Perks)).Append(" (").Append(t.Perks.Length).Append('/').Append(t.PerkSlots).Append(")\n");
        sb.Append("Mode ").Append(BaitData.ModeWord(t.Mode)).Append('\n');
        sb.Append("Auto-revive ").Append(t.AutoRevive ? "on" : "off").Append(", auto-heal ").Append(t.AutoHeal ? "on" : "off").Append('\n');
        if (t.TamedAt > 0) sb.Append("Tamed ").Append(DateTimeOffset.FromUnixTimeSeconds(t.TamedAt).ToLocalTime().ToString("yyyy-MM-dd")).Append('\n');
        if (t.Stars > 0) sb.Append("Prestige stars ").Append(t.Stars).Append('\n');
        if (t.Borrowed) sb.Append("Borrowed from ").Append(t.LentBy).Append('\n');
        return sb.ToString();
    }
    static string PerkList(string perks)
    {
        var l = new List<string>();
        foreach (char c in perks) l.Add(c == 'T' ? "tough" : c == 'H' ? "hit" : c == 'R' ? "regen" : c == 'A' ? "taunt" : c.ToString());
        return string.Join(", ", l.ToArray());
    }

    // ---- help (U20)
    public static int HelpPage;
    public static readonly string[] HelpTitles = { "The roster", "Thrall commands", "Groups, teams and night", "Taming and bait", "Keys and HUD", "Sharing thralls" };
    public static readonly string[] HelpPages =
    {
        "Each row is one thrall. Click a row to pick it (the details show under the list); Ctrl+click to pick several.\n"
      + "Call / Stow: bring it out or put it away.   Stay / Follow: hold position or come with you.\n"
      + "Mode: aggressive (attacks anything), defensive (only what attacks you or it), passive (never fights), invulnerable (can't be hurt, doesn't fight).\n"
      + "Tether: it stays at this spot (daycare).   Heal / Revive: costs plain bait.   Track: a compass marker at any distance.\n"
      + "Page >: the thrall page with perks, guard posts, patrols, evolve, give, lend and more.\n"
      + "Drag a row up or down to move it on the roster. Favourites (thrall page) stay at the top.",

        "/thrall list, call <n>, stow <n|all>, stay <n|all>, follow <n|all>, mode <n|all> <mode>, heal <n>, revive <n>\n"
      + "/thrall name <n> <name>  (a name works anywhere a number does; 'name <n> random' picks one)\n"
      + "/thrall tether <n> [radius], untether <n>, guard <n>, patrol <n> add|start|stop|clear, scout <n>\n"
      + "/thrall perk <n> tough|hit|regen|taunt, evolve <n>, prestige <n>  (high level: back to 1 for a star)\n"
      + "/thrall swap <out> <in>, move <n> up|down|top|<pos>, daynight <n> <day mode> <night mode>\n"
      + "/thrall release <n>, retire <n> yes, where <n>, deaths, top, stats",

        "Groups tab: stow, follow or stay the whole roster, and bring everyone to you.\n"
      + "Teams save which thralls are out; Call team brings that set back.\n"
      + "Blood moon mode: call brings daycare thralls to you for the horde, fight turns the ones with you aggressive.\n"
      + "Retreat (/thrall retreat): every thrall with you runs back to you and is shielded for a moment.\n"
      + "Assist (/thrall assist on|off): your thralls also go for what's hitting a party member near you.\n"
      + "Sentry (/thrall sentry on|off): guards and daycare thralls warn you when hostiles come near.",

        "Throw bait at a zombie or animal and let it eat. The fed tag shows the meals so far; the number needed grows with its level.\n"
      + "Plain bait tames and heals, Rich bait counts double, Feast bait tames Alphas and pays for second chances and evolving.\n"
      + "Elite and boss creatures need more meals. Rare creatures (radiated, charged, elite, boss) nearby show an alert.\n"
      + "Taming events (admins: /thrall event <hours> half|double) can halve the meals or double thrall XP for a while.\n"
      + "The counter by the toolbelt shows your bait and how many auto-revives it covers.",

        "Roster key opens the roster. Hold the wheel key for quick actions.\n"
      + "Look key: aim at one of your thralls and press it to swap it between follow and stay.\n"
      + "Go-to key: aim at a spot; the picked thrall (or all) walks there.\n"
      + "Group keys: follow all, stay all, bring all here. Thrall keys: modifier + 1-9 calls or stows that number.\n"
      + "Display tab: name tags, mode icons, party list, bait counter, boss bar, blood moon panel, inventory panel, toasts.",

        "Give (thrall page): give it to another player for good. Lend: they borrow it until you take it back (Lent out > Reclaim).\n"
      + "The other player has to accept (a popup, or /thrall accept) and be close to you. A borrowed thrall can be returned with Return.\n"
      + "/thrall give <n> <player>, lend <n> <player>, accept, decline, reclaim <n|all>, return <n>"
    };
}

// U20 help and U34 compare: two small windows that only show text.
public class XUiC_AzraelBaitHelp : XUiController
{
    void Hook(string id, Action a)
    {
        var c = GetChildById(id);
        if (c == null) { Log.Warning("[BaitUI] help: no button " + id); return; }
        c.OnPress += (s, b) => { try { a(); RefreshBindings(); } catch (Exception e) { Log.Warning("[BaitUI] click " + id + ": " + e.Message); } };
    }

    public override void Init()
    {
        base.Init();
        Hook("hprev", () => { B5.HelpPage = (B5.HelpPage + B5.HelpPages.Length - 1) % B5.HelpPages.Length; });
        Hook("hnext", () => { B5.HelpPage = (B5.HelpPage + 1) % B5.HelpPages.Length; });
        Hook("back", () => { xui.playerUI.windowManager.Close("azraelBaitHelp"); BaitData.TryOpenRoster(); });
        Hook("close", () => xui.playerUI.windowManager.Close("azraelBaitHelp"));
    }

    public override void OnOpen() { base.OnOpen(); RefreshBindings(); }

    public override bool GetBindingValueInternal(ref string value, string name)
    {
        int p = Mathf.Clamp(B5.HelpPage, 0, B5.HelpPages.Length - 1);
        switch (name)
        {
            case "bgcol": value = UiSettings.BgCol; return true;
            case "textcol": value = UiSettings.TextCol; return true;
            case "htitle": value = L.T("Help") + ": " + B5.HelpTitles[p]; return true;
            case "hbody": value = B5.HelpPages[p]; return true;
            case "hpage": value = (p + 1) + "/" + B5.HelpPages.Length; return true;
            case "rostertxt": value = L.T("Roster"); return true;
            case "closetxt": value = L.T("Close"); return true;
        }
        return base.GetBindingValueInternal(ref value, name);
    }
}

public class XUiC_AzraelBaitCompare : XUiController
{
    float next;

    void Hook(string id, Action a)
    {
        var c = GetChildById(id);
        if (c == null) { Log.Warning("[BaitUI] compare: no button " + id); return; }
        c.OnPress += (s, b) => { try { a(); RefreshBindings(); } catch (Exception e) { Log.Warning("[BaitUI] click " + id + ": " + e.Message); } };
    }

    public override void Init()
    {
        base.Init();
        Hook("cswap", () => { int a = B5.CompareA; B5.CompareA = B5.CompareB; B5.CompareB = a; });
        Hook("back", () => { xui.playerUI.windowManager.Close("azraelBaitCompare"); BaitData.TryOpenRoster(); });
        Hook("close", () => xui.playerUI.windowManager.Close("azraelBaitCompare"));
    }

    public override void OnOpen() { base.OnOpen(); RefreshBindings(); }
    public override void Update(float _dt) { base.Update(_dt); if (Time.time > next) { next = Time.time + 1f; RefreshBindings(); } }

    public override bool GetBindingValueInternal(ref string value, string name)
    {
        switch (name)
        {
            case "bgcol": value = UiSettings.BgCol; return true;
            case "textcol": value = UiSettings.TextCol; return true;
            case "ctitle": value = L.T("Compare") + "   ([80ff80]+[-] = better)"; return true;
            case "cleft": value = B5.CompareSide(B5.CompareA, B5.CompareB); return true;
            case "cright": value = B5.CompareSide(B5.CompareB, B5.CompareA); return true;
            case "cswaptxt": value = L.T("Swap sides"); return true;
            case "rostertxt": value = L.T("Roster"); return true;
            case "closetxt": value = L.T("Close"); return true;
        }
        return base.GetBindingValueInternal(ref value, name);
    }
}

// HUD parts of batch 5.
public partial class BaitHud
{
    // ---- U23: aim at one of your thralls and press the look key: it swaps between follow and stay
    void LookKey(EntityPlayerLocal p)
    {
        var k = B5.LookKey;
        if (k == KeyCode.None || B5.CaptureLook || !Input.GetKeyDown(k)) return;
        var t = AimedThrall(p);
        if (t == null) { BaitData.SetStatus("Aim at one of your thralls."); return; }
        BaitData.Cmd((t.Stay ? "/thrall follow " : "/thrall stay ") + t.Idx);
        B5.Toast(t.Label + ": " + (t.Stay ? L.T("following you") : L.T("holding position")), new Color(0.5f, 0.9f, 1f));
    }

    public static UiThrall Aimed(EntityPlayerLocal p) { return AimedThrall(p); }
    static UiThrall AimedThrall(EntityPlayerLocal p)
    {
        var cam = p.playerCamera;
        if (cam == null) return null;
        var ray = new Ray(cam.transform.position, cam.transform.forward);
        float best = float.MaxValue;
        UiThrall hit = null;
        foreach (var h in Physics.RaycastAll(ray, 40f))
        {
            if (h.collider == null) continue;
            var ent = h.collider.GetComponentInParent<Entity>();
            if (ent == null || h.distance >= best) continue;
            var t = BaitData.Thralls.Find(x => x.EntityId == ent.entityId);
            if (t != null) { best = h.distance; hit = t; }
        }
        if (hit != null) return hit;
        // no collider hit: the thrall closest to the crosshair (within about 4 degrees, 40 m)
        float bestAng = 4f;
        foreach (var t in BaitData.Thralls)
        {
            var e = BaitData.LiveThrall(t);
            if (e == null) continue;
            Vector3 to = e.position - Origin.position + Vector3.up * (e.height * 0.6f) - ray.origin;
            if (to.magnitude > 40f) continue;
            float ang = Vector3.Angle(ray.direction, to);
            if (ang < bestAng) { bestAng = ang; hit = t; }
        }
        return hit;
    }

    // ---- U24: mode icons drawn with small textures made at startup (sword, shield, dove, star)
    static Texture2D[] modeTex;
    static readonly Color[] ModeCols = { new Color(1f, 0.4f, 0.35f), new Color(0.45f, 0.7f, 1f), new Color(0.9f, 1f, 0.9f), new Color(1f, 0.85f, 0.3f) };

    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
        return (p - (a + ab * t)).magnitude;
    }
    static bool InPoly(Vector2 p, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            if ((poly[i].y > p.y) != (poly[j].y > p.y) && p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) inside = !inside;
        return inside;
    }
    static Vector2[] StarPoly()
    {
        var v = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float r = i % 2 == 0 ? 0.48f : 0.2f, a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
            v[i] = new Vector2(0.5f + r * Mathf.Cos(a), 0.53f + r * Mathf.Sin(a));
        }
        return v;
    }
    static Texture2D Rasterize(Func<Vector2, bool> inside)
    {
        const int N = 32, SS = 3;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int c = 0;
                for (int sy = 0; sy < SS; sy++)
                    for (int sx = 0; sx < SS; sx++)
                        if (inside(new Vector2((x + (sx + 0.5f) / SS) / N, 1f - (y + (sy + 0.5f) / SS) / N))) c++;   // shapes are drawn y-down
                px[y * N + x] = new Color(1f, 1f, 1f, c / (float)(SS * SS));
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }
    static void MakeModeTex()
    {
        var star = StarPoly();
        var wing = new[] { new Vector2(0.34f, 0.52f), new Vector2(0.62f, 0.5f), new Vector2(0.28f, 0.12f) };
        var tail = new[] { new Vector2(0.28f, 0.52f), new Vector2(0.04f, 0.4f), new Vector2(0.07f, 0.7f) };
        var beak = new[] { new Vector2(0.84f, 0.38f), new Vector2(0.97f, 0.44f), new Vector2(0.84f, 0.48f) };
        modeTex = new[]
        {
            // aggressive: a sword
            Rasterize(p => SegDist(p, new Vector2(0.86f, 0.1f), new Vector2(0.36f, 0.6f)) < 0.065f
                        || SegDist(p, new Vector2(0.22f, 0.5f), new Vector2(0.5f, 0.78f)) < 0.06f
                        || SegDist(p, new Vector2(0.36f, 0.64f), new Vector2(0.14f, 0.86f)) < 0.055f),
            // defensive: a shield
            Rasterize(p => p.y > 0.08f && p.y < 0.94f && Mathf.Abs(p.x - 0.5f) < (p.y < 0.5f ? 0.38f : 0.38f * (0.94f - p.y) / 0.44f)),
            // passive: a dove
            Rasterize(p => { Vector2 d = p - new Vector2(0.5f, 0.56f); return (d.x * d.x) / (0.3f * 0.3f) + (d.y * d.y) / (0.15f * 0.15f) < 1f
                        || (p - new Vector2(0.76f, 0.43f)).magnitude < 0.1f || InPoly(p, wing) || InPoly(p, tail) || InPoly(p, beak); }),
            // invulnerable: a star
            Rasterize(p => InPoly(p, star)),
        };
    }

    void ModeIcon(Camera cam, EntityPlayerLocal p, EntityAlive e, int mode)
    {
        if (!B5.ModeIcons || (e.position - p.position).magnitude > 45f) return;
        if (modeTex == null) MakeModeTex();
        Vector3 sp = cam.WorldToScreenPoint(e.position - Origin.position + Vector3.up * (e.height + 0.35f));
        if (sp.z <= 0.1f) return;
        float s = Sc, sz = 16 * s, x = sp.x, y = Screen.height - sp.y;
        var r = new Rect(x - sz / 2f, y - 22 * s - sz, sz, sz);
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.8f);
        GUI.DrawTexture(new Rect(r.x + 1, r.y + 1, r.width, r.height), modeTex[Mathf.Clamp(mode, 0, 3)]);
        GUI.color = ModeCols[Mathf.Clamp(mode, 0, 3)];
        GUI.DrawTexture(r, modeTex[Mathf.Clamp(mode, 0, 3)]);
        GUI.color = old;
    }

    // ---- U22: bait counter just above the toolbelt
    void DrawBaitHud()
    {
        if (!B5.BaitHud || !BaitData.BaitCounts || !BaitData.HasData) return;
        float s = Sc;
        int rev = Extras.Cfg("AutoReviveCost", 3), heal = Extras.Cfg("HealBaitCost", 1);
        string txt = L.T("Bait") + " " + BaitData.Plain + "   " + L.T("Rich") + " " + BaitData.Rich + "   " + L.T("Feast") + " " + BaitData.Feast
                   + "     (" + (rev > 0 ? BaitData.Plain / rev : 0) + " " + L.T("revives") + ", " + (heal > 0 ? BaitData.Plain / heal : 0) + " " + L.T("heals") + ")";
        var size = tiny.CalcSize(new GUIContent(txt));
        var r = new Rect(Screen.width / 2f - size.x / 2f - 8 * s, Screen.height - 150 * s, size.x + 16 * s, 20 * s);
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.35f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
        Shadow(new Rect(r.x + 8 * s, r.y, r.width, r.height), txt, tiny, BaitData.Plain < Math.Max(1, rev) ? new Color(1f, 0.55f, 0.45f) : new Color(1f, 0.92f, 0.7f));
    }

    // ---- U65: when one of your thralls fights a boss or elite, a wide bar for that enemy at the top of the screen
    void DrawBossBar(EntityPlayerLocal p)
    {
        if (!B5.BossBar || BaitData.Targets.Count == 0) return;
        EntityAlive best = null; int bestTier = 0; float bestDist = float.MaxValue;
        foreach (int id in BaitData.Targets.Values)
        {
            var e = BaitData.Live(id);
            if (e == null) continue;
            string cls = EntityClass.list.ContainsKey(e.entityClass) ? EntityClass.list[e.entityClass].entityClassName : "";
            int tier = B5.ClientTier(cls);
            if (tier == 0) continue;
            float d = (e.position - p.position).magnitude;
            if (tier > bestTier || (tier == bestTier && d < bestDist)) { best = e; bestTier = tier; bestDist = d; }
        }
        if (best == null) return;
        float s = Sc, w = 560 * s, h = 14 * s;
        float x = Screen.width / 2f - w / 2f, y = 86 * s;
        string cn = B5.Pretty(EntityClass.list[best.entityClass].entityClassName);
        int hp = Mathf.CeilToInt(best.Stats.Health.Value), max = Mathf.Max(1, best.GetMaxHealth());
        var col = bestTier == 2 ? new Color(0.9f, 0.2f, 0.15f) : new Color(1f, 0.65f, 0.1f);
        Shadow(new Rect(x, y - 22 * s, w, 20 * s), (bestTier == 2 ? "[Boss] " : "[Elite] ") + cn + "   " + hp + " / " + max, label, Color.white);
        Bar(new Rect(x, y, w, h), (float)hp / max, col);
    }

    // ---- U32: a marker over rare creatures the server told us about (and the alert toast, from B5.ReadRare)
    void DrawRares(Camera cam, EntityPlayerLocal p)
    {
        if (!B5.RareAlert || B5.Rares.Count == 0) return;
        float s = Sc;
        foreach (var r in B5.Rares.Values)
        {
            var e = BaitData.Live(r.Id);
            Vector3 pos = e != null ? e.position + Vector3.up * (e.height + 0.6f) : r.Pos + Vector3.up * 2.2f;
            Vector3 sp = cam.WorldToScreenPoint(pos - Origin.position);
            if (sp.z <= 0.1f) continue;
            int d = Mathf.RoundToInt((pos - p.position).magnitude);
            float pulse = 0.65f + 0.35f * Mathf.PingPong(Time.time * 2f, 1f);
            Shadow(new Rect(sp.x - 140 * s, Screen.height - sp.y - 22 * s, 280 * s, 20 * s), "<!> " + B5.Pretty(r.Cls) + "  " + d + " m", label, new Color(1f, 0.6f, 0.2f, pulse));
        }
    }

    // ---- U33: a live panel on horde night with each thrall's HP and kills tonight
    void DrawBmPanel()
    {
        if (!B5.BmPanel || !B5.BmOn) return;
        var list = BaitData.Thralls.FindAll(t => t.Active || t.DownLeft > 0);
        if (list.Count == 0) return;
        float s = Sc, rh = 18 * s, w = 300 * s, x = Screen.width - w - 14 * s, y0 = Screen.height * 0.32f;
        int total = 0; foreach (var v in B5.BmKills.Values) total += v;
        var old = GUI.color;
        GUI.color = new Color(0.15f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(x - 6 * s, y0 - 26 * s, w + 12 * s, list.Count * rh + 32 * s), Texture2D.whiteTexture);
        GUI.color = old;
        Shadow(new Rect(x, y0 - 24 * s, w, 20 * s), L.T("Blood moon") + "   " + total + " " + L.T("kills"), small, new Color(1f, 0.4f, 0.35f));
        for (int i = 0; i < list.Count && i < 16; i++)
        {
            var t = list[i];
            float y = y0 + i * rh;
            int k; B5.BmKills.TryGetValue(t.Idx, out k);
            var e = BaitData.LiveThrall(t);
            float f = e != null ? HpFrac(e) : 0f;
            Shadow(new Rect(x, y, w - 110 * s, rh), t.Label, tiny, t.DownLeft > 0 ? Color.grey : UiSettings.NameColorFor(t));
            if (t.DownLeft > 0) Shadow(new Rect(x + w - 108 * s, y, 70 * s, rh), "down", tiny, Color.grey);
            else Bar(new Rect(x + w - 108 * s, y + 6 * s, 70 * s, 6 * s), f, HpColor(f));
            Shadow(new Rect(x + w - 32 * s, y, 32 * s, rh), k.ToString(), tiny, new Color(1f, 0.85f, 0.5f));
        }
    }

    // ---- U29: a mini roster beside the inventory; click a row to call or stow it
    readonly List<KeyValuePair<Rect, UiThrall>> invRows = new List<KeyValuePair<Rect, UiThrall>>();
    static bool InventoryOpen()
    {
        try { var ui = LocalPlayerUI.GetUIForPrimaryPlayer(); return ui != null && ui.windowManager != null && ui.windowManager.IsWindowOpen("backpack"); }
        catch { return false; }
    }
    void DrawInvPanel()
    {
        invRows.Clear();
        if (!B5.InvPanel || !BaitData.HasData || BaitData.Thralls.Count == 0 || !InventoryOpen()) return;
        float s = Sc * 0.85f, rh = 22 * s, w = 250 * s, x = Screen.width - w - 10 * s, y0 = 70 * s;
        var list = BaitData.View();
        int n = Mathf.Min(list.Count, 14);
        var old = GUI.color;
        GUI.color = UiSettings.HudBack.a < 0.5f ? new Color(0, 0, 0, 0.55f) : UiSettings.HudBack;
        GUI.DrawTexture(new Rect(x - 6 * s, y0 - 26 * s, w + 12 * s, n * rh + 32 * s), Texture2D.whiteTexture);
        GUI.color = old;
        Shadow(new Rect(x, y0 - 24 * s, w, 20 * s), L.T("Thralls") + "  " + BaitData.ActiveCount + "/" + BaitData.MaxActive + "   (click: call / stow)", tiny, Gold);
        for (int i = 0; i < n; i++)
        {
            var t = list[i];
            var r = new Rect(x, y0 + i * rh, w, rh - 2);
            invRows.Add(new KeyValuePair<Rect, UiThrall>(r, t));
            if (r.Contains(Event.current.mousePosition)) { GUI.color = new Color(1f, 1f, 1f, 0.12f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old; }
            var e = BaitData.LiveThrall(t);
            float f = e != null ? HpFrac(e) : 0f;
            string state = t.DownLeft > 0 ? "down" : !t.Active ? "stowed" : e == null ? "away" : "";
            Shadow(new Rect(r.x + 2, r.y, w - 80 * s, rh), (B5.IsFav(t) ? "* " : "") + t.Idx + ". " + (t.Level > 0 ? "Lv" + t.Level + " " : "") + t.Label, tiny, t.Active ? UiSettings.NameColorFor(t) : Color.grey);
            if (state.Length > 0) Shadow(new Rect(r.xMax - 74 * s, r.y, 74 * s, rh), state, tiny, Color.grey);
            else Bar(new Rect(r.xMax - 72 * s, r.y + 7 * s, 70 * s, 6 * s), f, t.Mode == 3 ? InvColor : HpColor(f));
        }
    }
    void InvPanelClick()
    {
        var ev = Event.current;
        if (ev == null || ev.type != EventType.MouseDown || ev.button != 0 || invRows.Count == 0) return;
        foreach (var kv in invRows)
            if (kv.Key.Contains(ev.mousePosition)) { BaitData.Cmd((kv.Value.Active ? "/thrall stow " : "/thrall call ") + kv.Value.Idx); ev.Use(); return; }
    }

    void DrawB5(Camera cam, EntityPlayerLocal p, bool hud, bool edit)
    {
        if (hud)
        {
            DrawBaitHud();
            DrawBossBar(p);
            DrawRares(cam, p);
            DrawBmPanel();
        }
        if (edit) DrawInvPanel(); else invRows.Clear();
        if (hud || edit) B5.DrawToasts(Sc, BannerStyleB5(), Gold);
    }
    GUIStyle toastStyle;
    GUIStyle BannerStyleB5()
    {
        if (toastStyle == null || toastStyle.fontSize != Mathf.RoundToInt(20 * Sc)) toastStyle = new GUIStyle(label) { fontSize = Mathf.RoundToInt(20 * Sc) };
        return toastStyle;
    }
}
