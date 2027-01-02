using AzraelShared;

namespace AzraelSpawnControl;

// Azrael Spawn Control: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
public class AzraelSpawnControlMod : IModApi
{
    public const string Tag = "[SpawnControl]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "RemoveAnyEntity", "SpawnTuner" }, Tag, "azrael.azraelspawncontrol.off");
        Features.Run("RemoveAnyEntity", typeof(AzraelSpawnControl.RemoveAnyEntity.AzraelRemoveAnyEntityMod), p => new AzraelSpawnControl.RemoveAnyEntity.AzraelRemoveAnyEntityMod().InitMod(p));
        Features.Run("SpawnTuner", typeof(AzraelSpawnControl.SpawnTuner.AzraelSpawnTunerMod), p => new AzraelSpawnControl.SpawnTuner.AzraelSpawnTunerMod().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }
}
