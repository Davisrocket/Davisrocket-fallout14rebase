// #Cythisiax Added - ported from fork Content.Client/_Misfits/Holotape (client-only mini-game, no server state)
using System;
namespace Content.Client._ft14.Holotape;
/// <summary>Common window integration for transient, client-only holotape games.</summary>
public interface IHolotapeGame
{
    event Action? OnQuit;
    event Action<string>? OnStatus;
    void Restart();
}
