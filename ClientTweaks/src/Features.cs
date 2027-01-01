using AzraelShared;

namespace AzraelClientTweaks;

// Azrael Client Tweaks: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
// Each part keeps its own settings files in a folder named after it.
public class AzraelClientTweaksMod : IModApi
{
    public const string Tag = "[ClientTweaks]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "DragSpread", "NoFog", "Speedometer", "BiomeCough" }, Tag, "azrael.azraelclienttweaks.off");
        Features.Run("DragSpread", typeof(AzraelClientTweaks.DragSpread.AzraelDragSpread), p => new AzraelClientTweaks.DragSpread.AzraelDragSpread().InitMod(p));
        Features.Run("NoFog", typeof(AzraelClientTweaks.NoFog.AzraelNoFogMod), p => new AzraelClientTweaks.NoFog.AzraelNoFogMod().InitMod(p));
        Features.Run("Speedometer", typeof(AzraelClientTweaks.Speedometer.AzraelSpeedometerMod), p => new AzraelClientTweaks.Speedometer.AzraelSpeedometerMod().InitMod(p));
        Features.Run("BiomeCough", typeof(AzraelClientTweaks.BiomeCough.AzraelBiomeCoughMod), p => new AzraelClientTweaks.BiomeCough.AzraelBiomeCoughMod().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }
}
