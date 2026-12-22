// #Cythisiax Added - keeps count of the hunts a hunter has won
namespace Content.Server._ft14.TribalHunt;

[RegisterComponent]
public sealed partial class TribalHuntStandingComponent : Component
{
    [DataField]
    public int Hunts;

    [DataField]
    public int LegendaryHunts;
}
