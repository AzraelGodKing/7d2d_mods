using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using AzraelHonkSounds;
using UnityEngine;
using UnityEngine.Networking;

namespace AzraelHonkSounds.K9DeathSound;

// K9 Death Sound.
// Server: Config/entityclasses.xml sets the K9 death sound to "AzraelK9Death/bicycle_horn". The game drops
// the part before "/" when it plays a sound, so everyone hears the bicycle horn. The code does nothing there.
// Player PC with this mod and a k9death.ogg/.wav/.mp3: when a sound starting with "AzraelK9Death/" is about
// to play, play that clip at the animal instead, so this player hears their clip and not the horn.
public class AzraelK9DeathSoundMod
{
    public void InitMod(string featurePath)
    {
        if (GameManager.IsDedicatedServer)
        {
            Log.Out("[K9DeathSound] Dedicated server: K9s use the bicycle horn for everyone (no code needed here).");
            return;
        }
        K9Settings.ModPath = featurePath;
        K9Settings.Load();
        var go = new GameObject("AzraelK9DeathSound");
        UnityEngine.Object.DontDestroyOnLoad(go);
        K9Player.Instance = go.AddComponent<K9Player>();
        var harmony = new Harmony("azrael.k9deathsound");
        foreach (Type t in Features.TypesOf(typeof(AzraelK9DeathSoundMod)))
        {
            if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try { harmony.CreateClassProcessor(t).Patch(); }
            catch (Exception e) { Log.Error("[K9DeathSound] BROKEN: patch " + t.Name + " failed (the game may have changed): " + e.Message); }
        }
        Log.Out("[K9DeathSound] Loaded.");
    }
}

public static class K9Settings
{
    public const string Marker = "AzraelK9Death/";
    public static string ModPath = "";
    public static float Volume = 1f;
    public static float MaxDistance = 50f;

    public static void Load()
    {
        try
        {
            var file = Path.Combine(ModPath, "settings.txt");
            if (!File.Exists(file)) return;
            foreach (var raw in File.ReadAllLines(file))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var k = line.Substring(0, eq).Trim().ToLowerInvariant();
                var v = line.Substring(eq + 1).Trim();
                if (k == "volume" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var vol)) Volume = Mathf.Clamp01(vol);
                else if (k == "maxdistance" && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) MaxDistance = Mathf.Clamp(d, 5f, 200f);
            }
        }
        catch (Exception e) { Log.Warning("[K9DeathSound] settings.txt: " + e.Message); }
    }

    public static bool IsK9(string soundName) =>
        soundName != null && soundName.StartsWith(Marker, StringComparison.OrdinalIgnoreCase);
}

public class K9Player : MonoBehaviour
{
    public static K9Player Instance;
    public AudioClip Clip;
    public string ClipFile;
    float lastPlay = -1f;
    Vector3 lastPos;

    public bool Ready => Clip != null;

    void Start() => StartCoroutine(LoadClip());

    IEnumerator LoadClip()
    {
        var candidates = new List<(string file, AudioType type)> {
            ("k9death.ogg", AudioType.OGGVORBIS), ("k9death.wav", AudioType.WAV), ("k9death.mp3", AudioType.MPEG) };
        foreach (var (file, type) in candidates)
        {
            var full = Path.Combine(K9Settings.ModPath, file);
            if (!File.Exists(full)) continue;
            var uri = new Uri(Path.GetFullPath(full)).AbsoluteUri;
            using (var req = UnityWebRequestMultimedia.GetAudioClip(uri, type))
            {
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { Log.Warning($"[K9DeathSound] Could not load {file}: {req.error}"); continue; }
                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null || clip.length <= 0f) { Log.Warning($"[K9DeathSound] {file}: empty or unsupported audio"); continue; }
                clip.name = file; Clip = clip; ClipFile = file;
                Log.Out($"[K9DeathSound] Loaded {file} ({clip.length:0.0}s). K9 deaths play it on this PC.");
                yield break;
            }
        }
        Log.Out("[K9DeathSound] No k9death.ogg / .wav / .mp3 in Mods/AzraelHonkSounds/K9DeathSound, so you hear the vanilla sound like everyone else.");
    }

    // position is a Unity scene position (already origin-adjusted).
    public void PlayAt(Vector3 position)
    {
        if (Clip == null) return;
        // The same death can reach this PC through more than one path; play it once.
        if (Time.realtimeSinceStartup - lastPlay < 0.25f && (position - lastPos).sqrMagnitude < 4f) return;
        lastPlay = Time.realtimeSinceStartup; lastPos = position;

        var go = new GameObject("K9DeathSoundOneShot");
        go.transform.position = position;
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.clip = Clip;
        src.volume = K9Settings.Volume;
        src.spatialBlend = 1f;               // 3D: comes from the animal
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 3f;
        src.maxDistance = K9Settings.MaxDistance;
        src.Play();
        Destroy(go, Clip.length + 0.25f);
    }
}

// Sound played on an entity (how a death sound normally plays).
[HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.Play), new[] { typeof(Entity), typeof(string), typeof(float), typeof(bool) })]
public static class K9EntitySoundPatch
{
    static bool Prefix(Entity _entity, string soundGroupName, ref Audio.Handle __result)
    {
        try
        {
            if (!K9Settings.IsK9(soundGroupName) || _entity == null) return true;
            var p = K9Player.Instance;
            if (p == null || !p.Ready) return true;
            p.PlayAt(_entity.position - Origin.position);
            __result = null;
            return false;
        }
        catch (Exception e) { Log.Warning("[K9DeathSound] entity sound: " + e.Message); return true; }
    }
}

// Sound played at a position (fallback path some network messages use).
[HarmonyPatch(typeof(Audio.Manager), nameof(Audio.Manager.Play), new[] { typeof(Vector3), typeof(string), typeof(int), typeof(bool), typeof(float) })]
public static class K9PositionSoundPatch
{
    static bool Prefix(Vector3 position, string soundGroupName, ref Audio.Handle __result)
    {
        try
        {
            if (!K9Settings.IsK9(soundGroupName)) return true;
            var p = K9Player.Instance;
            if (p == null || !p.Ready) return true;
            p.PlayAt(position - Origin.position);
            __result = null;
            return false;
        }
        catch (Exception e) { Log.Warning("[K9DeathSound] position sound: " + e.Message); return true; }
    }
}
