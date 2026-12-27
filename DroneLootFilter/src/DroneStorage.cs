using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

// Storage alerts (1.3.0), server side. Every couple of seconds the server looks at each active drone's storage
// (EntityDrone.bag) and tells the owner when it crosses an alert level: a toast for each level, and a chat line too
// when it is full. Each level alerts once and is armed again when the storage drops back below it.
// Players who also installed this mod on their own game get the numbers as hidden whispers for the light, the label
// over the drone and the Drone window (see DroneClient.cs). Vanilla players get only the toasts.
public static class DroneStorage
{
    // From DroneLootFilter.cfg.
    public static int[] Levels = { 75, 90, 100 };
    public static string FullSound = "ui_denied";
    public static float CheckSeconds = 2f;

    public const string Tag = "\u200B\u200BDAI|";

    static float next;
    static readonly Dictionary<int, int> lastLevel = new Dictionary<int, int>();   // drone entity id -> highest level index alerted (-1 none)
    static readonly HashSet<string> alertsOff = new HashSet<string>();             // player keys who turned alerts off
    static readonly Dictionary<int, string> uiPlayers = new Dictionary<int, string>();   // entity id -> client mod version
    static readonly Dictionary<int, string[]> uiSent = new Dictionary<int, string[]>();  // what each UI player last got: storage, ignore, last, cfg
    static string prefsPath;

    public static void ParseLevels(string v)
    {
        var l = new List<int>();
        foreach (var s in v.Split(','))
        {
            int n;
            if (int.TryParse(s.Trim().TrimEnd('%'), out n) && n > 0 && n <= 100 && !l.Contains(n)) l.Add(n);
        }
        l.Sort();
        Levels = l.ToArray();
    }

    public static bool IsServer
    {
        get { var c = SingletonMonoBehaviour<ConnectionManager>.Instance; return c != null && c.IsServer; }
    }

    // ---- per-player alert switch, saved with the world
    public static void LoadPrefs()
    {
        alertsOff.Clear(); lastLevel.Clear(); uiPlayers.Clear(); uiSent.Clear();
        try
        {
            prefsPath = Path.Combine(GameIO.GetSaveGameDir(), "AzraelDroneLootFilterPrefs.txt");
            if (!File.Exists(prefsPath)) return;
            foreach (var line in File.ReadAllLines(prefsPath))
            {
                int i = line.IndexOf('\t');
                if (i <= 0) continue;
                if (line.Substring(i + 1).Trim() == "alerts=off") alertsOff.Add(line.Substring(0, i));
            }
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] prefs load: " + e.Message); }
    }

    static void SavePrefs()
    {
        if (prefsPath == null) return;
        try
        {
            var sb = new StringBuilder();
            foreach (var k in alertsOff) sb.Append(k).Append("\talerts=off\n");
            File.WriteAllText(prefsPath, sb.ToString());
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] prefs save: " + e.Message); }
    }

    public static bool AlertsOn(string who) { return who != null && !alertsOff.Contains(who); }

    public static void SetAlerts(string who, bool on)
    {
        if (who == null) return;
        if (on) alertsOff.Remove(who); else alertsOff.Add(who);
        SavePrefs();
    }

    // ---- drones
    public class Info { public EntityDrone Drone; public int Used, Cap, Num; }

    static List<EntityDrone> Active()
    {
        var dm = DroneManager.Instance;
        return dm != null && dm.dronesActive != null ? dm.dronesActive : null;
    }

    // The drones a player owns that are loaded right now, numbered by entity id so the numbers stay put.
    public static List<Info> DronesOf(int ownerId)
    {
        var res = new List<Info>();
        var all = Active();
        if (all == null) return res;
        foreach (var d in all)
        {
            if (d == null || d.IsDead() || d.bag == null || d.belongsPlayerId != ownerId) continue;
            res.Add(new Info { Drone = d, Used = d.bag.GetUsedSlotCount(), Cap = d.bag.SlotCount });
        }
        res.Sort((a, b) => a.Drone.entityId.CompareTo(b.Drone.entityId));
        for (int i = 0; i < res.Count; i++) res[i].Num = i + 1;
        return res;
    }

    public static int Pct(int used, int cap) { return cap <= 0 ? 0 : used >= cap ? 100 : Mathf.Clamp(used * 100 / cap, 0, 99); }

    static int LevelOf(int pct)
    {
        int lv = -1;
        for (int i = 0; i < Levels.Length; i++) if (pct >= Levels[i]) lv = i;
        return lv;
    }

    public static string Describe(Info d, int count)
    {
        string who = count > 1 ? "Drone " + d.Num : "Your drone";
        int pct = Pct(d.Used, d.Cap);
        if (pct >= 100) return who + " is full (" + d.Used + "/" + d.Cap + " slots).";
        return who + " is " + pct + "% full (" + d.Used + "/" + d.Cap + " slots).";
    }

    public static void Tick(ref ModEvents.SGameUpdateData data)
    {
        if (Time.time < next) return;
        next = Time.time + Mathf.Max(0.5f, CheckSeconds);
        try
        {
            if (!IsServer || GameManager.Instance == null || GameManager.Instance.World == null) return;
            CheckAlerts();
            if (uiPlayers.Count > 0) PushUi();
        }
        catch (Exception e) { DroneFilter.Fail("storage check", e); }
    }

    static void CheckAlerts()
    {
        var all = Active();
        if (all == null) return;
        var seen = new HashSet<int>();
        var byOwner = new Dictionary<int, List<Info>>();
        foreach (var d in all)
        {
            if (d == null || d.bag == null || d.belongsPlayerId < 0) continue;
            List<Info> l;
            if (!byOwner.TryGetValue(d.belongsPlayerId, out l)) byOwner[d.belongsPlayerId] = l = DronesOf(d.belongsPlayerId);
        }
        foreach (var kv in byOwner)
        {
            foreach (var d in kv.Value)
            {
                int id = d.Drone.entityId;
                seen.Add(id);
                int lv = LevelOf(Pct(d.Used, d.Cap));
                int was;
                // First time this drone is seen (server start, drone placed or loaded): remember its level quietly,
                // so a restart does not ping everyone whose drone is already full.
                if (!lastLevel.TryGetValue(id, out was)) { lastLevel[id] = lv; continue; }
                if (lv == was) continue;
                lastLevel[id] = lv;
                if (lv < was) continue;   // emptied below a level: that level is armed again
                Alert(kv.Key, d, kv.Value.Count, Levels[lv] >= 100);
            }
        }
        if (lastLevel.Count > seen.Count)
            foreach (var id in lastLevel.Keys.Where(k => !seen.Contains(k)).ToList()) lastLevel.Remove(id);
    }

    static void Alert(int ownerId, Info d, int count, bool full)
    {
        var p = GameManager.Instance.World.GetEntity(ownerId) as EntityPlayer;
        if (p == null) return;
        string who = DroneFilter.KeyOf(ownerId);
        if (!AlertsOn(who)) return;
        string msg = Describe(d, count) + (full ? " It can't pick anything else up." : "");
        try { GameManager.ShowTooltipMP(p, (full ? "[ff6060]" : "[ffd966]") + msg + "[-]", full ? (FullSound ?? "") : ""); }
        catch (Exception e) { Log.Warning("[DroneLootFilter] toast: " + e.Message); }
        if (full) DroneFilter.Tell(ownerId, "[ff6060]" + msg + "[-] Empty it, or turn these alerts off with " + DroneFilter.Prefix + " alerts off.");
    }

    // ---- hidden channel to players who run the client part
    public static bool HasUi(int entityId) { return uiPlayers.ContainsKey(entityId); }

    public static void Hidden(int entityId, string payload)
    {
        try
        {
            GameManager.Instance.ChatMessageServer(null, EChatType.Whisper, -1, Tag + payload, new List<int> { entityId }, EMessageSender.None);
        }
        catch (Exception e) { Log.Warning("[DroneLootFilter] ui send: " + e.Message); }
    }

    public static void Hello(int entityId, string clientVersion)
    {
        uiPlayers[entityId] = clientVersion ?? "?";
        uiSent.Remove(entityId);
        Hidden(entityId, "hello|" + AzraelDroneLootFilterMod.Version);
        PushTo(entityId);
    }

    public static void Forget(int entityId)
    {
        uiPlayers.Remove(entityId);
        uiSent.Remove(entityId);
    }

    public static void OnDisconnect(ref ModEvents.SPlayerDisconnectedData data)
    {
        try { if (data.ClientInfo != null) Forget(data.ClientInfo.entityId); } catch { }
    }

    static void PushUi()
    {
        foreach (var id in uiPlayers.Keys.ToList())
        {
            if (GameManager.Instance.World.GetEntity(id) as EntityPlayer == null) { Forget(id); continue; }
            PushTo(id);
        }
    }

    // Sends whatever changed since the last push: storage, ignore list, recent items, settings.
    public static void PushTo(int id)
    {
        string who = DroneFilter.KeyOf(id);
        if (who == null) return;
        string[] sent;
        if (!uiSent.TryGetValue(id, out sent)) uiSent[id] = sent = new string[4];

        var sb = new StringBuilder();
        foreach (var d in DronesOf(id))
        {
            if (sb.Length > 0) sb.Append(';');
            sb.Append(d.Drone.entityId).Append(':').Append(d.Used).Append(':').Append(d.Cap).Append(':').Append(d.Num);
        }
        string st = sb.ToString();
        if (st != sent[0]) { sent[0] = st; Hidden(id, "st|" + st); }

        string cfg = string.Join(",", Levels.Select(x => x.ToString()).ToArray()) + "|" + (AlertsOn(who) ? "1" : "0") + "|" + DroneFilter.Prefix + "|" + Clean(DroneFilter.Health ?? "");
        if (cfg != sent[3]) { sent[3] = cfg; Hidden(id, "cfg|" + cfg); }

        string ign = string.Join(";", DroneFilter.ListFor(who).Select(Clean).ToArray()) + "|" + string.Join(";", DroneFilter.Defaults.Select(Clean).ToArray());
        if (ign != sent[1]) { sent[1] = ign; Chunked(id, "ign", ign); }

        string last = string.Join(";", DroneFilter.RecentFor(who).Select(n => Clean(n) + "=" + Clean(DroneFilter.LocalizedName(n))).ToArray());
        if (last != sent[2]) { sent[2] = last; Chunked(id, "last", last); }
    }

    // Long lists go in parts: "<kind>|<part>|<parts>|<text>"; the client joins them.
    static void Chunked(int id, string kind, string text)
    {
        const int size = 700;
        int parts = Math.Max(1, (text.Length + size - 1) / size);
        for (int i = 0; i < parts; i++)
        {
            int start = i * size;
            string piece = start < text.Length ? text.Substring(start, Math.Min(size, text.Length - start)) : "";
            Hidden(id, kind + "|" + (i + 1) + "|" + parts + "|" + piece);
        }
    }

    // The separators can't appear inside a field.
    static string Clean(string s) { return (s ?? "").Replace("|", "/").Replace(";", ",").Replace("=", "-").Replace("\n", " "); }

    // A reply to a command sent from the window: shown in the window, not in chat.
    public static void Reply(int id, string msg) { Hidden(id, "msg|" + msg.Replace("\n", "  ")); }
}
