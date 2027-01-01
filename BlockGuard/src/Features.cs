using AzraelShared;

namespace AzraelBlockGuard;

// Azrael Block Guard: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
// Each part keeps its own settings files in a folder named after it.
public class AzraelBlockGuardMod : IModApi
{
    public const string Tag = "[BlockGuard]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "TurretClaimGuard", "GyroSafe" }, Tag, "azrael.azraelblockguard.off");
        Features.Run("TurretClaimGuard", typeof(AzraelBlockGuard.TurretClaimGuard.AzraelTurretClaimGuard), p => new AzraelBlockGuard.TurretClaimGuard.AzraelTurretClaimGuard().InitMod(p));
        Features.Run("GyroSafe", typeof(AzraelBlockGuard.GyroSafe.AzraelGyroSafeMod), p => new AzraelBlockGuard.GyroSafe.AzraelGyroSafeMod().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }
}
