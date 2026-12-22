// #Cythisiax Added - points Wizden's content CVars at the fork's own prototypes.
// Einstein Engines let the fork redefine Wizden ids (LobbyMusic, RoundEnd, DefaultRuleset, NewPlayer).
// Wizden forbids duplicate ids, so the fork's versions are renamed (Tools/f14port/dedupe.py) and selected here.
// OverrideDefault only changes the default: a value set in server_config.toml or by an admin still wins.
using Content.Shared.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Shared._ft14.CCVar;

public sealed partial class FT14ConfigDefaultsSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private INetManager _net = default!;

    public override void Initialize()
    {
        base.Initialize();

        // OverrideDefault fires the change callbacks, so systems that already read the CVar pick up the new default.
        _cfg.OverrideDefault(CCVars.LobbyMusicCollection, "N14LobbyMusic");
        _cfg.OverrideDefault(CCVars.RulesFile, "N14Ruleset");
        _cfg.OverrideDefault(CCVars.DefaultGuide, "N14NewPlayer");
        // #Cythisiax Added - fork: the wiki is the game's guide (guidebook key and buttons open it)
        _cfg.OverrideDefault(CCVars.InfoLinksWiki, "https://wiki.fallout14.com/Main_Page");

        // The fork's round mode (_ft14/GameRules/fallout14.yml) instead of Wizden's secret station modes.
        _cfg.OverrideDefault(CCVars.GameLobbyDefaultPreset, "Fallout14");
        _cfg.OverrideDefault(CCVars.GameLobbyFallbackPreset, "Fallout14");
        // New characters start with the F14 overflow job; Wizden's default (Passenger) is on no F14 station, so a new
        // player had no usable job and joined as an observer.
        _cfg.OverrideDefault(CCVars.NewCharacterJobs, "Wastelander");

        // #Cythisiax Added - world rules matched to the live fork (Einstein Engines).
        // The fork's camera could not be rotated (rotate keybinds were unbound): old false (rotatable) -> locked.
        _cfg.OverrideDefault(CCVars.CameraRotationLocked, true);

        // #Cythisiax Added - live had no contraband labels; Wizden would tag F14 guns/armour via inherited Contraband components
        _cfg.OverrideDefault(CCVars.ContrabandExamine, false);

        // #Cythisiax Added - no random tips in chat. The connecting screen's tips are off in CCVars.Tips.cs, it opens before this runs.
        _cfg.OverrideDefault(CCVars.TipsEnabled, false);

        // SERVERONLY CVars: the client never registers them.
        if (_net.IsServer)
        {
            // #Cythisiax Fixed - audit: a server without game.map set got Wizden's DefaultMapPool
            _cfg.OverrideDefault(CCVars.GameMapPool, "FT14MapPool");
            _cfg.OverrideDefault(CCVars.RoundEndSoundCollection, "N14RoundEnd");
            // #Cythisiax Added - fork default events.enabled was false (no random station events); Wizden's is true.
            _cfg.OverrideDefault(CCVars.EventsEnabled, false);
            // #Cythisiax Added - the fork had no automatic AFK popup/kick (Wizden afk.automatic_checks defaults true).
            _cfg.OverrideDefault(CCVars.AfkAutomaticChecks, false);
            // #Cythisiax Added - 4 hour rounds, 1 hour more per extension, as on live (Wizden: 90 and 45 minutes).
            _cfg.OverrideDefault(CCVars.EmergencyShuttleAutoCallTime, 240);
            _cfg.OverrideDefault(CCVars.EmergencyShuttleAutoCallExtensionTime, 60);
            // #Cythisiax Added - there is no shuttle: when the storm's countdown runs out the round ends.
            _cfg.OverrideDefault(CCVars.EmergencyShuttleEnabled, false);
            // #Cythisiax Added - live's player cap, Wizden stops letting players in at 30.
            _cfg.OverrideDefault(CCVars.SoftMaxPlayers, 120);
            // #Cythisiax Added - as on live, players cannot call restart, game mode or kick votes. The extend vote is separate.
            _cfg.OverrideDefault(CCVars.VoteRestartEnabled, false);
            _cfg.OverrideDefault(CCVars.VotePresetEnabled, false);
            _cfg.OverrideDefault(CCVars.VotekickEnabled, false);
        }
    }
}
