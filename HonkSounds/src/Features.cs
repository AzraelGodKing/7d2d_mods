using AzraelShared;

namespace AzraelHonkSounds;

// Azrael Honk Sounds: one mod made of several parts. features.txt (next to ModInfo.xml) turns each part on or off.
public class AzraelHonkSoundsMod : IModApi
{
    public const string Tag = "[HonkSounds]";

    public void InitMod(Mod _modInstance)
    {
        Features.Load(_modInstance.Path, new[] { "K9DeathSound" }, Tag);
        Features.Run("K9DeathSound", p => new AzraelHonkSounds.K9DeathSound.AzraelK9DeathSoundMod().InitMod(p));
        Log.Out(Tag + " Loaded. " + Features.Summary());
    }
}
