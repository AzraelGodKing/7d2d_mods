using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using AzraelClientTweaks;
using UnityEngine;

namespace AzraelClientTweaks.NoFog;

// No Fog (client only).
// "gfx pp fog" (no value = 0) sets PostProcessLayer.fog.enabled = false on Camera.main. The game never saves it,
// so the fog is back on every join. This mod does the same thing on the player's own PC once a second while a
// world is loaded (so joining, respawning or a new camera can't bring it back), and can also keep motion blur,
// grain, chromatic aberration, vignette, depth of field and bloom off or on.
// The post-processing types live in Unity.Postprocessing.Runtime.dll; they are read by reflection so the mod
// needs no extra game DLL to build and keeps loading if one field is ever renamed.
public class AzraelNoFogMod
{
    // From <Version> in the Client Tweaks csproj, so there is no second copy to keep in step.
    public static string Version { get { return typeof(AzraelNoFogMod).Assembly.GetName().Version.ToString(3); } }

    public void InitMod(string featurePath)
    {
        if (GameManager.IsDedicatedServer)
        {
            Log.Out("[NoFog] Dedicated server: nothing to do (fog is drawn on each player's PC).");
            return;
        }
        FogSettings.ModPath = featurePath;
        FogSettings.Load();
        var go = new GameObject("AzraelNoFog");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<FogKeeper>();
        var harmony = new Harmony("azrael.nofog");
        foreach (Type t in Features.TypesOf(typeof(AzraelNoFogMod)))
        {
            if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try { harmony.CreateClassProcessor(t).Patch(); }
            catch (Exception e) { Log.Error("[NoFog] BROKEN: patch " + t.Name + " failed (the game may have changed): " + e.Message); }
        }
        Log.Out("[NoFog] " + Version + " loaded. " + FogSettings.Summary() + ". Type /" + FogSettings.ChatCommand + " in chat to change it.");
    }
}

public enum Switch { Game, Off, On }

public static class FogSettings
{
    // Name in settings.txt / commands -> post-processing class name ("" = the layer's fog, not a profile effect).
    public static readonly (string Key, string Type, string Label, string[] Aliases)[] Effects =
    {
        ("Fog", "", "fog", new[] { "fog" }),
        ("MotionBlur", "MotionBlur", "motion blur", new[] { "motionblur", "mb", "blur" }),
        ("Grain", "Grain", "grain", new[] { "grain" }),
        ("ChromaticAberration", "ChromaticAberration", "chromatic aberration", new[] { "chromaticaberration", "ca" }),
        ("Vignette", "Vignette", "vignette", new[] { "vignette" }),
        ("DepthOfField", "DepthOfField", "depth of field", new[] { "depthoffield", "dof" }),
        ("Bloom", "Bloom", "bloom", new[] { "bloom" }),
    };

    public static string ModPath = "";
    public static readonly Dictionary<string, Switch> Values = new Dictionary<string, Switch>(StringComparer.OrdinalIgnoreCase);
    public static bool JoinMessage = true;
    public static string ChatCommand = "fog";

    static string FilePath => Path.Combine(ModPath, "settings.txt");

    static FogSettings()
    {
        foreach (var e in Effects) Values[e.Key] = e.Key == "Fog" ? Switch.Off : Switch.Game;
    }

    public static Switch Get(string key) => Values.TryGetValue(key, out var v) ? v : Switch.Game;

    public static string FindKey(string word)
    {
        word = (word ?? "").Replace(" ", "").Replace("_", "").ToLowerInvariant();
        foreach (var e in Effects) if (e.Key.Equals(word, StringComparison.OrdinalIgnoreCase) || e.Aliases.Contains(word)) return e.Key;
        return null;
    }

    public static string Label(string key)
    {
        foreach (var e in Effects) if (e.Key == key) return e.Label;
        return key;
    }

    public static bool TryParseSwitch(string s, out Switch v)
    {
        switch ((s ?? "").Trim().ToLowerInvariant())
        {
            case "off": case "0": case "false": case "no": case "disable": case "disabled": v = Switch.Off; return true;
            case "on": case "1": case "true": case "yes": case "enable": case "enabled": v = Switch.On; return true;
            case "game": case "default": case "keep": case "leave": case "auto": v = Switch.Game; return true;
        }
        v = Switch.Game;
        return false;
    }

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var k = line.Substring(0, eq).Trim();
                var v = line.Substring(eq + 1).Trim();
                if (k.Equals("JoinMessage", StringComparison.OrdinalIgnoreCase)) { JoinMessage = !v.Equals("false", StringComparison.OrdinalIgnoreCase); continue; }
                if (k.Equals("ChatCommand", StringComparison.OrdinalIgnoreCase)) { if (v.Trim('/').Length > 0) ChatCommand = v.Trim('/').ToLowerInvariant(); continue; }
                var key = FindKey(k);
                if (key == null) continue;
                if (TryParseSwitch(v, out var sw)) Values[key] = sw;
                else Log.Warning("[NoFog] settings.txt: " + k + "=" + v + " is not Off, On or Game.");
            }
        }
        catch (Exception e) { Log.Warning("[NoFog] settings.txt: " + e.Message); }
    }

    // Rewrites only the value lines, so the comments in settings.txt stay.
    public static bool Save(out string error)
    {
        error = null;
        try
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in Effects) values[e.Key] = Get(e.Key).ToString();
            values["JoinMessage"] = JoinMessage ? "true" : "false";
            values["ChatCommand"] = ChatCommand;
            var lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath).ToList() : new List<string>();
            var written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < lines.Count; i++)
            {
                var t = lines[i].Trim();
                if (t.StartsWith("#")) continue;
                int eq = t.IndexOf('=');
                if (eq <= 0) continue;
                var k = t.Substring(0, eq).Trim();
                if (values.TryGetValue(k, out var v)) { lines[i] = k + "=" + v; written.Add(k); }
            }
            foreach (var kv in values) if (!written.Contains(kv.Key)) lines.Add(kv.Key + "=" + kv.Value);
            File.WriteAllLines(FilePath, lines);
            return true;
        }
        catch (Exception e) { error = e.Message; Log.Warning("[NoFog] saving settings.txt: " + e.Message); return false; }
    }

    public static string Summary()
    {
        var off = Effects.Where(e => Get(e.Key) == Switch.Off).Select(e => e.Label).ToList();
        var on = Effects.Where(e => Get(e.Key) == Switch.On).Select(e => e.Label).ToList();
        var parts = new List<string>();
        if (off.Count > 0) parts.Add("keeping off: " + string.Join(", ", off));
        if (on.Count > 0) parts.Add("keeping on: " + string.Join(", ", on));
        return parts.Count == 0 ? "Not changing anything (all switches on Game)" : char.ToUpper(parts[0][0]) + string.Join("; ", parts).Substring(1);
    }
}

// Applies the switches to the local player's camera. Checks once a second and only writes when a value differs,
// so it costs nothing while everything is already right.
public class FogKeeper : MonoBehaviour
{
    public static FogKeeper Instance;

    const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    float nextCheck;
    bool wasInWorld, joinNotePending, warned;
    UnityEngine.Object lastProfile;
    Component lastLayer;
    // What the game had before we changed it, so switching back to Game can put it back.
    readonly Dictionary<string, bool> original = new Dictionary<string, bool>();

    void Awake() => Instance = this;

    public void ApplySoon() => nextCheck = 0f;

    void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 1f;
        try { Check(); }
        catch (Exception e)
        {
            if (!warned) { warned = true; Log.Warning("[NoFog] " + e.Message); }
        }
    }

    void Check()
    {
        var world = GameManager.Instance != null ? GameManager.Instance.World : null;
        var player = world != null ? world.GetPrimaryPlayer() : null;
        if (player == null)
        {
            if (wasInWorld) { wasInWorld = false; original.Clear(); lastLayer = null; lastProfile = null; }
            return;
        }
        if (!wasInWorld) { wasInWorld = true; joinNotePending = FogSettings.JoinMessage; }

        var cam = Camera.main;
        if (cam == null) return;
        var layer = cam.GetComponent("PostProcessLayer");
        if (layer == null) return;
        var volume = cam.GetComponent("PostProcessVolume");
        var profile = volume != null ? GetProfile(volume) : null;

        if (layer != lastLayer || profile != lastProfile)
        {
            // New camera or profile (join, respawn, graphics change): forget what we saved for the old one.
            original.Clear();
            lastLayer = layer;
            lastProfile = profile;
        }

        var changed = new List<string>();
        foreach (var e in FogSettings.Effects)
        {
            var sw = FogSettings.Get(e.Key);
            if (e.Type == "") { if (ApplyFog(layer, sw)) changed.Add(e.Label); }
            else if (profile != null && ApplyEffect(layer, profile, e.Key, e.Type, sw)) changed.Add(e.Label);
        }

        if (joinNotePending)
        {
            joinNotePending = false;
            if (FogSettings.Get("Fog") == Switch.Off) FogCommand.Reply("Fog is off. /" + FogSettings.ChatCommand + " on brings it back.");
        }
        if (changed.Count > 0) Log.Out("[NoFog] Set " + string.Join(", ", changed) + ".");
    }

    // ---- the layer's fog (what "gfx pp fog" changes) -------------------------------------------

    bool ApplyFog(Component layer, Switch sw)
    {
        var fogField = layer.GetType().GetField("fog", Inst);
        var fog = fogField?.GetValue(layer);
        var enabledField = fog?.GetType().GetField("enabled", Inst);
        if (enabledField == null) { WarnOnce("PostProcessLayer.fog.enabled not found"); return false; }
        bool now = (bool)enabledField.GetValue(fog);
        if (!original.ContainsKey("Fog")) original["Fog"] = now;
        bool want = sw == Switch.Off ? false : sw == Switch.On ? true : original["Fog"];
        if (sw == Switch.Game && now == want) { original.Remove("Fog"); return false; }
        if (now == want) return false;
        enabledField.SetValue(fog, want);
        if (sw == Switch.Game) original.Remove("Fog");
        return true;
    }

    // ---- profile effects (what "gfx pp bloom 0" and so on change) ----------------------------

    static UnityEngine.Object GetProfile(Component volume)
    {
        var t = volume.GetType();
        // The "profile" property is the one the game's own gfx command uses.
        var prop = t.GetProperty("profile", Inst);
        if (prop != null) return prop.GetValue(volume, null) as UnityEngine.Object;
        return t.GetField("sharedProfile", Inst)?.GetValue(volume) as UnityEngine.Object;
    }

    static object FindSetting(UnityEngine.Object profile, string typeName)
    {
        if (!(profile.GetType().GetField("settings", Inst)?.GetValue(profile) is System.Collections.IEnumerable list)) return null;
        foreach (var s in list) if (s != null && s.GetType().Name == typeName) return s;
        return null;
    }

    bool ApplyEffect(Component layer, UnityEngine.Object profile, string key, string typeName, Switch sw)
    {
        if (sw == Switch.Game && !original.ContainsKey(key)) return false;   // never touched: nothing to put back
        var setting = FindSetting(profile, typeName);
        if (setting == null) return false;   // this profile doesn't have that effect
        var param = setting.GetType().GetField("enabled", Inst)?.GetValue(setting);
        var valueField = param?.GetType().GetField("value", Inst);
        var overrideMethod = param?.GetType().GetMethod("Override", Inst, null, new[] { typeof(bool) }, null);
        if (valueField == null || overrideMethod == null) { WarnOnce(typeName + ".enabled not found"); return false; }
        bool now = (bool)valueField.GetValue(param);
        if (!original.ContainsKey(key)) original[key] = now;
        bool want = sw == Switch.Off ? false : sw == Switch.On ? true : original[key];
        if (sw == Switch.Game) original.Remove(key);
        if (now == want) return false;

        // The game's gfx command turns the layer off and on around the change so it picks it up.
        // Keep the layer the way it was, so a player with post-processing off doesn't get it switched on.
        var behaviour = layer as Behaviour;
        bool layerOn = behaviour != null && behaviour.enabled;
        if (layerOn) behaviour.enabled = false;
        overrideMethod.Invoke(param, new object[] { want });
        if (layerOn) behaviour.enabled = true;
        return true;
    }

    void WarnOnce(string what)
    {
        if (warned) return;
        warned = true;
        Log.Warning("[NoFog] BROKEN: " + what + " (the game may have changed).");
    }
}

public static class FogCommand
{
    public const string Help =
        "/fog                    - show what is on and off\n" +
        "/fog off                - turn the fog off (and keep it off)\n" +
        "/fog on                 - bring the fog back\n" +
        "/fog <effect> off|on|game - motionblur, grain, ca, vignette, dof or bloom (game = leave it to the game's options)\n" +
        "/fog effects off        - fog and every other effect off\n" +
        "/fog reset              - fog off, every other effect back to Game\n" +
        "(In the F1 console type it without the /.)";

    public static void Reply(string msg)
    {
        try { GameManager.Instance.ChatMessageClient(EChatType.Global, -1, "[NoFog] " + msg, null, EMessageSender.Server, GeneratedTextManager.BbCodeSupportMode.NotSupported); }
        catch { Log.Out("[NoFog] " + msg); }
    }

    public static void Run(List<string> args, Action<string> reply)
    {
        string a = args.Count > 0 ? args[0].ToLowerInvariant() : "";
        if (a == "" || a == "status" || a == "list")
        {
            foreach (var e in FogSettings.Effects) reply(e.Key + ": " + Describe(FogSettings.Get(e.Key)));
            reply("/" + FogSettings.ChatCommand + " help lists the commands.");
            return;
        }
        if (a == "help" || a == "?") { foreach (var line in Help.Split('\n')) reply(line); return; }

        if (a == "reset")
        {
            foreach (var e in FogSettings.Effects) FogSettings.Values[e.Key] = e.Key == "Fog" ? Switch.Off : Switch.Game;
            Saved(reply, "Fog off, every other effect left to the game.");
            return;
        }
        if (a == "effects" || a == "all")
        {
            if (args.Count < 2 || !FogSettings.TryParseSwitch(args[1], out var all)) { reply("Usage: /" + FogSettings.ChatCommand + " effects off|on|game"); return; }
            foreach (var e in FogSettings.Effects) FogSettings.Values[e.Key] = all;
            Saved(reply, "Fog and every other effect: " + Describe(all) + ".");
            return;
        }

        // "/fog off", "/fog on", "/fog game": the fog itself.
        if (FogSettings.TryParseSwitch(a, out var fogSw))
        {
            FogSettings.Values["Fog"] = fogSw;
            Saved(reply, fogSw == Switch.Off ? "Fog is off." : fogSw == Switch.On ? "Fog is back on." : "Fog is left to the game.");
            return;
        }

        var key = FogSettings.FindKey(a);
        if (key == null) { reply("Unknown option. /" + FogSettings.ChatCommand + " help lists them."); return; }
        if (args.Count < 2)
        {
            // "/fog bloom" flips between off and the game's own setting.
            var cur = FogSettings.Get(key);
            var next = key == "Fog" ? (cur == Switch.Off ? Switch.On : Switch.Off) : (cur == Switch.Off ? Switch.Game : Switch.Off);
            FogSettings.Values[key] = next;
            Saved(reply, Cap(FogSettings.Label(key)) + ": " + Describe(next) + ".");
            return;
        }
        if (!FogSettings.TryParseSwitch(args[1], out var sw)) { reply("Use off, on or game."); return; }
        FogSettings.Values[key] = sw;
        Saved(reply, Cap(FogSettings.Label(key)) + ": " + Describe(sw) + ".");
    }

    static void Saved(Action<string> reply, string msg)
    {
        bool ok = FogSettings.Save(out var err);
        FogKeeper.Instance?.ApplySoon();
        reply(msg + (ok ? "" : " (Couldn't save settings.txt: " + err + ")"));
    }

    static string Describe(Switch s) => s == Switch.Off ? "off" : s == Switch.On ? "on" : "left to the game";
    static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
}

// "/fog" typed in chat: run it here and never send it to the server.
[HarmonyPatch(typeof(XUiC_Chat), nameof(XUiC_Chat.TextInput_OnSubmitHandler))]
public static class FogChatPatch
{
    static bool Prefix(XUiC_Chat __instance, string _text)
    {
        try
        {
            var t = (_text ?? "").Trim();
            if (!t.StartsWith("/")) return true;
            var parts = t.Substring(1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || !parts[0].Equals(FogSettings.ChatCommand, StringComparison.OrdinalIgnoreCase)) return true;
            if (__instance.txtInput != null) __instance.txtInput.Text = "";
            __instance.xui.playerUI.windowManager.Close(__instance.WindowGroup);
            FogCommand.Run(parts.Skip(1).ToList(), FogCommand.Reply);
            return false;
        }
        catch (Exception e) { Log.Warning("[NoFog] chat: " + e.Message); return true; }
    }
}

// On a multiplayer server the game sends every F1 command to the server, which answers "Unknown command"
// for commands it doesn't have. This runs "fog" on the player's own PC instead, so the server needs nothing.
[HarmonyPatch(typeof(GUIWindowConsole), nameof(GUIWindowConsole.EnterCommand))]
public static class FogConsolePatch
{
    static bool Prefix(GUIWindowConsole __instance, string _command)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_command)) return true;
            var cm = SingletonMonoBehaviour<ConnectionManager>.Instance;
            if (cm == null || !cm.IsClient) return true;   // single player / host: the normal path already runs it here
            if (!_command.Trim().Split(' ')[0].Equals("fog", StringComparison.OrdinalIgnoreCase)) return true;

            __instance.scrollRect.verticalNormalizedPosition = 0f;
            __instance.internalAddLine(new GUIWindowConsole.ConsoleLine("> " + _command, string.Empty, LogType.Log));
            GUIWindowConsole.AddLines(SingletonMonoBehaviour<SdtdConsole>.Instance.ExecuteSync(_command, null));

            var hist = __instance.lastCommands;
            if (hist.Count == 0 || !hist[hist.Count - 1].Equals(_command)) { hist.Remove(_command); hist.Add(_command); }
            __instance.lastCommandsIdx = hist.Count;
            __instance.commandField.text = "";
            __instance.commandField.Select();
            __instance.commandField.ActivateInputField();
            return false;
        }
        catch (Exception e) { Log.Warning("[NoFog] console: " + e.Message); return true; }
    }
}

public class ConsoleCmdNoFog : ConsoleCmdAbstract
{
    public override bool IsExecuteOnClient => true;
    public override bool AllowedInMainMenu => true;
    public override int DefaultPermissionLevel => 1000;
    public override string[] getCommands() => new[] { "fog" };
    public override string getDescription() => "No Fog: keep the fog (and other post-processing effects) off or on";
    public override string getHelp() => FogCommand.Help;

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        if (GameManager.IsDedicatedServer) { SingletonMonoBehaviour<SdtdConsole>.Instance.Output("No Fog only runs on a player's PC."); return; }
        FogCommand.Run(_params, s => SingletonMonoBehaviour<SdtdConsole>.Instance.Output(s));
    }
}
