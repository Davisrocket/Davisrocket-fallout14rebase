// #Cythisiax Added - ported from fork Content.Server/Medical/CPR/CPRTrainingComponent.cs
using Content.Shared.Damage;
using Robust.Shared.Audio;

namespace Content.Server._ft14.Medical.CPR;

[RegisterComponent]
public sealed partial class CPRTrainingComponent : Component
{
    [DataField]
    public SoundSpecifier CPRSound = new SoundPathSpecifier("/Audio/_ft14/Effects/CPR.ogg"); // #Cythisiax Edited - sound lives under the unified _ft14 audio folder

    [DataField]
    public TimeSpan DoAfterDuration = TimeSpan.FromSeconds(3);

    [DataField] public DamageSpecifier CPRHealing = new()
    {
        DamageDict =
        {
            ["Asphyxiation"] = -6
        }
    };

    [DataField] public float CrackRibsModifier = 1f;

    [DataField] public float ResuscitationChance = 0.1f;

    [DataField] public float RotReductionMultiplier;

    public EntityUid? CPRPlayingStream;
}
