using AzraelShared;

namespace AzraelSmartBoxes;

// Azrael Smart Boxes: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
public class AzraelSmartBoxesMod : IModApi
{
    public const string Tag = "[SmartBoxes]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "BigMagicBox", "ButcherBlock" }, Tag, "azrael.azraelsmartboxes.off");
        Features.Run("BigMagicBox", typeof(AzraelSmartBoxes.BigMagicBox.AzraelBigMagicBox), p => new AzraelSmartBoxes.BigMagicBox.AzraelBigMagicBox().InitMod(p));
        Features.Run("ButcherBlock", typeof(AzraelSmartBoxes.ButcherBlock.AzraelButcherBlock), p => new AzraelSmartBoxes.ButcherBlock.AzraelButcherBlock().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }
}
