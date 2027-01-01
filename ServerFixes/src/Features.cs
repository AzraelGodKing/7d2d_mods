using AzraelShared;

namespace AzraelServerFixes;

// Azrael Server Fixes: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
// Each part keeps its own settings files in a folder named after it.
public class AzraelServerFixesMod : IModApi
{
    public const string Tag = "[ServerFixes]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "HonkDoorFix", "QuestDisconnectFix" }, Tag);
        Features.Run("HonkDoorFix", p => new AzraelServerFixes.HonkDoorFix.HonkDoorFixCodeMod().InitMod(p));
        Features.Run("QuestDisconnectFix", p => new AzraelServerFixes.QuestDisconnectFix.AzraelQuestDisconnectFix().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }
}
