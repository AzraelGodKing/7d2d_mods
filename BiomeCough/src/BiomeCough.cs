using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

// Biome Cough Sound (client only).
// The burnt forest, desert, snow and wasteland hazard buffs play "player#smoke" (player1smoke male, player2smoke
// female) through Audio.Manager.PlayInsidePlayerHead, which only ever plays on the local player's own PC.
// A prefix there swaps that sound for: nothing, any other sound the game has loaded, or the player's own files.
// "/cough" in chat (or "cough" in the F1 console) opens a picker window.
public class AzraelBiomeCoughMod : IModApi
{
    public const string Version = "1.0.0";

    public void InitMod(Mod _modInstance)
    {
        if (GameManager.IsDedicatedServer)
        {
            Log.Out("[BiomeCough] Dedicated server: nothing to do (the cough only plays on each player's PC).");
            return;
        }
        CoughSettings.ModPath = _modInstance.Path;
        CoughSettings.Load();
        var go = new GameObject("AzraelBiomeCough");
        UnityEngine.Object.DontDestroyOnLoad(go);
        CoughPlayer.Instance = go.AddComponent<CoughPlayer>();
        go.AddComponent<CoughMenu>();
        new Harmony("azrael.biomecough").PatchAll(typeof(AzraelBiomeCoughMod).Assembly);
        Log.Out("[BiomeCough] " + Version + " loaded. Mode " + CoughSettings.Mode + ". Type /" + CoughSettings.ChatCommand + " in chat to change it.");
    }
}

public enum CoughMode { Default, Mute, Game, Custom }

public static class CoughSettings
{
    public static string ModPath = "";
    public static CoughMode Mode = CoughMode.Default;
    public static string GameSound = "";
    public static float Volume = 1f;
    public static bool OnlyBiomeHazards = true;
    public static string ChatCommand = "cough";

    static string FilePath => Path.Combine(ModPath, "settings.txt");
    public static string SoundsDir => Path.Combine(ModPath, "Sounds");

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
                var k = line.Substring(0, eq).Trim().ToLowerInvariant();
                var v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "mode": if (Enum.TryParse(v, true, out CoughMode m)) Mode = m; break;
                    case "gamesound": GameSound = v; break;
                    case "volume": if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var vol)) Volume = Mathf.Clamp01(vol); break;
                    case "onlybiomehazards": OnlyBiomeHazards = !v.Equals("false", StringComparison.OrdinalIgnoreCase); break;
                    case "chatcommand": if (v.Trim('/').Length > 0) ChatCommand = v.Trim('/').ToLowerInvariant(); break;
                }
            }
        }
        catch (Exception e) { Log.Warning("[BiomeCough] settings.txt: " + e.Message); }
    }

    // Rewrites only the value lines, so the comments in settings.txt stay.
    public static bool Save(out string error)
    {
        error = null;
        try
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Mode"] = Mode.ToString(),
                ["GameSound"] = GameSound ?? "",
                ["Volume"] = Volume.ToString("0.##", CultureInfo.InvariantCulture),
                ["OnlyBiomeHazards"] = OnlyBiomeHazards ? "true" : "false",
                ["ChatCommand"] = ChatCommand,
            };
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
        catch (Exception e) { error = e.Message; Log.Warning("[BiomeCough] saving settings.txt: " + e.Message); return false; }
    }

    public static string Describe()
    {
        switch (Mode)
        {
            case CoughMode.Mute: return "muted";
            case CoughMode.Game: return string.IsNullOrEmpty(GameSound) ? "game sound (none picked, so the normal cough)" : "game sound " + GameSound;
            case CoughMode.Custom:
                var p = CoughPlayer.Instance;
                return "your own files (" + (p != null ? p.CustomCount : 0) + " loaded)";
            default: return "the normal cough";
        }
    }
}

// Loads the custom files and plays every replacement cough.
public class CoughPlayer : MonoBehaviour
{
    public static CoughPlayer Instance;

    static readonly string[] HazardBuffPrefixes = { "buffBurnt_Hazard", "buffDesert_Hazard", "buffSnow_Hazard", "buffWasteland_Hazard" };
    static readonly string[] CoughNames = { "player#smoke", "player1smoke", "player2smoke" };

    readonly List<AudioClip> shared = new List<AudioClip>(), male = new List<AudioClip>(), female = new List<AudioClip>();
    readonly System.Random rng = new System.Random();
    int lastPick = -1;
    AudioSource current;          // the cough (or preview) playing now
    public bool Loading { get; private set; }
    public string LoadNote = "";
    public int CustomCount => shared.Count + male.Count + female.Count;

    void Start() => ReloadCustom();

    public static bool IsCough(string soundGroupName)
    {
        if (string.IsNullOrEmpty(soundGroupName)) return false;
        foreach (var n in CoughNames) if (soundGroupName.Equals(n, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static bool HasBiomeHazard(EntityAlive p)
    {
        var list = p?.Buffs?.ActiveBuffs;
        if (list == null) return false;
        foreach (var b in list)
        {
            var name = b?.BuffName;
            if (name == null) continue;
            foreach (var pre in HazardBuffPrefixes) if (name.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public bool Busy => current != null && current.isPlaying;

    public void Stop()
    {
        if (current != null) { current.Stop(); Destroy(current.gameObject); }
        current = null;
    }

    // ---- playing --------------------------------------------------------------------------------

    // Called instead of the game's cough. Returns false when nothing could be played (then the game's cough plays).
    public bool PlayReplacement(EntityPlayerLocal p)
    {
        if (Busy) return true;   // the last cough is still going: skip this one instead of stacking them
        switch (CoughSettings.Mode)
        {
            case CoughMode.Game: return PlayGameSound(CoughSettings.GameSound, p);
            case CoughMode.Custom: return PlayCustom(p);
            default: return false;
        }
    }

    public bool PlayGameSound(string name, EntityPlayerLocal p)
    {
        try
        {
            if (string.IsNullOrEmpty(name) || p == null) return false;
            if (!Audio.Manager.audioData.TryGetValue(name, out var data) || data == null) return false;
            var csm = data.GetRandomClip();
            if (csm == null) return false;
            var src = Audio.Manager.LoadAudio(false, 0f, csm.clipName, csm.audioSourceName);
            if (src == null) return false;
            PlayOn(src, p, src.volume);
            return true;
        }
        catch (Exception e) { Log.Warning("[BiomeCough] playing " + name + ": " + e.Message); return false; }
    }

    public bool PlayCustom(EntityPlayerLocal p)
    {
        var clip = PickCustom(p);
        if (clip == null || p == null) return false;
        try
        {
            // Borrow the game's player voice source so the clip follows the game's volume sliders.
            AudioSource src = null;
            if (Audio.Manager.audioData.TryGetValue("player1smoke", out var data) && data != null)
            {
                var csm = data.GetRandomClip();
                if (csm != null) src = Audio.Manager.LoadAudio(false, 0f, csm.clipName, csm.audioSourceName);
            }
            if (src == null) src = new GameObject("BiomeCoughCustom").AddComponent<AudioSource>();
            src.clip = clip;
            PlayOn(src, p, 1f);
            return true;
        }
        catch (Exception e) { Log.Warning("[BiomeCough] playing your file: " + e.Message); return false; }
    }

    void PlayOn(AudioSource src, EntityPlayerLocal p, float baseVolume)
    {
        Stop();
        var go = src.gameObject;
        go.transform.SetParent(p.transform, false);
        go.transform.localPosition = Vector3.zero;
        src.loop = false;                 // a looping ambience picked from the list must not run forever
        src.playOnAwake = false;
        src.spatialBlend = 0f;            // inside your head, like the cough
        src.pitch = 1f;
        src.volume = Mathf.Clamp01(baseVolume) * CoughSettings.Volume;
        src.Play();
        current = src;
        float len = src.clip != null ? src.clip.length : 3f;
        Destroy(go, Mathf.Min(len, 30f) + 0.25f);   // long clips are cut at 30 seconds
    }

    AudioClip PickCustom(EntityPlayerLocal p)
    {
        var own = p != null && !p.IsMale ? female : male;
        var pool = own.Count > 0 ? own : shared;
        if (pool.Count == 0) pool = male.Count > 0 ? male : female;   // only one gender folder filled: use it for both
        if (pool.Count == 0) return null;
        int i = rng.Next(pool.Count);
        if (pool.Count > 1 && i == lastPick) i = (i + 1) % pool.Count;
        lastPick = i;
        return pool[i];
    }

    // ---- loading your files ---------------------------------------------------------------------

    public void ReloadCustom()
    {
        if (Loading) return;
        StartCoroutine(LoadAll());
    }

    IEnumerator LoadAll()
    {
        Loading = true;
        var s = new List<AudioClip>(); var m = new List<AudioClip>(); var f = new List<AudioClip>();
        int failed = 0;
        var dirs = new[] { (CoughSettings.SoundsDir, s), (Path.Combine(CoughSettings.SoundsDir, "Male"), m), (Path.Combine(CoughSettings.SoundsDir, "Female"), f) };
        foreach (var (dir, into) in dirs)
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.GetFiles(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var type = TypeOf(file);
                if (type == AudioType.UNKNOWN) continue;
                var uri = new Uri(Path.GetFullPath(file)).AbsoluteUri;
                using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, type))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) { failed++; Log.Warning("[BiomeCough] Could not load " + file + ": " + req.error); continue; }
                    var clip = DownloadHandlerAudioClip.GetContent(req);
                    if (clip == null || clip.length <= 0f) { failed++; Log.Warning("[BiomeCough] " + file + ": empty or unsupported audio"); continue; }
                    clip.name = Path.GetFileName(file);
                    into.Add(clip);
                }
            }
        }
        shared.Clear(); shared.AddRange(s);
        male.Clear(); male.AddRange(m);
        female.Clear(); female.AddRange(f);
        LoadNote = CustomCount == 0
            ? "No sound files in the Sounds folder yet."
            : "Loaded " + CustomCount + " file(s): " + s.Count + " for both, " + m.Count + " male, " + f.Count + " female" + (failed > 0 ? ", " + failed + " failed (see the log)" : "") + ".";
        Log.Out("[BiomeCough] " + LoadNote);
        Loading = false;
    }

    static AudioType TypeOf(string file)
    {
        switch (Path.GetExtension(file).ToLowerInvariant())
        {
            case ".ogg": return AudioType.OGGVORBIS;
            case ".wav": return AudioType.WAV;
            case ".mp3": return AudioType.MPEG;
            default: return AudioType.UNKNOWN;
        }
    }
}

// The hazard buffs call this for the local player only.
[HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.PlayInsidePlayerHead), new[] { typeof(string), typeof(int), typeof(float), typeof(bool), typeof(bool) })]
public static class CoughSoundPatch
{
    static bool Prefix(string soundGroupName, int entityID)
    {
        try
        {
            if (CoughSettings.Mode == CoughMode.Default || !CoughPlayer.IsCough(soundGroupName)) return true;
            var world = GameManager.Instance != null ? GameManager.Instance.World : null;
            var p = world != null ? world.GetPrimaryPlayer() : null;
            if (p == null || (entityID >= 0 && entityID != p.entityId)) return true;
            if (CoughSettings.OnlyBiomeHazards && !CoughPlayer.HasBiomeHazard(p)) return true;
            if (CoughSettings.Mode == CoughMode.Mute) return false;
            var player = CoughPlayer.Instance;
            return player == null || !player.PlayReplacement(p);   // nothing to play: keep the game's cough
        }
        catch (Exception e) { Log.Warning("[BiomeCough] cough: " + e.Message); return true; }
    }
}

// "/cough" typed in chat: open the menu here and never send it to the server.
[HarmonyPatch(typeof(XUiC_Chat), nameof(XUiC_Chat.TextInput_OnSubmitHandler))]
public static class CoughChatPatch
{
    static bool Prefix(XUiC_Chat __instance, string _text)
    {
        try
        {
            var t = (_text ?? "").Trim();
            if (!t.StartsWith("/")) return true;
            var parts = t.Substring(1).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || !parts[0].Equals(CoughSettings.ChatCommand, StringComparison.OrdinalIgnoreCase)) return true;
            if (__instance.txtInput != null) __instance.txtInput.Text = "";
            __instance.xui.playerUI.windowManager.Close(__instance.WindowGroup);
            CoughMenu.RunCommand(parts.Skip(1).ToList(), CoughMenu.ChatReply);
            return false;
        }
        catch (Exception e) { Log.Warning("[BiomeCough] chat: " + e.Message); return true; }
    }
}

// The same in the F1 console, on this PC.
public class ConsoleCmdBiomeCough : ConsoleCmdAbstract
{
    public override bool IsExecuteOnClient => true;
    public override int DefaultPermissionLevel => 1000;
    public override string[] getCommands() => new[] { "cough" };
    public override string getDescription() => "Biome Cough Sound: open the cough sound menu, or set it from here";
    public override string getHelp() => CoughMenu.Help;

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        if (GameManager.IsDedicatedServer) { SingletonMonoBehaviour<SdtdConsole>.Instance.Output("Biome Cough Sound only runs on a player's PC."); return; }
        CoughMenu.RunCommand(_params, s => SingletonMonoBehaviour<SdtdConsole>.Instance.Output(s));
    }
}

// The picker window (IMGUI, so the mod needs no XUi files that a dedicated server would overwrite).
public class CoughMenu : MonoBehaviour
{
    public static CoughMenu Instance;
    static bool openSoon;

    bool open;
    Rect rect;
    Vector2 scroll;
    string search = "", lastSearch = null, note = "";
    List<string> all, shown = new List<string>();
    string previewing;
    GUIStyle rowStyle, smallStyle;

    public const string Help =
        "/cough                 - open the cough sound menu\n" +
        "/cough default         - the game's normal cough\n" +
        "/cough mute            - no cough sound\n" +
        "/cough custom          - your own files from Mods/AzraelBiomeCough/Sounds\n" +
        "/cough sound <name>    - a game sound by name (pick from the menu to browse)\n" +
        "/cough reload          - load your files again after adding some\n" +
        "/cough test            - play what you'd hear now\n" +
        "/cough volume <0-100>  - replacement volume\n" +
        "(In the F1 console type it without the /.)";

    void Awake() => Instance = this;

    public static void ChatReply(string msg)
    {
        try { GameManager.Instance.ChatMessageClient(EChatType.Global, -1, "[BiomeCough] " + msg, null, EMessageSender.Server, GeneratedTextManager.BbCodeSupportMode.NotSupported); }
        catch { Log.Out("[BiomeCough] " + msg); }
    }

    public static void RunCommand(List<string> args, Action<string> reply)
    {
        var p = Me();
        var player = CoughPlayer.Instance;
        string a = args.Count > 0 ? args[0].ToLowerInvariant() : "";
        switch (a)
        {
            case "": case "menu": case "open":
                if (p == null) { reply("Join a world first."); return; }
                openSoon = true;   // the chat window is closing this frame; open once it's gone
                return;
            case "help": case "?":
                foreach (var line in Help.Split('\n')) reply(line);
                return;
            case "default": case "normal": case "off":
                Set(CoughMode.Default, null, reply); return;
            case "mute": case "none":
                Set(CoughMode.Mute, null, reply); return;
            case "custom": case "mine": case "files":
                Set(CoughMode.Custom, null, reply);
                if (player != null && player.CustomCount == 0) reply("No files loaded yet: put .ogg/.wav/.mp3 in Mods/AzraelBiomeCough/Sounds, then /cough reload. Until then you hear the normal cough.");
                return;
            case "sound": case "game":
                if (args.Count < 2) { reply("Usage: /cough sound <name>. Open /cough to browse the names."); return; }
                var name = args[1];
                if (!Audio.Manager.audioData.ContainsKey(name)) { reply("The game has no sound called " + name + "."); return; }
                Set(CoughMode.Game, name, reply); return;
            case "reload":
                if (player != null) { player.ReloadCustom(); reply("Loading your files from the Sounds folder..."); }
                return;
            case "test":
                Test(reply); return;
            case "volume":
                if (args.Count >= 2 && float.TryParse(args[1].TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                {
                    CoughSettings.Volume = Mathf.Clamp01(v > 1f ? v / 100f : v);
                    CoughSettings.Save(out _);
                    reply("Volume " + Mathf.RoundToInt(CoughSettings.Volume * 100) + "%.");
                }
                else reply("Usage: /cough volume <0-100>");
                return;
            default:
                reply("Unknown option. /cough help lists them.");
                return;
        }
    }

    static void Set(CoughMode mode, string gameSound, Action<string> reply)
    {
        CoughSettings.Mode = mode;
        if (gameSound != null) CoughSettings.GameSound = gameSound;
        bool ok = CoughSettings.Save(out var err);
        reply("Cough: " + CoughSettings.Describe() + "." + (ok ? "" : " (Couldn't save settings.txt: " + err + ")"));
    }

    static void Test(Action<string> reply)
    {
        var p = Me();
        var player = CoughPlayer.Instance;
        if (p == null || player == null) { reply("Join a world first."); return; }
        player.Stop();
        switch (CoughSettings.Mode)
        {
            case CoughMode.Mute: reply("Muted: no sound."); return;
            case CoughMode.Default: Audio.Manager.PlayInsidePlayerHead(p.IsMale ? "player1smoke" : "player2smoke", p.entityId); return;
            default:
                if (!player.PlayReplacement(p)) { reply("Nothing to play, so you'd hear the normal cough."); Audio.Manager.PlayInsidePlayerHead(p.IsMale ? "player1smoke" : "player2smoke", p.entityId); }
                return;
        }
    }

    static EntityPlayerLocal Me()
    {
        var world = GameManager.Instance != null ? GameManager.Instance.World : null;
        return world != null ? world.GetPrimaryPlayer() : null;
    }

    // ---- window --------------------------------------------------------------------------------

    void Update()
    {
        try
        {
            var p = Me();
            if (p == null) { if (open) Close(); openSoon = false; return; }
            if (openSoon && !GameManager.Instance.isAnyCursorWindowOpen()) { openSoon = false; Open(); }
            if (open && Input.GetKeyDown(KeyCode.Escape)) Close();
        }
        catch (Exception e) { Log.Warning("[BiomeCough] menu: " + e.Message); }
    }

    void Open()
    {
        if (open) return;
        open = true;
        note = "";
        all = Audio.Manager.audioData.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();
        lastSearch = null;
        float w = Mathf.Min(720f, Screen.width - 40f), h = Mathf.Min(760f, Screen.height - 40f);
        rect = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
        GameManager.Instance.SetCursorEnabledOverride(true, true);
        InputUtils.EnableAllPlayerActions(false);   // typing in the search box must not move you or open other windows
        Me()?.SetControllable(false);
    }

    void Close()
    {
        open = false;
        previewing = null;
        try
        {
            InputUtils.EnableAllPlayerActions(true);
            GameManager.Instance?.SetCursorEnabledOverride(false, false);
            Me()?.SetControllable(true);
        }
        catch (Exception e) { Log.Warning("[BiomeCough] closing menu: " + e.Message); }
    }

    void OnGUI()
    {
        if (!open) return;
        try
        {
            if (rowStyle == null)
            {
                rowStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, richText = true };
                smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true, richText = true };
            }
            rect = GUI.Window(0x43_4F_55, rect, Draw, "Biome Cough Sound " + AzraelBiomeCoughMod.Version);
        }
        catch (Exception e) { Log.Warning("[BiomeCough] menu draw: " + e.Message); }
    }

    const float RowH = 26f;

    void Draw(int id)
    {
        var p = Me();
        var player = CoughPlayer.Instance;

        GUILayout.Label("Now: <b>" + CoughSettings.Describe() + "</b>", rowStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(CoughSettings.Mode == CoughMode.Default, " Normal cough", "Button")) Pick(CoughMode.Default, null);
        if (GUILayout.Toggle(CoughSettings.Mode == CoughMode.Mute, " Mute", "Button")) Pick(CoughMode.Mute, null);
        if (GUILayout.Toggle(CoughSettings.Mode == CoughMode.Custom, " Use my files (" + (player?.CustomCount ?? 0) + ")", "Button")) Pick(CoughMode.Custom, null);
        if (GUILayout.Button("Test", GUILayout.Width(70))) Test(s => note = s);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        GUILayout.Label("Volume", GUILayout.Width(60));
        float v = GUILayout.HorizontalSlider(CoughSettings.Volume, 0f, 1f, GUILayout.ExpandWidth(true));
        v = Mathf.Round(v * 100f) / 100f;
        if (!Mathf.Approximately(v, CoughSettings.Volume)) { CoughSettings.Volume = v; dirtyVolume = true; }
        GUILayout.Label(Mathf.RoundToInt(CoughSettings.Volume * 100) + "%", GUILayout.Width(44));
        GUILayout.EndHorizontal();
        if (dirtyVolume && Event.current.type == EventType.MouseUp) { dirtyVolume = false; CoughSettings.Save(out _); }

        bool only = GUILayout.Toggle(CoughSettings.OnlyBiomeHazards, " Only in burnt forest, desert, snow and wasteland (leave on unless another mod reuses the cough)");
        if (only != CoughSettings.OnlyBiomeHazards) { CoughSettings.OnlyBiomeHazards = only; CoughSettings.Save(out _); }

        GUILayout.Space(6);
        GUILayout.Label("<b>Or pick a sound from the game</b>  (Play to hear it, Use to make it your cough)", rowStyle);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Search", GUILayout.Width(60));
        GUI.SetNextControlName("coughSearch");
        search = GUILayout.TextField(search ?? "", 60, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Clear", GUILayout.Width(60))) search = "";
        if (GUILayout.Button("Stop", GUILayout.Width(60))) { player?.Stop(); previewing = null; }
        GUILayout.EndHorizontal();

        if (search != lastSearch)
        {
            lastSearch = search;
            var words = (search ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            shown = words.Length == 0 ? all : all.Where(n => words.All(w => n.ToLowerInvariant().Contains(w))).ToList();
            scroll = Vector2.zero;
        }
        GUILayout.Label(shown.Count + " of " + all.Count + " sounds. Try: smoke, cough, pain, grunt, horn, chicken, silly, zombie.", smallStyle);

        // Only the rows on screen are drawn (there are thousands of sounds).
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
        float viewH = Mathf.Max(100f, rect.height - 330f);
        int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / RowH) - 2);
        int last = Mathf.Min(shown.Count, first + Mathf.CeilToInt(viewH / RowH) + 6);
        GUILayout.Space(first * RowH);
        for (int i = first; i < last; i++)
        {
            string name = shown[i];
            bool chosen = CoughSettings.Mode == CoughMode.Game && name.Equals(CoughSettings.GameSound, StringComparison.OrdinalIgnoreCase);
            GUILayout.BeginHorizontal(GUILayout.Height(RowH));
            if (GUILayout.Button(previewing == name && player != null && player.Busy ? "■" : "▶", GUILayout.Width(34), GUILayout.Height(RowH - 4)))
            {
                if (previewing == name && player != null && player.Busy) { player.Stop(); previewing = null; }
                else if (player != null && p != null)
                {
                    previewing = name;
                    if (!player.PlayGameSound(name, p)) note = name + " has no clip that can play on its own.";
                }
            }
            GUILayout.Label(chosen ? "<b><color=#7CFC00>" + name + "</color></b>" : name, rowStyle, GUILayout.Height(RowH - 4));
            if (GUILayout.Button(chosen ? "In use" : "Use", GUILayout.Width(70), GUILayout.Height(RowH - 4))) Pick(CoughMode.Game, name);
            GUILayout.EndHorizontal();
        }
        GUILayout.Space(Mathf.Max(0, shown.Count - last) * RowH);
        GUILayout.EndScrollView();

        GUILayout.Space(4);
        GUILayout.Label("<b>Your own sounds:</b> put .ogg, .wav or .mp3 files in <b>Mods/AzraelBiomeCough/Sounds</b> (or its Male / Female folders), then Reload and Use my files. Full steps: Sounds/HOW_TO_ADD_SOUNDS.txt.", smallStyle);
        if (player != null && player.LoadNote.Length > 0) GUILayout.Label(player.Loading ? "Loading your files..." : player.LoadNote, smallStyle);
        if (note.Length > 0) GUILayout.Label(note, smallStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Reload my files")) { player?.ReloadCustom(); note = ""; }
        if (GUILayout.Button("Open Sounds folder")) OpenFolder();
        if (GUILayout.Button("Close")) Close();
        GUILayout.EndHorizontal();
        GUI.DragWindow(new Rect(0, 0, 10000, 22));
    }

    bool dirtyVolume;

    void Pick(CoughMode mode, string gameSound)
    {
        if (CoughSettings.Mode == mode && (gameSound == null || gameSound == CoughSettings.GameSound)) return;
        Set(mode, gameSound, s => note = s);
    }

    void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(CoughSettings.SoundsDir);
            Application.OpenURL(new Uri(Path.GetFullPath(CoughSettings.SoundsDir)).AbsoluteUri);
        }
        catch (Exception e) { note = "Couldn't open the folder: " + e.Message; }
    }
}
