using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;

// settings.txt is the source of truth for how long each bag stays. Those numbers are written
// into Config/entityclasses.xml before the game loads configs, so the server sends the same
// times to clients when they connect. kbags reload does that again without a process restart.
// A new DLL still needs a restart: the game loads each mod assembly once at boot.

public class AzraelKeepBackpacks : IModApi
{
    public const string Tag = "[KeepBackpacks]";

    public void InitMod(Mod _modInstance)
    {
        KbConfig.ModPath = _modInstance.Path;
        KbConfig.Load();
        KbConfig.WriteXml();
        ModEvents.GameStartDone.RegisterHandler(OnGameStart);
        ModEvents.ChatMessage.RegisterHandler(KbChat.OnChat);
        var harmony = new Harmony("azrael.keepbackpacks");
        foreach (Type t in typeof(AzraelKeepBackpacks).Assembly.GetTypes())
        {
            if (t.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try { harmony.CreateClassProcessor(t).Patch(); }
            catch (Exception e) { Log.Error(Tag + " BROKEN: patch " + t.Name + " failed (the game may have changed): " + e.Message); }
        }
        Log.Out($"{Tag} Loaded. Times come from settings.txt. Players do not install this mod.");
    }

    static void OnGameStart(ref ModEvents.SGameStartDoneData _data)
    {
        try
        {
            KbConfig.Load();
            int bags = KbConfig.Apply();
            Log.Out($"{Tag} Applied bag times ({bags} already loaded).");
        }
        catch (Exception e)
        {
            // Never let a game update break server start-up; the XML times still apply.
            Log.Warning($"{Tag} Could not apply bag times at start-up: {e.Message}");
        }
    }
}

public static class KbConfig
{
    public const int PermanentSeconds = 100000000;
    public const int MaxSeconds = int.MaxValue / 20; // 107374182; above this, seconds*20 overflows

    public static string ModPath;
    public static int DeathBackpack = PermanentSeconds;
    public static int DroppedItems = 86400;
    public static int VehicleBag = 86400;
    public static int ZombieLoot = 86400;
    // Death backpacks only open for their owner (and party/allies) for this many real seconds.
    public static int OwnerOnly = 900;
    public static bool OwnerOnlyParty = true;
    public static bool OwnerOnlyAllies = true;
    public static string BagCommand = "/mybag";

    static string SettingsPath => Path.Combine(ModPath, "settings.txt");
    static string PasswordPath => Path.Combine(ModPath, "password.txt");
    static string XmlPath => Path.Combine(ModPath, "Config", "entityclasses.xml");

    public static void Load()
    {
        DeathBackpack = PermanentSeconds;
        DroppedItems = 86400;
        VehicleBag = 86400;
        ZombieLoot = 86400;
        OwnerOnly = 900;
        OwnerOnlyParty = true;
        OwnerOnlyAllies = true;
        BagCommand = "/mybag";
        try
        {
            if (!File.Exists(SettingsPath))
            {
                WriteSettings();
                return;
            }
            foreach (var raw in File.ReadAllLines(SettingsPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim();
                string value = line.Substring(eq + 1).Trim();
                if (key.Equals("OwnerOnlyParty", StringComparison.OrdinalIgnoreCase) || key.Equals("OwnerOnlyAllies", StringComparison.OrdinalIgnoreCase))
                {
                    bool on = value.Equals("on", StringComparison.OrdinalIgnoreCase) || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value == "1";
                    bool off = value.Equals("off", StringComparison.OrdinalIgnoreCase) || value.Equals("false", StringComparison.OrdinalIgnoreCase) || value == "0";
                    if (!on && !off) { Log.Warning($"{AzraelKeepBackpacks.Tag} Ignoring {key}={value} in settings.txt (use on or off)."); continue; }
                    if (key.Equals("OwnerOnlyParty", StringComparison.OrdinalIgnoreCase)) OwnerOnlyParty = on; else OwnerOnlyAllies = on;
                    continue;
                }
                if (key.Equals("BagCommand", StringComparison.OrdinalIgnoreCase))
                {
                    if (value.Length > 1 && value[0] == '/' && value.IndexOf(' ') < 0) BagCommand = value;
                    else Log.Warning($"{AzraelKeepBackpacks.Tag} Ignoring BagCommand={value} (it must start with / and have no spaces).");
                    continue;
                }
                if (!TryParseDuration(value, out int seconds, out bool clamped))
                {
                    Log.Warning($"{AzraelKeepBackpacks.Tag} Ignoring {key}={value} in settings.txt.");
                    continue;
                }
                if (clamped)
                    Log.Warning($"{AzraelKeepBackpacks.Tag} {key} was too large and was capped at {MaxSeconds} seconds.");
                if (key.Equals("DeathBackpack", StringComparison.OrdinalIgnoreCase)) DeathBackpack = seconds;
                else if (key.Equals("DroppedItems", StringComparison.OrdinalIgnoreCase)) DroppedItems = seconds;
                else if (key.Equals("VehicleBag", StringComparison.OrdinalIgnoreCase)) VehicleBag = seconds;
                else if (key.Equals("ZombieLoot", StringComparison.OrdinalIgnoreCase)) ZombieLoot = seconds;
                else if (key.Equals("OwnerOnly", StringComparison.OrdinalIgnoreCase)) OwnerOnly = seconds;
                else Log.Warning($"{AzraelKeepBackpacks.Tag} Unknown setting '{key}'.");
            }
        }
        catch (Exception e)
        {
            Log.Warning($"{AzraelKeepBackpacks.Tag} Could not read settings.txt: {e.Message}");
        }
    }

    public static void WriteXml()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(XmlPath));
            File.WriteAllText(XmlPath,
                "<configs>\r\n" +
                "\t<!-- Written from settings.txt. Edit settings.txt, then run:  kbags reload -->\r\n" +
                $"\t<set xpath=\"/entity_classes/entity_class[@name='Backpack']/property[@name='TimeStayAfterDeath']/@value\">{DeathBackpack}</set>\r\n" +
                $"\t<set xpath=\"/entity_classes/entity_class[@name='DroppedLootContainer']/property[@name='TimeStayAfterDeath']/@value\">{DroppedItems}</set>\r\n" +
                $"\t<set xpath=\"/entity_classes/entity_class[@name='DroppedVehicleContainer']/property[@name='TimeStayAfterDeath']/@value\">{VehicleBag}</set>\r\n" +
                $"\t<set xpath=\"/entity_classes/entity_class[starts-with(@name,'EntityLootContainer')]/property[@name='TimeStayAfterDeath']/@value\">{ZombieLoot}</set>\r\n" +
                "</configs>\r\n");
        }
        catch (Exception e)
        {
            Log.Warning($"{AzraelKeepBackpacks.Tag} Could not write entityclasses.xml: {e.Message}");
        }
    }

    // Push the times into the live entity classes, then onto bags that are already loaded.
    // Bags in unloaded areas pick up the class value the next time that area loads.
    public static int Apply()
    {
        SetClass("Backpack", DeathBackpack);
        SetClass("DroppedLootContainer", DroppedItems);
        SetClass("DroppedVehicleContainer", VehicleBag);
        if (EntityClass.list != null)
        {
            foreach (var pair in EntityClass.list.Dict)
            {
                var name = pair.Value.entityClassName;
                if (name != null && name.StartsWith("EntityLootContainer", StringComparison.Ordinal))
                    pair.Value.Properties.SetValue(EntityClass.PropTimeStayAfterDeath, ZombieLoot.ToString(CultureInfo.InvariantCulture));
            }
        }
        return ApplyToLoaded();
    }

    public static bool ReloadClasses()
    {
        try
        {
            WorldStaticData.Reset("entityclasses");
            return true;
        }
        catch (Exception e)
        {
            Log.Warning($"{AzraelKeepBackpacks.Tag} Entity class reload failed: {e.Message}");
            return false;
        }
    }

    public static bool HasPassword()
    {
        try { return File.Exists(PasswordPath) && File.ReadAllText(PasswordPath).Trim().Length > 0; }
        catch { return false; }
    }

    public static void SetPassword(string password)
    {
        File.WriteAllText(PasswordPath, password.Trim() + "\n");
    }

    public static bool PasswordMatches(string password)
    {
        try
        {
            if (!File.Exists(PasswordPath)) return false;
            string saved = File.ReadAllText(PasswordPath).Trim();
            return saved.Length > 0 && string.Equals(saved, password ?? "", StringComparison.Ordinal);
        }
        catch (Exception e)
        {
            Log.Warning($"{AzraelKeepBackpacks.Tag} Could not read password.txt: {e.Message}");
            return false;
        }
    }

    public static string Format(int seconds)
    {
        if (seconds == PermanentSeconds) return $"permanent ({seconds}s)";
        if (seconds == 0) return "0 (vanishes immediately)";
        if (seconds % 3600 == 0) return $"{seconds / 3600}h ({seconds}s)";
        if (seconds % 60 == 0) return $"{seconds / 60}m ({seconds}s)";
        return $"{seconds}s";
    }

    static void WriteSettings()
    {
        File.WriteAllText(SettingsPath,
            "DeathBackpack=permanent\r\nDroppedItems=24h\r\nVehicleBag=24h\r\nZombieLoot=24h\r\n" +
            "OwnerOnly=15m\r\nOwnerOnlyParty=on\r\nOwnerOnlyAllies=on\r\nBagCommand=/mybag\r\n");
    }

    static void SetClass(string name, int seconds)
    {
        if (EntityClass.list == null) return;
        if (!EntityClass.list.TryGetValue(EntityClass.FromString(name), out var ec) || ec == null) return;
        ec.Properties.SetValue(EntityClass.PropTimeStayAfterDeath, seconds.ToString(CultureInfo.InvariantCulture));
    }

    static int ApplyToLoaded()
    {
        var world = GameManager.Instance?.World;
        if (world?.Entities?.list == null) return 0;
        int n = 0;
        var list = world.Entities.list;
        for (int i = 0; i < list.Count; i++)
        {
            var entity = list[i];
            if (entity == null) continue;
            // Game 3.3: death backpacks and loot bags share EntityContainerAbs.timeStayAfterDeath
            // (3.2's EntityBackpack.ticksStayAfterDeath is gone).
            if (!(entity is EntityContainerAbs container)) continue;
            string name = EntityClass.GetEntityClassName(entity.entityClass);
            int seconds = -1;
            if (entity is EntityBackpack && name == "Backpack") seconds = DeathBackpack;
            else if (name == "DroppedLootContainer") seconds = DroppedItems;
            else if (name == "DroppedVehicleContainer") seconds = VehicleBag;
            else if (name != null && name.StartsWith("EntityLootContainer", StringComparison.Ordinal)) seconds = ZombieLoot;
            if (seconds >= 0)
            {
                container.timeStayAfterDeath = seconds * 20;
                n++;
            }
        }
        return n;
    }

    // Removes dropped-item bags and loose items in loaded areas.
    // Leaves death backpacks, zombie loot bags, and vehicle storage bags.
    // With center and radius > 0, only within that many blocks of center. dryRun only counts.
    public static void ClearDroppedItems(out int bags, out int loose) => ClearDroppedItems(out bags, out loose, null, 0, false);

    public static void ClearDroppedItems(out int bags, out int loose, UnityEngine.Vector3? center, float radius, bool dryRun)
    {
        bags = 0;
        loose = 0;
        var world = GameManager.Instance?.World;
        if (world?.Entities?.list == null) return;
        var list = world.Entities.list;
        var copy = new List<Entity>(list.Count);
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null) copy.Add(list[i]);

        for (int i = 0; i < copy.Count; i++)
        {
            var entity = copy[i];
            if (center.HasValue && radius > 0 && (entity.position - center.Value).sqrMagnitude > radius * radius) continue;
            string name = EntityClass.GetEntityClassName(entity.entityClass);
            if (name == "DroppedLootContainer" && entity is EntityLootContainer container)
            {
                if (!dryRun)
                {
                    container.bRemoved = true;
                    container.MarkToUnload();
                }
                bags++;
            }
            else if (name == "item" && entity.GetType() == typeof(EntityItem))
            {
                if (!dryRun)
                {
                    entity.lifetime = 0f;
                    entity.SetDead();
                    entity.MarkToUnload();
                }
                loose++;
            }
        }
    }

    static bool TryParseDuration(string text, out int seconds, out bool clamped)
    {
        seconds = 0;
        clamped = false;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim().ToLowerInvariant();
        if (text == "permanent" || text == "forever")
        {
            seconds = PermanentSeconds;
            return true;
        }
        int factor = 1;
        if (text.EndsWith("h", StringComparison.Ordinal)) { factor = 3600; text = text.Substring(0, text.Length - 1).Trim(); }
        else if (text.EndsWith("m", StringComparison.Ordinal)) { factor = 60; text = text.Substring(0, text.Length - 1).Trim(); }
        else if (text.EndsWith("s", StringComparison.Ordinal)) { text = text.Substring(0, text.Length - 1).Trim(); }
        if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) || n < 0)
            return false;
        long total = n * factor;
        if (total > MaxSeconds) { total = MaxSeconds; clamped = true; }
        seconds = (int)total;
        return true;
    }
}

public class ConsoleCmdKbags : ConsoleCmdAbstract
{
    public override int DefaultPermissionLevel => 0;
    public override string[] getCommands() => new[] { "kbags" };
    public override string getDescription() => "Keep Backpacks: show times, reload them, set the clear password";
    public override string getHelp() =>
        "kbags                     - show the current times\n" +
        "kbags reload              - re-read settings.txt and apply it without a restart\n" +
        "kbags password <word>     - set the password required by kbclear\n" +
        "Players already connected keep the old times until they rejoin.";

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        var con = SingletonMonoBehaviour<SdtdConsole>.Instance;
        string arg = _params.Count > 0 ? _params[0].ToLowerInvariant() : "";
        if (arg == "reload")
        {
            KbConfig.Load();
            KbConfig.WriteXml();
            bool reset = KbConfig.ReloadClasses();
            int bags = KbConfig.Apply();
            con.Output("Keep Backpacks reloaded" + (reset ? "" : " (entity class reload failed, applied in memory)") + $".");
            con.Output($"Death backpack {KbConfig.Format(KbConfig.DeathBackpack)}, dropped items {KbConfig.Format(KbConfig.DroppedItems)}, vehicle bag {KbConfig.Format(KbConfig.VehicleBag)}, zombie loot {KbConfig.Format(KbConfig.ZombieLoot)}, owner-only {(KbConfig.OwnerOnly > 0 ? KbConfig.Format(KbConfig.OwnerOnly) : "off")}.");
            con.Output($"Updated {bags} loaded bags. Players already connected keep the old times until they rejoin. Unloaded areas pick this up when someone goes there.");
            return;
        }
        if (arg == "password")
        {
            if (_params.Count < 2 || string.IsNullOrWhiteSpace(_params[1]))
            {
                con.Output("Usage: kbags password <word>");
                return;
            }
            string password = string.Join(" ", _params.GetRange(1, _params.Count - 1)).Trim();
            KbConfig.SetPassword(password);
            con.Output("Clear password set. kbclear needs that password. It is saved on the server in password.txt.");
            return;
        }
        if (arg.Length > 0)
        {
            con.Output("Usage: kbags | kbags reload | kbags password <word>");
            return;
        }
        con.Output($"Death backpack: {KbConfig.Format(KbConfig.DeathBackpack)}");
        con.Output($"Dropped items: {KbConfig.Format(KbConfig.DroppedItems)}");
        con.Output($"Vehicle bag: {KbConfig.Format(KbConfig.VehicleBag)}");
        con.Output($"Zombie loot: {KbConfig.Format(KbConfig.ZombieLoot)}");
        con.Output(KbConfig.OwnerOnly > 0
            ? $"Owner-only: death backpacks open only for their owner" +
              (KbConfig.OwnerOnlyParty || KbConfig.OwnerOnlyAllies ? $" ({(KbConfig.OwnerOnlyParty ? "party" : "")}{(KbConfig.OwnerOnlyParty && KbConfig.OwnerOnlyAllies ? " and " : "")}{(KbConfig.OwnerOnlyAllies ? "allies" : "")} too)" : "") +
              $" for the first {KbConfig.Format(KbConfig.OwnerOnly)} (real time)"
            : "Owner-only: off");
        con.Output($"Players find their bags with {KbConfig.BagCommand} in chat.");
        con.Output(KbConfig.HasPassword() ? "Clear password: set.  kbclear <password>" : "Clear password: not set.  kbags password <word>");
    }
}

// Admins only (permission 0); the password is a second check. Does not remove death backpacks or zombie loot.
public class ConsoleCmdKbClear : ConsoleCmdAbstract
{
    public override int DefaultPermissionLevel => 0;
    public override string[] getCommands() => new[] { "kbclear" };
    public override string getDescription() => "Remove dropped items in loaded areas. Needs the password from kbags password.";
    public override string getHelp() =>
        "kbclear <password> [r=<blocks>] [count]\n" +
        "Removes dropped-item bags and loose items on the ground in loaded areas.\n" +
        "r=50 only clears within 50 blocks of you (in game) or of the only player online (server console).\n" +
        "count only counts what would be removed; nothing is removed.\n" +
        "Does not remove death backpacks, zombie loot bags, or vehicle storage bags.\n" +
        "Bags in unloaded areas stay until someone goes there.";

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        var con = SingletonMonoBehaviour<SdtdConsole>.Instance;
        if (_params.Count < 1)
        {
            con.Output("Usage: kbclear <password>");
            return;
        }
        if (!KbConfig.HasPassword())
        {
            con.Output("No clear password set. On the server console: kbags password <word>");
            return;
        }
        // Options come after the password: r=<blocks> and count.
        var words = new List<string>(_params);
        float radius = 0;
        bool dryRun = false;
        while (words.Count > 1)
        {
            string last = words[words.Count - 1].ToLowerInvariant();
            if (last == "count" || last == "dryrun") { dryRun = true; words.RemoveAt(words.Count - 1); continue; }
            int eqAt = last.IndexOf('=');
            if (eqAt > 0 && (last.StartsWith("r=") || last.StartsWith("radius=")) &&
                float.TryParse(last.Substring(eqAt + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float r) && r > 0)
            { radius = r; words.RemoveAt(words.Count - 1); continue; }
            break;
        }
        string password = string.Join(" ", words).Trim();
        if (!KbConfig.PasswordMatches(password))
        {
            con.Output("Wrong password.");
            return;
        }
        if (GameManager.Instance?.World == null)
        {
            con.Output("No world is running.");
            return;
        }
        UnityEngine.Vector3? center = null;
        string where = "in loaded areas";
        if (radius > 0)
        {
            var world = GameManager.Instance.World;
            EntityPlayer me = null;
            if (_senderInfo.RemoteClientInfo != null) me = world.GetEntity(_senderInfo.RemoteClientInfo.entityId) as EntityPlayer;
            else if (world.GetPrimaryPlayer() != null) me = world.GetPrimaryPlayer();
            else if (world.Players.list.Count == 1) me = world.Players.list[0];
            if (me == null)
            {
                con.Output("r= needs a position: run it in game, or from the server console with exactly one player online.");
                return;
            }
            center = me.position;
            where = $"within {radius:0} blocks of {me.EntityName}";
        }
        KbConfig.ClearDroppedItems(out int bags, out int loose, center, radius, dryRun);
        if (dryRun)
        {
            con.Output($"Would remove {bags} dropped-item bags and {loose} loose items {where}. Nothing was removed. Run it again without 'count' to clear them.");
            return;
        }
        con.Output($"Removed {bags} dropped-item bags and {loose} loose items {where}. Death backpacks, zombie loot, and vehicle bags were left alone. Unloaded areas were not changed.");
        Log.Out($"{AzraelKeepBackpacks.Tag} Cleared {bags} dropped-item bags and {loose} loose items {where}.");
    }
}

// /mybag: tells a player where their death backpacks are. The server keeps their positions in
// the player's saved data, so this works for bags in unloaded areas too.
public static class KbChat
{
    public static void Tell(int entityId, string msg)
    {
        try
        {
            GameManager.Instance.ChatMessageServer(null, EChatType.Whisper, -1, "[ffc860][Backpacks][-] " + msg,
                new List<int> { entityId }, EMessageSender.None);
        }
        catch (Exception e) { Log.Warning($"{AzraelKeepBackpacks.Tag} chat: " + e.Message); }
    }

    public static ModEvents.EModEventResult OnChat(ref ModEvents.SChatMessageData data)
    {
        try
        {
            if (data.SenderEntityId == -1 || string.IsNullOrEmpty(data.Message)) return ModEvents.EModEventResult.Continue;
            var msg = data.Message.Trim();
            var first = msg.Split(' ')[0];
            if (!first.Equals(KbConfig.BagCommand, StringComparison.OrdinalIgnoreCase)) return ModEvents.EModEventResult.Continue;
            ShowBags(data.SenderEntityId);
            return ModEvents.EModEventResult.StopHandlersAndVanilla;
        }
        catch (Exception e)
        {
            Log.Warning($"{AzraelKeepBackpacks.Tag} {KbConfig.BagCommand} failed: {e.Message}");
            return ModEvents.EModEventResult.Continue;
        }
    }

    static readonly string[] Compass = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };

    public static string Direction(UnityEngine.Vector3 from, UnityEngine.Vector3 to)
    {
        float dx = to.x - from.x, dz = to.z - from.z;
        // 0 degrees is north (+z), clockwise.
        double deg = (Math.Atan2(dx, dz) * 180.0 / Math.PI + 360.0) % 360.0;
        return Compass[(int)Math.Round(deg / 45.0) % 8];
    }

    static void ShowBags(int entityId)
    {
        var gm = GameManager.Instance;
        var world = gm.World;
        var pd = gm.persistentPlayers?.GetPlayerDataFromEntityID(entityId);
        var me = world?.GetEntity(entityId) as EntityPlayer;
        if (pd == null || me == null) return;
        var bags = new List<PersistentPlayerData.ProtectedBackpack>();
        pd.ProcessBackpacks(b => bags.Add(b));
        if (bags.Count == 0) { Tell(entityId, "You have no death backpacks out in the world."); return; }
        bags.Sort((a, b) => b.Timestamp.CompareTo(a.Timestamp));
        Tell(entityId, bags.Count == 1 ? "Your death backpack:" : $"Your {bags.Count} death backpacks, newest first:");
        uint now = GameUtils.WorldTimeToTotalMinutes(world.worldTime);
        int n = 0;
        foreach (var b in bags)
        {
            var pos = b.Position.ToVector3();
            int dist = (int)Math.Round(UnityEngine.Vector2.Distance(new UnityEngine.Vector2(me.position.x, me.position.z), new UnityEngine.Vector2(pos.x, pos.z)));
            ulong t = GameUtils.TotalMinutesToWorldTime(b.Timestamp);
            string when = $"day {GameUtils.WorldTimeToDays(t)} {GameUtils.WorldTimeToHours(t):00}:{GameUtils.WorldTimeToMinutes(t):00}";
            string lockNote = "";
            int left = KbOwnerOnly.SecondsLeft(b.Timestamp, now);
            if (left > 0) lockNote = $", only you{(KbConfig.OwnerOnlyParty || KbConfig.OwnerOnlyAllies ? " and your friends" : "")} can open it for {Math.Max(1, (left + 59) / 60)} more min";
            Tell(entityId, $"{++n}. {dist} m {Direction(me.position, pos)}, height {b.Position.y} (died {when}{lockNote})");
            if (n >= 10) { if (bags.Count > 10) Tell(entityId, $"...and {bags.Count - 10} older ones."); break; }
        }
    }
}

// For a while after a death, the backpack only opens for its owner (and party/allies if allowed).
// The game asks the server for a lock before opening any loot entity, so refusing it keeps the bag shut.
public static class KbOwnerOnly
{
    // Real seconds of owner-only time left, from the bag's world-time timestamp (game minutes).
    public static int SecondsLeft(uint timestamp, uint nowMinutes)
    {
        if (KbConfig.OwnerOnly <= 0) return 0;
        if (nowMinutes < timestamp) return KbConfig.OwnerOnly;
        // A game day lasts DayNightLength real minutes, so one game minute is that many real seconds / 24.
        int dayLength = Math.Max(1, GamePrefs.GetInt(EnumGamePrefs.DayNightLength));
        double realSecondsPerGameMinute = dayLength * 60.0 / 1440.0;
        double elapsed = (nowMinutes - timestamp) * realSecondsPerGameMinute;
        return (int)Math.Max(0, KbConfig.OwnerOnly - elapsed);
    }

    public static bool TryFind(int backpackEntityId, int ownerEntityId, out PersistentPlayerData owner, out uint timestamp)
    {
        timestamp = 0;
        owner = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(ownerEntityId);
        if (owner == null) return false;
        bool found = false;
        uint ts = 0;
        owner.ProcessBackpacks(b => { if (b.EntityID == backpackEntityId) { found = true; ts = b.Timestamp; } });
        timestamp = ts;
        return found;
    }

    public static bool Allowed(int lockingPlayerId, int ownerEntityId, PersistentPlayerData owner)
    {
        if (lockingPlayerId == ownerEntityId) return true;
        var world = GameManager.Instance.World;
        if (KbConfig.OwnerOnlyParty)
        {
            var locker = world.GetEntity(lockingPlayerId) as EntityPlayer;
            if (locker?.Party != null && locker.Party.ContainsMember(ownerEntityId)) return true;
        }
        if (KbConfig.OwnerOnlyAllies)
        {
            var lockerData = GameManager.Instance.persistentPlayers.GetPlayerDataFromEntityID(lockingPlayerId);
            if (lockerData != null && owner.IsAlly(lockerData)) return true;
        }
        return false;
    }
}

[HarmonyLib.HarmonyPatch(typeof(Entity), nameof(Entity.OnLockRequestServer))]
public static class KbOwnerOnlyPatch
{
    static void Postfix(Entity __instance, int _lockingPlayerID, ref bool __result)
    {
        try
        {
            if (!__result || KbConfig.OwnerOnly <= 0 || !(__instance is EntityBackpack bp) || bp.RefPlayerId == -1) return;
            if (_lockingPlayerID == bp.RefPlayerId) return;
            if (!KbOwnerOnly.TryFind(bp.entityId, bp.RefPlayerId, out var owner, out var ts)) return;
            int left = KbOwnerOnly.SecondsLeft(ts, GameUtils.WorldTimeToTotalMinutes(GameManager.Instance.World.worldTime));
            if (left <= 0 || KbOwnerOnly.Allowed(_lockingPlayerID, bp.RefPlayerId, owner)) return;
            __result = false;
            string name = owner.PlayerName?.DisplayName ?? "another player";
            KbChat.Tell(_lockingPlayerID, $"This is {name}'s backpack. Only they{(KbConfig.OwnerOnlyParty || KbConfig.OwnerOnlyAllies ? " and their friends" : "")} can open it for {Math.Max(1, (left + 59) / 60)} more min.");
        }
        catch (Exception e) { Log.Warning($"{AzraelKeepBackpacks.Tag} owner-only check: " + e.Message); }
    }
}
