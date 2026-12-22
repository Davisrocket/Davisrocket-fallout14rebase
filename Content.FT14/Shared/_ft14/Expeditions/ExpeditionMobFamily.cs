// #Cythisiax Added - ported from fork Content.Shared/_Misfits/Expeditions/UndergroundExpeditionTypes.cs
// Only the enum came across. The rest of that file belonged to the procedural expedition generator, which was dropped.
namespace Content.Shared._ft14.Expeditions;

/// <summary>
/// Broad encounter family used for population caps and family-specific bosses.
/// Read by the expedition boss system and by the material extractor.
/// </summary>
public enum ExpeditionMobFamily
{
    Wildlife,
    Mirelurk,
    Nightstalker,
    Radscorpion,
    Ant,
    Deathclaw,
    SuperMutant,
    Ghoul,
    Robot,
    Raider,
}
