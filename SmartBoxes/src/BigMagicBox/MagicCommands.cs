using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine.Scripting;

namespace AzraelSmartBoxes.BigMagicBox;

// Chat:    /bmb                 how it works and your current range
//          /bmb range 15        your own range for every box you close (capped at the server's MaxRange)
//          /bmb range off       back to the default
// Console: bmb | bmb reload     (admins) show or re-read settings.txt
public static class MagicCommands
{
    public static ModEvents.EModEventResult OnChat(ref ModEvents.SChatMessageData data)
    {
        try
        {
            if (data.SenderEntityId >= 0 && Handle(data.SenderEntityId, data.Message))
                return ModEvents.EModEventResult.StopHandlersAndVanilla;
        }
        catch (Exception e) { Log.Warning(AzraelBigMagicBox.Tag + " chat command: " + e.Message); }
        return ModEvents.EModEventResult.Continue;
    }

    static bool Handle(int entityId, string message)
    {
        if (string.IsNullOrEmpty(message)) return false;
        string[] words = message.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return false;
        string cmd = words[0].ToLowerInvariant();
        if (cmd != "/bmb" && cmd != "/magicbox") return false;
        if (!AzraelBigMagicBox.IsServer) return false;

        var ppd = GameManager.Instance.persistentPlayers?.GetPlayerDataFromEntityID(entityId);
        if (ppd == null) return true;

        if (words.Length >= 2 && words[1].Equals("range", StringComparison.OrdinalIgnoreCase))
        {
            if (!MagicConfig.PlayerRange)
            {
                MagicTell.Chat(entityId, "The server picks the range here: " + MagicConfig.DefaultRange + " m.");
                return true;
            }
            if (words.Length < 3)
            {
                MagicTell.Chat(entityId, RangeLine(ppd) + " Use /bmb range <metres> or /bmb range off.");
                return true;
            }
            string arg = words[2].ToLowerInvariant().TrimEnd('m');
            if (arg == "off" || arg == "default" || arg == "reset" || arg == "0")
            {
                MagicRanges.SetPlayerRange(ppd, 0);
                MagicTell.Chat(entityId, "Your range is back to the default. " + RangeLine(ppd));
                return true;
            }
            if (!int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int m) || m < 1)
            {
                MagicTell.Chat(entityId, "Give the range in metres, for example /bmb range 15.");
                return true;
            }
            string capped = m > MagicConfig.MaxRange ? " (the server max is " + MagicConfig.MaxRange + " m, so that is what you get)" : "";
            MagicRanges.SetPlayerRange(ppd, Math.Min(m, MagicConfig.MaxRange));
            MagicTell.Chat(entityId, "Your boxes now reach " + Math.Min(m, MagicConfig.MaxRange) + " m" + capped
                + ". A box with Range on its label still uses its label.");
            return true;
        }

        MagicTell.Chat(entityId, "Drop loot in me and close me: each item goes to the nearby crate that already holds it. "
            + RangeLine(ppd)
            + (MagicConfig.PlayerRange ? " Set it with /bmb range <metres>, or write Range 15 on one box's label." : "")
            + " Label a crate NoSort to keep me out of it.");
        return true;
    }

    static string RangeLine(PersistentPlayerData ppd)
    {
        int own = MagicConfig.PlayerRange ? MagicRanges.GetPlayerRange(ppd) : 0;
        return own > 0
            ? "Your range: " + Math.Min(own, MagicConfig.MaxRange) + " m (server max " + MagicConfig.MaxRange + " m)."
            : "Your range: the default, " + MagicConfig.DefaultRange + " m (server max " + MagicConfig.MaxRange + " m).";
    }
}

[Preserve]
public class ConsoleCmdBigMagicBox : ConsoleCmdAbstract
{
    public override int DefaultPermissionLevel => 0;
    public override string[] getCommands() => new[] { "bmb", "bigmagicbox" };
    public override string getDescription() => "Big Magic Box: show or reload the settings";
    public override string getHelp() =>
        "bmb          - show how Big Magic Box is set up\n" +
        "bmb reload   - re-read settings.txt (takes effect on the next close)\n" +
        "Players use /bmb and /bmb range <metres> in chat.";

    public override void Execute(List<string> _params, CommandSenderInfo _senderInfo)
    {
        var con = SingletonMonoBehaviour<SdtdConsole>.Instance;
        if (_params.Count > 0 && _params[0].Equals("reload", StringComparison.OrdinalIgnoreCase))
        {
            MagicConfig.Load();
            MagicBlocks.Build();
            con.Output(AzraelBigMagicBox.Tag + " Reloaded. " + MagicConfig.Describe());
            return;
        }
        con.Output(AzraelBigMagicBox.Tag + " " + AzraelBigMagicBox.Version + ". " + MagicConfig.Describe());
        con.Output(AzraelBigMagicBox.Tag + " Boxes: " + MagicBlocks.Describe() + ". Sorting right now: " + MagicSorter.ActiveRuns + ".");
    }
}
