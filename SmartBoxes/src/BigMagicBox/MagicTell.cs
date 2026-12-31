using System.Collections.Generic;

namespace AzraelSmartBoxes.BigMagicBox;

// Private messages to one player, English only. Chat goes straight to that client (never through the chat
// broadcast, so it isn't logged and chat bridges like Discord relays don't see it).
public static class MagicTell
{
    public const string Prefix = "[B48CFF]Big Magic Box:[-] ";

    public static void Player(int entityId, string text, string sound = null)
    {
        var mode = MagicConfig.Notify;
        if (mode == MagicNotify.Chat || mode == MagicNotify.Both) Chat(entityId, text);
        if (mode == MagicNotify.Tooltip || mode == MagicNotify.Both) Tooltip(entityId, text, sound);
    }

    // Always chat, whatever NotifyMode says: for /bmb replies.
    public static void Chat(int entityId, string text)
    {
        var gm = GameManager.Instance;
        var world = gm != null ? gm.World : null;
        if (world == null) return;
        string msg = Prefix + text;
        if (!GameManager.IsDedicatedServer && world.GetPrimaryPlayerId() == entityId)
        {
            gm.ChatMessageClient(EChatType.Whisper, -1, msg, new List<int> { entityId }, EMessageSender.Server,
                GeneratedTextManager.BbCodeSupportMode.Supported);
            return;
        }
        var client = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(entityId);
        client?.SendPackage(NetPackageManager.GetPackage<NetPackageChat>().Setup(EChatType.Whisper, -1, msg, null,
            EMessageSender.Server, GeneratedTextManager.BbCodeSupportMode.Supported));
    }

    static void Tooltip(int entityId, string text, string sound)
    {
        var world = GameManager.Instance.World;
        if (!GameManager.IsDedicatedServer && world.GetPrimaryPlayerId() == entityId)
        {
            GameManager.ShowTooltip(world.GetPrimaryPlayer(), text, string.Empty, sound);
            return;
        }
        var client = SingletonMonoBehaviour<ConnectionManager>.Instance.Clients.ForEntityId(entityId);
        client?.SendPackage(NetPackageManager.GetPackage<NetPackageShowToolbeltMessage>().Setup(text, sound ?? string.Empty));
    }
}
