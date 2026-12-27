using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;
using UnityEngine;

// The Drone window (client part): tabs Storage, Ignore list, Recently taken and Settings.
// Its XUi lives in UI/XUi_InGame, not Config, so a server never loads it or sends it to vanilla players.
// This machine adds it when XUi loads (XuiLoadPre), the same way Bait UI does.
public static class DroneXui
{
    public const string Group = "azraelDroneFilter";
    const string WindowName = "windowAzraelDroneFilter";

    static string FileOf(string name) { return Path.Combine(DroneClient.Mod.Path, "UI", "XUi_InGame", name); }

    public static void ApplyIfNeeded(XmlFile xml)
    {
        if (xml == null || xml.XmlDoc == null || xml.XmlDoc.Root == null || DroneClient.Mod == null) return;
        try
        {
            string root = xml.XmlDoc.Root.Name.LocalName;
            if (root == "windows") Apply(xml, "windows.xml", WindowName);
            else if (root == "xui") Apply(xml, "xui.xml", Group);
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] XUi patch: " + e.Message); }
    }

    static void Apply(XmlFile target, string file, string marker)
    {
        if (HasName(target.XmlDoc.Root, marker)) return;
        string path = FileOf(file);
        if (!File.Exists(path)) { Log.Warning("[DroneLootFilter] missing " + path); return; }
        var patch = XmlPatcher.ReadPatchXmlWithFixedModFolders(DroneClient.Mod, path);
        if (patch == null || patch.XmlDoc == null || patch.XmlDoc.Root == null) { Log.Warning("[DroneLootFilter] could not read " + file); return; }
        if (!XmlPatcher.PatchXml(target, patch.XmlDoc.Root, patch, DroneClient.Mod)) Log.Warning("[DroneLootFilter] XUi patch did not apply: " + file);
    }

    // The window was not part of the XUi this HUD was built from (it loaded before the mod could add it): add it now.
    public static bool TryRegister(LocalPlayerUI ui)
    {
        if (ui == null || ui.xui == null || DroneClient.Mod == null) return false;
        try
        {
            if (ui.xui.GetWindowGroupById(Group) != null) return true;
            if (!WindowDataHas(WindowName))
            {
                var patch = XmlPatcher.ReadPatchXmlWithFixedModFolders(DroneClient.Mod, FileOf("windows.xml"));
                if (patch != null && patch.XmlDoc != null && patch.XmlDoc.Root != null)
                {
                    var wrap = new XElement("windows");
                    foreach (var append in patch.XmlDoc.Root.Elements("append"))
                        foreach (var w in append.Elements()) wrap.Add(new XElement(w));
                    Drain(XUiFromXml.Load(new XmlFile(wrap.ToString(), "", "windows", true)));
                }
            }
            var root = MainXuiRoot();
            if (root != null && !HasName(root, Group))
            {
                var patch = XmlPatcher.ReadPatchXmlWithFixedModFolders(DroneClient.Mod, FileOf("xui.xml"));
                if (patch != null && patch.XmlDoc != null && patch.XmlDoc.Root != null)
                    foreach (var append in patch.XmlDoc.Root.Elements("append"))
                        foreach (var g in append.Elements()) root.Add(new XElement(g));
            }
            XUiFromXml.LoadXui(ui.xui, Group);
            var grp = ui.xui.GetWindowGroupById(Group);
            if (grp != null && !grp.Initialized) grp.Init();
            return grp != null;
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] register window: " + e.Message); return false; }
    }

    static bool WindowDataHas(string name)
    {
        var f = typeof(XUiFromXml).GetField("windowData", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        var d = f != null ? f.GetValue(null) as IDictionary : null;
        return d != null && d.Contains(name);
    }

    static XElement MainXuiRoot()
    {
        var f = typeof(XUiFromXml).GetField("mainXuiXmlRoot", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        return f != null ? f.GetValue(null) as XElement : null;
    }

    static bool HasName(XElement root, string name)
    {
        if (root == null) return false;
        foreach (var e in root.DescendantsAndSelf())
        {
            var a = e.Attribute("name");
            if (a != null && a.Value == name) return true;
        }
        return false;
    }

    static void Drain(IEnumerator e) { if (e != null) while (e.MoveNext()) { } }
}

public static class DroneWindowOpener
{
    public static void Toggle(bool forceOpen)
    {
        try
        {
            var ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            if (ui == null || ui.windowManager == null) return;
            var wm = ui.windowManager;
            if (wm.IsWindowOpen(DroneXui.Group)) { if (!forceOpen) wm.Close(DroneXui.Group); return; }
            if (!DroneXui.TryRegister(ui)) { Log.Warning("[DroneLootFilter] the Drone window did not load (see the log above)."); return; }
            wm.Open(DroneXui.Group, true);
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] open window: " + e.Message); }
    }
}

// controller="AzraelDroneFilter, AzraelDroneLootFilter"
public class XUiC_AzraelDroneFilter : XUiController
{
    public const int Rows = 10;
    static readonly string[] TabNames = { "Storage", "Ignore list", "Recently taken", "Settings" };
    static int tab, page;

    class Row { public string Text = "", A, B; public Action OnA, OnB; }
    readonly List<Row> rows = new List<Row>();
    XUiC_TextInput txt;
    int seen = -1;
    bool confirmClear;
    float nextRefresh;

    void Hook(string id, Action a)
    {
        var c = GetChildById(id);
        if (c == null) { Log.Warning("[DroneLootFilter] window: no button " + id); return; }
        c.OnPress += (s, b) => { try { a(); Rebuild(); } catch (Exception e) { Log.Warning("[DroneLootFilter] click " + id + ": " + e.Message); } };
    }

    public override void Init()
    {
        base.Init();
        for (int t = 0; t < TabNames.Length; t++) { int k = t; Hook("tab" + t, () => { tab = k; page = 0; confirmClear = false; }); }
        for (int i = 0; i < Rows; i++)
        {
            int k = i;
            Hook("r" + i + "a", () => { var r = RowAt(k); if (r != null && r.OnA != null) r.OnA(); });
            Hook("r" + i + "b", () => { var r = RowAt(k); if (r != null && r.OnB != null) r.OnB(); });
        }
        Hook("prev", () => { if (page > 0) page--; });
        Hook("next", () => { if (page < Pages - 1) page++; });
        Hook("close", () => xui.playerUI.windowManager.Close(DroneXui.Group));
        Hook("addbtn", Add);
        Hook("heldbtn", () => DroneClient.Run("add held"));
        Hook("clearbtn", () =>
        {
            if (!confirmClear) { confirmClear = true; return; }
            confirmClear = false;
            DroneClient.Run("clear");
        });
        txt = GetChildById("txtAdd") as XUiC_TextInput;
        if (txt != null) txt.OnSubmitHandler += (s, t) => { Add(); Rebuild(); };
    }

    void Add()
    {
        string v = txt != null ? (txt.Text ?? "").Replace("|", "").Replace(";", "").Replace("=", "").Trim() : "";
        if (v.Length == 0) { DroneClient.SetStatus("Type an item name first (* is a wildcard), or use Ignore held item."); return; }
        DroneClient.Run("add " + v);
        txt.Text = "";
    }

    public override void OnOpen() { base.OnOpen(); confirmClear = false; Rebuild(); }

    public override void Update(float _dt)
    {
        base.Update(_dt);
        if (seen != DroneClient.Version || Time.time > nextRefresh) Rebuild();
    }

    int Pages { get { return Mathf.Max(1, (rows.Count + Rows - 1) / Rows); } }
    Row RowAt(int i) { int n = page * Rows + i; return n >= 0 && n < rows.Count ? rows[n] : null; }

    void Rebuild()
    {
        seen = DroneClient.Version;
        nextRefresh = Time.time + 1f;
        rows.Clear();
        switch (tab)
        {
            case 0: BuildStorage(); break;
            case 1: BuildIgnore(); break;
            case 2: BuildRecent(); break;
            default: BuildSettings(); break;
        }
        if (page >= Pages) page = Pages - 1;
        RefreshBindings();
    }

    static string Bar(int used, int cap, Color c)
    {
        const int n = 24;
        int fill = cap > 0 ? Mathf.Clamp(Mathf.RoundToInt(n * (float)used / cap), 0, n) : 0;
        return "[" + DroneClient.Hex(c) + "]" + new string('|', fill) + "[-][555555]" + new string('|', n - fill) + "[-]";
    }

    static string Levels()
    {
        return string.Join(", ", DroneClient.Levels.Select(x => x >= 100 ? "full" : x + "%").ToArray());
    }

    void BuildStorage()
    {
        if (!DroneClient.HasServer) return;
        foreach (var d in DroneClient.Drones)
        {
            var c = DroneClient.ColorFor(d.Pct >= 100 ? 99 : d.Pct);
            if (d.Pct >= 100) c = new Color(1f, 0.3f, 0.3f);
            string name = DroneClient.Drones.Count > 1 ? "Drone " + d.Num : "Your drone";
            rows.Add(new Row { Text = name + "   " + Bar(d.Used, d.Cap, c) + "   " + d.Used + "/" + d.Cap + " slots  (" + (d.Pct >= 100 ? "full" : d.Pct + "%") + ")" });
        }
        bool on = DroneClient.AlertsOn;
        rows.Add(new Row { Text = "Storage alerts: " + (on ? "[80ff80]on[-] at " + Levels() : "[ff8080]off[-]"), A = on ? "Turn off" : "Turn on", OnA = () => DroneClient.Run("alerts " + (on ? "off" : "on")) });
    }

    void BuildIgnore()
    {
        for (int i = 0; i < DroneClient.Ignore.Count; i++)
        {
            string pat = DroneClient.Ignore[i];
            rows.Add(new Row { Text = (i + 1) + ". " + pat, A = "Remove", OnA = () => DroneClient.Run("remove " + pat) });
        }
        foreach (var d in DroneClient.ServerIgnore) rows.Add(new Row { Text = "[aaaaaa](server) " + d + "[-]" });
    }

    void BuildRecent()
    {
        foreach (var kv in DroneClient.Last)
        {
            string name = kv.Key;
            bool already = DroneClient.Ignore.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
            rows.Add(new Row
            {
                Text = kv.Value + "  [aaaaaa][" + name + "][-]",
                A = already ? null : "Ignore",
                OnA = already ? (Action)null : () => DroneClient.Run("add " + name),
            });
        }
    }

    void BuildSettings()
    {
        bool alerts = DroneClient.AlertsOn;
        rows.Add(new Row { Text = "Storage alerts (toasts at " + Levels() + "): " + OnOff(alerts), A = alerts ? "Turn off" : "Turn on", OnA = () => DroneClient.Run("alerts " + (alerts ? "off" : "on")) });
        rows.Add(new Row { Text = "Storage light next to the toolbelt: " + OnOff(ClientSettings.Light), A = ClientSettings.Light ? "Turn off" : "Turn on", OnA = () => { ClientSettings.Light = !ClientSettings.Light; ClientSettings.Save(); } });
        rows.Add(new Row { Text = "Label over the drone: " + OnOff(ClientSettings.Label), A = ClientSettings.Label ? "Turn off" : "Turn on", OnA = () => { ClientSettings.Label = !ClientSettings.Label; ClientSettings.Save(); } });
        rows.Add(new Row { Text = "Label shows within " + Mathf.RoundToInt(ClientSettings.LabelDist) + " m", A = "-", B = "+",
            OnA = () => { ClientSettings.LabelDist = Mathf.Max(5f, ClientSettings.LabelDist - 5f); ClientSettings.Save(); },
            OnB = () => { ClientSettings.LabelDist = Mathf.Min(100f, ClientSettings.LabelDist + 5f); ClientSettings.Save(); } });
        rows.Add(new Row { Text = "Move the light left or right", A = "Left", B = "Right",
            OnA = () => { ClientSettings.LightX = Mathf.Clamp01(ClientSettings.LightX - 0.01f); ClientSettings.Save(); },
            OnB = () => { ClientSettings.LightX = Mathf.Clamp01(ClientSettings.LightX + 0.01f); ClientSettings.Save(); } });
        rows.Add(new Row { Text = "Move the light up or down", A = "Up", B = "Down",
            OnA = () => { ClientSettings.LightY = Mathf.Clamp01(ClientSettings.LightY - 0.01f); ClientSettings.Save(); },
            OnB = () => { ClientSettings.LightY = Mathf.Clamp01(ClientSettings.LightY + 0.01f); ClientSettings.Save(); } });
        rows.Add(new Row { Text = "Window key: " + (ClientSettings.CaptureKey ? "[ffd966]press a key (Delete = none, Esc = cancel)[-]" : ClientSettings.Key == KeyCode.None ? "none" : ClientSettings.Key.ToString()),
            A = "Change", OnA = () => { ClientSettings.CaptureKey = true; },
            B = "Default", OnB = () => { ClientSettings.Key = KeyCode.End; ClientSettings.CaptureKey = false; ClientSettings.Save(); } });
        rows.Add(new Row { Text = "[aaaaaa]Server: Drone Loot Filter " + (DroneClient.HasServer ? DroneClient.ServerVersion : "not answering") + "   This game: " + AzraelDroneLootFilterMod.Version + "[-]" });
    }

    static string OnOff(bool on) { return on ? "[80ff80]on[-]" : "[ff8080]off[-]"; }

    string Info()
    {
        if (!DroneClient.HasServer)
            return DroneClient.ServerHasMod() ? "Waiting for the server..." : "[ff8080]This server doesn't run Drone Loot Filter.[-]";
        if (!string.IsNullOrEmpty(DroneClient.Health)) return "[ff6060]Server warning:[-] " + DroneClient.Health;
        switch (tab)
        {
            case 0: return DroneClient.Drones.Count == 0 ? "None of your drones is out right now." : "How full your drones are. The light and the label use the same colours.";
            case 1: return DroneClient.Ignore.Count == 0 && DroneClient.ServerIgnore.Count == 0 ? "Your drone ignores nothing. Add an item below, or pick one under Recently taken." : "Your Auto-Loot drone leaves these alone (bags, containers and ground items).";
            case 2: return DroneClient.Last.Count == 0 ? "Your drone hasn't taken anything since the server started." : "The last things your drone took. Ignore stops it taking that item.";
            default: return "The light, label and key are saved on this PC. Alerts are saved on the server.";
        }
    }

    public override bool GetBindingValueInternal(ref string value, string name)
    {
        switch (name)
        {
            case "bgcol": value = "28,28,28,235"; return true;
            case "textcol": value = "255,255,255,255"; return true;
            case "title": value = "Drone"; return true;
            case "info": value = Info(); return true;
            case "status": value = DroneClient.StatusText; return true;
            case "page": value = (page + 1) + "/" + Pages; return true;
            case "pagevis": value = Pages > 1 ? "true" : "false"; return true;
            case "addvis": value = tab == 1 ? "true" : "false"; return true;
            case "addtxt": value = "Add"; return true;
            case "heldtxt": value = "Ignore held item"; return true;
            case "cleartxt": value = confirmClear ? "[ff8080]Sure?[-]" : "Clear list"; return true;
            case "closetxt": value = "Close"; return true;
        }
        if (name.Length >= 7 && name.StartsWith("tab") && name.EndsWith("txt"))
        {
            int t;
            if (int.TryParse(name.Substring(3, name.Length - 6), out t) && t >= 0 && t < TabNames.Length)
            {
                value = t == tab ? "[ffd966]" + TabNames[t] + "[-]" : TabNames[t];
                return true;
            }
        }
        if (name.Length >= 3 && name[0] == 'r' && char.IsDigit(name[1]))
        {
            int i = name[1] - '0';
            string what = name.Substring(2);
            var r = RowAt(i);
            switch (what)
            {
                case "vis": value = r != null ? "true" : "false"; return true;
                case "txt": value = r != null ? r.Text : ""; return true;
                case "avis": value = r != null && r.A != null ? "true" : "false"; return true;
                case "atxt": value = r != null && r.A != null ? r.A : ""; return true;
                case "bvis": value = r != null && r.B != null ? "true" : "false"; return true;
                case "btxt": value = r != null && r.B != null ? r.B : ""; return true;
            }
        }
        return base.GetBindingValueInternal(ref value, name);
    }
}
