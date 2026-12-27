using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using UnityEngine;

// Client part (1.3.0): the same mod on a player's own game. It never runs the filter itself; it asks the server for
// the numbers ("/daiui hello") and the server answers with hidden whispers (Tag ...) that are swallowed before chat
// shows them. Draws the storage light and the label over the drone, and runs the Drone window (DroneWindow.cs).
public static class DroneClient
{
    public const string Tag = DroneStorage.Tag;
    public const string Marker = "azraelDroneLootFilterMarker";   // hidden buff from Config/buffs.xml: the server runs this mod
    public static Mod Mod;

    public class Drone { public int Id, Used, Cap, Num; public int Pct { get { return DroneStorage.Pct(Used, Cap); } } }

    public static readonly List<Drone> Drones = new List<Drone>();
    public static readonly List<string> Ignore = new List<string>();
    public static readonly List<string> ServerIgnore = new List<string>();
    public static readonly List<KeyValuePair<string, string>> Last = new List<KeyValuePair<string, string>>();   // item name, in-game name
    public static int[] Levels = { 75, 90, 100 };
    public static bool HasServer, AlertsOn = true;
    public static string ServerVersion = "", Prefix = "/dai", Health = "", Status = "";
    public static float StatusAt;
    public static int Version;   // bumped on every change, so the window knows to refresh

    static readonly Dictionary<string, string[]> parts = new Dictionary<string, string[]>();

    public static void Init(Mod mod)
    {
        Mod = mod;
        ClientSettings.Load();
        var h = new Harmony("azrael.dronelootfilter.ui");
        try
        {
            h.Patch(AccessTools.Method(typeof(XUiC_ChatOutput), nameof(XUiC_ChatOutput.AddMessage)), prefix: new HarmonyMethod(typeof(DroneClient), nameof(ChatPre)));
            h.Patch(AccessTools.Method(typeof(XUiFromXml), nameof(XUiFromXml.Load)), prefix: new HarmonyMethod(typeof(DroneClient), nameof(XuiLoadPre)));
        }
        catch (Exception e) { Log.Error("[DroneLootFilter] BROKEN: UI patch failed (the game may have changed): " + e.Message); }
        var go = new GameObject("AzraelDroneLootFilterUI");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<DroneHud>();
        Log.Out("[DroneLootFilter] UI " + AzraelDroneLootFilterMod.Version + " loaded. Drone window key: " + ClientSettings.Key + ".");
    }

    public static void Reset()
    {
        Drones.Clear(); Ignore.Clear(); ServerIgnore.Clear(); Last.Clear(); parts.Clear();
        HasServer = false; ServerVersion = ""; Health = ""; Status = ""; Version++;
    }

    // False = swallowed: the line never reaches the chat window.
    public static bool ChatPre(string _message)
    {
        if (string.IsNullOrEmpty(_message)) return true;
        int i = _message.IndexOf(Tag, StringComparison.Ordinal);
        if (i >= 0)
        {
            try { Handle(_message.Substring(i + Tag.Length)); }
            catch (Exception e) { Log.Warning("[DroneLootFilter] UI data: " + e.Message); }
            return false;
        }
        return _message.IndexOf(DroneFilter.UiPrefix + " ", StringComparison.OrdinalIgnoreCase) < 0;   // our own hidden commands
    }

    public static void XuiLoadPre(XmlFile _xmlFile) { DroneXui.ApplyIfNeeded(_xmlFile); }

    public static EntityPlayerLocal Me
    {
        get { var w = GameManager.Instance != null ? GameManager.Instance.World : null; return w != null ? w.GetPrimaryPlayer() : null; }
    }

    public static bool ServerHasMod()
    {
        try { return BuffManager.GetBuff(Marker) != null; } catch { return false; }
    }

    // ChatMessageServer is right on every machine: on a remote client it goes to the server, on a host it runs there.
    public static void Cmd(string text)
    {
        var p = Me;
        if (p == null || GameManager.Instance == null) return;
        try { GameManager.Instance.ChatMessageServer(null, EChatType.Global, p.entityId, text, null, EMessageSender.SenderIdAsPlayer); }
        catch (Exception e) { Log.Warning("[DroneLootFilter] send: " + e.Message); }
    }

    // A /dai command from the window; the reply comes back to the window.
    public static void Run(string args) { Cmd(DroneFilter.UiPrefix + " cmd " + args); }

    public static void SetStatus(string s) { Status = s; StatusAt = Time.time; Version++; }
    public static string StatusText { get { return Time.time - StatusAt < 10f ? Status : ""; } }

    static void Handle(string m)
    {
        var f = m.Split(new[] { '|' }, 2);
        string kind = f[0], rest = f.Length > 1 ? f[1] : "";
        switch (kind)
        {
            case "hello":
                HasServer = true; ServerVersion = rest; break;
            case "st":
                Drones.Clear();
                foreach (var e in rest.Split(';'))
                {
                    var x = e.Split(':');
                    int id, used, cap, num;
                    if (x.Length >= 4 && int.TryParse(x[0], out id) && int.TryParse(x[1], out used) && int.TryParse(x[2], out cap) && int.TryParse(x[3], out num))
                        Drones.Add(new Drone { Id = id, Used = used, Cap = cap, Num = num });
                }
                break;
            case "cfg":
            {
                var x = rest.Split('|');
                var lv = new List<int>();
                foreach (var s in x[0].Split(',')) { int n; if (int.TryParse(s, out n)) lv.Add(n); }
                Levels = lv.ToArray();
                if (x.Length > 1) AlertsOn = x[1] == "1";
                if (x.Length > 2 && x[2].StartsWith("/")) Prefix = x[2];
                Health = x.Length > 3 ? x[3] : "";
                break;
            }
            case "ign":
            {
                string all = Join(kind, rest);
                if (all == null) return;
                var x = all.Split(new[] { '|' }, 2);
                Fill(Ignore, x[0]);
                Fill(ServerIgnore, x.Length > 1 ? x[1] : "");
                break;
            }
            case "last":
            {
                string all = Join(kind, rest);
                if (all == null) return;
                Last.Clear();
                foreach (var e in all.Split(';'))
                {
                    if (e.Length == 0) continue;
                    int i = e.IndexOf('=');
                    Last.Add(i < 0 ? new KeyValuePair<string, string>(e, e) : new KeyValuePair<string, string>(e.Substring(0, i), e.Substring(i + 1)));
                }
                break;
            }
            case "msg":
                SetStatus(rest); break;
            case "open":
                DroneWindowOpener.Toggle(true); break;
            case "set":
            {
                var x = rest.Split('|');
                if (x.Length < 2) return;
                bool on = x[1] == "1";
                if (x[0] == "light") ClientSettings.Light = on;
                else if (x[0] == "label") ClientSettings.Label = on;
                ClientSettings.Save();
                SetStatus((x[0] == "light" ? "Storage light " : "Label over the drone ") + (on ? "on." : "off."));
                break;
            }
        }
        Version++;
    }

    static void Fill(List<string> l, string s)
    {
        l.Clear();
        foreach (var e in s.Split(';')) if (e.Length > 0) l.Add(e);
    }

    // "<part>|<parts>|<text>": returns the whole text once the last part is in, otherwise null.
    static string Join(string kind, string rest)
    {
        var x = rest.Split(new[] { '|' }, 3);
        int part, count;
        if (x.Length < 3 || !int.TryParse(x[0], out part) || !int.TryParse(x[1], out count) || count < 1 || part < 1 || part > count) return null;
        string[] buf;
        if (part == 1 || !parts.TryGetValue(kind, out buf) || buf.Length != count) parts[kind] = buf = new string[count];
        buf[part - 1] = x[2];
        if (part < count) return null;
        parts.Remove(kind);
        foreach (var b in buf) if (b == null) return null;
        return string.Concat(buf);
    }

    // Light and label colours: green, yellow from the first alert level, red from the second, blinking red when full.
    public static Color ColorFor(int pct)
    {
        if (pct >= 100) return (Time.time % 1f) < 0.5f ? new Color(1f, 0.25f, 0.25f) : new Color(0.45f, 0.08f, 0.08f);
        int under = 0;
        foreach (var l in Levels) if (l < 100 && pct >= l) under++;
        return under >= 2 ? new Color(1f, 0.3f, 0.3f) : under == 1 ? new Color(1f, 0.85f, 0.2f) : new Color(0.35f, 0.95f, 0.4f);
    }

    public static string Hex(Color c) { return ColorUtility.ToHtmlStringRGB(c); }
}

public static class ClientSettings
{
    public static bool Light = true, Label;
    public static float LabelDist = 30f;
    public static float LightX = 0.665f, LightY = 0.905f;   // fraction of the screen: just right of the toolbelt
    public static KeyCode Key = KeyCode.End;
    public static bool CaptureKey;

    static string FilePath { get { try { return Path.Combine(GameIO.GetUserGameDataDir(), "AzraelDroneLootFilterUI.txt"); } catch { return null; } } }

    public static void Load()
    {
        try
        {
            var p = FilePath;
            if (p == null || !File.Exists(p)) return;
            foreach (var raw in File.ReadAllLines(p))
            {
                var kv = raw.Split(new[] { '=' }, 2);
                if (kv.Length != 2) continue;
                string k = kv[0].Trim().ToLowerInvariant(), v = kv[1].Trim();
                bool on = !v.Equals("off", StringComparison.OrdinalIgnoreCase);
                float f;
                bool num = float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f);
                switch (k)
                {
                    case "light": Light = on; break;
                    case "label": Label = on; break;
                    case "labeldist": if (num) LabelDist = Mathf.Clamp(f, 5f, 100f); break;
                    case "lightx": if (num) LightX = Mathf.Clamp01(f); break;
                    case "lighty": if (num) LightY = Mathf.Clamp01(f); break;
                    case "key": try { Key = (KeyCode)Enum.Parse(typeof(KeyCode), v, true); } catch { } break;
                }
            }
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] UI settings: " + e.Message); }
    }

    public static void Save()
    {
        try
        {
            var p = FilePath;
            if (p == null) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            File.WriteAllLines(p, new[]
            {
                "light=" + (Light ? "on" : "off"),
                "label=" + (Label ? "on" : "off"),
                "labeldist=" + LabelDist.ToString(ci),
                "lightx=" + LightX.ToString("0.###", ci),
                "lighty=" + LightY.ToString("0.###", ci),
                "key=" + Key,
            });
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] UI settings save: " + e.Message); }
    }
}

public class DroneHud : MonoBehaviour
{
    int helloTries;
    float nextHello;
    Texture2D dot;
    GUIStyle text, small;

    void Update()
    {
        try
        {
            var p = DroneClient.Me;
            if (p == null)
            {
                if (DroneClient.HasServer || helloTries > 0) { DroneClient.Reset(); helloTries = 0; }
                return;
            }
            // Ask a few times, and only on servers that run the mod (otherwise the line would show in everyone's chat).
            if (!DroneClient.HasServer && helloTries < 3 && Time.time > nextHello && DroneClient.ServerHasMod())
            {
                helloTries++;
                nextHello = Time.time + 10f;
                DroneClient.Cmd(DroneFilter.UiPrefix + " hello " + AzraelDroneLootFilterMod.Version);
            }
            var ui = LocalPlayerUI.GetUIForPrimaryPlayer();
            if (ui == null || ui.windowManager == null || ClientSettings.CaptureKey) return;
            var wm = ui.windowManager;
            if (ClientSettings.Key == KeyCode.None || !Input.GetKeyDown(ClientSettings.Key) || wm.IsInputActive()) return;
            bool mine = wm.IsWindowOpen(DroneXui.Group);
            if (!mine && (wm.IsCursorWindowOpen() || wm.IsModalWindowOpen())) return;
            DroneWindowOpener.Toggle(false);
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] UI update: " + e.Message); }
    }

    void OnGUI()
    {
        try
        {
            if (ClientSettings.CaptureKey && Event.current.type == EventType.KeyDown && Event.current.keyCode != KeyCode.None)
            {
                var k = Event.current.keyCode;
                ClientSettings.CaptureKey = false;
                if (k != KeyCode.Escape)
                {
                    ClientSettings.Key = k == KeyCode.Delete || k == KeyCode.Backspace ? KeyCode.None : k;
                    ClientSettings.Save();
                    DroneClient.SetStatus(ClientSettings.Key == KeyCode.None ? "Window key off." : "Window key: " + ClientSettings.Key + ".");
                }
                Event.current.Use();
                return;
            }
            if (Event.current.type != EventType.Repaint || !DroneClient.HasServer || DroneClient.Drones.Count == 0) return;
            Camera cam; EntityPlayerLocal p;
            if (!HudVisible(out cam, out p)) return;
            Styles();
            float s = Mathf.Max(0.5f, Screen.height / 1080f);
            if (ClientSettings.Light) DrawLights(s);
            if (ClientSettings.Label) DrawLabels(cam, p, s);
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] UI draw: " + e.Message); }
    }

    static bool HudVisible(out Camera cam, out EntityPlayerLocal p)
    {
        cam = null; p = DroneClient.Me;
        if (p == null || p.IsDead()) return false;
        var ui = LocalPlayerUI.GetUIForPrimaryPlayer();
        if (ui == null || ui.windowManager == null) return false;
        var wm = ui.windowManager;
        if (!wm.IsHUDEnabled() || wm.IsFullHUDDisabled()) return false;
        cam = p.playerCamera;
        return cam != null;
    }

    void Styles()
    {
        if (dot == null)
        {
            const int n = 32;
            dot = new Texture2D(n, n, TextureFormat.RGBA32, false);
            float r = n / 2f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                    dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                }
            dot.Apply();
        }
        if (text == null)
        {
            text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold };
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        }
    }

    // One dot per drone, with its percentage, just right of the toolbelt (move it in the Drone window's Settings tab).
    void DrawLights(float s)
    {
        float x = ClientSettings.LightX * Screen.width, y = ClientSettings.LightY * Screen.height;
        text.fontSize = Mathf.RoundToInt(17 * s);
        foreach (var d in DroneClient.Drones)
        {
            float w = 74 * s, h = 26 * s;
            var back = new Rect(x, y, w, h);
            GUI.color = new Color(0, 0, 0, 0.45f);
            GUI.DrawTexture(back, Texture2D.whiteTexture);
            GUI.color = DroneClient.ColorFor(d.Pct);
            float ds = 16 * s;
            GUI.DrawTexture(new Rect(x + 5 * s, y + (h - ds) / 2f, ds, ds), dot);
            GUI.color = Color.white;
            Shadowed(new Rect(x + 25 * s, y, w - 26 * s, h), d.Pct + "%", text);
            x += w + 6 * s;
        }
        GUI.color = Color.white;
    }

    // "32/48" and a thin bar over each of your drones that is on screen and close enough.
    void DrawLabels(Camera cam, EntityPlayerLocal p, float s)
    {
        var w = GameManager.Instance.World;
        small.fontSize = Mathf.RoundToInt(16 * s);
        foreach (var d in DroneClient.Drones)
        {
            var e = w.GetEntity(d.Id);
            if (e == null) continue;
            if ((e.position - p.position).sqrMagnitude > ClientSettings.LabelDist * ClientSettings.LabelDist) continue;
            var sp = cam.WorldToScreenPoint(e.position + Vector3.up * 0.9f);
            if (sp.z <= 0f) continue;
            float bw = 76 * s, bh = 7 * s, cx = sp.x, cy = Screen.height - sp.y;
            Shadowed(new Rect(cx - 50 * s, cy - 24 * s, 100 * s, 22 * s), d.Used + "/" + d.Cap, small);
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(cx - bw / 2f - 1, cy - 1, bw + 2, bh + 2), Texture2D.whiteTexture);
            GUI.color = DroneClient.ColorFor(d.Pct);
            GUI.DrawTexture(new Rect(cx - bw / 2f, cy, bw * Mathf.Clamp01(d.Cap > 0 ? (float)d.Used / d.Cap : 0f), bh), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
    }

    static void Shadowed(Rect r, string s, GUIStyle st)
    {
        var c = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.8f);
        GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), s, st);
        GUI.color = c;
        GUI.Label(r, s, st);
    }
}
