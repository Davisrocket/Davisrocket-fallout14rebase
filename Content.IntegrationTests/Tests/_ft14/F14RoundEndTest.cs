// #Cythisiax Added - a Fallout14 round lasts 4 hours and then just ends, an extension adds an hour, and a storm called
// early ends it without a shuttle.
#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.GameTicking;
using Content.Server.RoundEnd;
using Content.Shared.CCVar;
using Content.Shared.GameTicking;
using Robust.Shared.Configuration;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._ft14;

[TestFixture]
public sealed class F14RoundEndTest : GameTest
{
    public override PoolSettings PoolSettings => new()
    {
        Dirty = true,
        Destructive = true, // the extend vote it sets off would still be running for the next test on this server
        DummyTicker = false,
        Connected = true,
        InLobby = true,
    };

    [SidedDependency(Side.Server)] private ServerGameTicker _ticker = null!;
    [SidedDependency(Side.Server)] private RoundEndSystem _roundEnd = null!;

    private async Task StartF14Round()
    {
        await Server.WaitPost(() =>
        {
            _ticker.SetGamePreset("Fallout14");
            _ticker.StartRound(force: true);
        });
        await RunTicksSync(10);
        Assert.That(_ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
        Assert.That(_roundEnd.IsF14Round);
    }

    [Test]
    public async Task RoundEndsAfterFourHours()
    {
        var cfg = Server.ResolveDependency<IConfigurationManager>();
        var timing = Server.ResolveDependency<IGameTiming>();
        Assert.That(cfg.GetCVar(CCVars.EmergencyShuttleAutoCallTime), Is.EqualTo(240));
        Assert.That(cfg.GetCVar(CCVars.EmergencyShuttleAutoCallExtensionTime), Is.EqualTo(60));
        Assert.That(cfg.GetCVar(CCVars.SoftMaxPlayers), Is.EqualTo(120));
        Assert.That(cfg.GetCVar(CCVars.VoteRestartEnabled), Is.False);
        Assert.That(cfg.GetCVar(CCVars.VotePresetEnabled), Is.False);
        Assert.That(cfg.GetCVar(CCVars.VotekickEnabled), Is.False);

        await StartF14Round();

        // five minutes to go: still running, and no shuttle or storm is called on its own
        await Server.WaitPost(() => _roundEnd.AutoCallStartTime = timing.CurTime - TimeSpan.FromMinutes(235));
        await RunTicksSync(10);
        Assert.That(_ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));
        Assert.That(_roundEnd.ExpectedCountdownEnd, Is.Null);

        // an extension moves the end back an hour
        await Server.WaitPost(() =>
        {
            var before = _roundEnd.AutoCallStartTime;
            _roundEnd.ExtendRound();
            Assert.That(_roundEnd.AutoCallStartTime - before, Is.EqualTo(TimeSpan.FromHours(1)));
        });

        await Server.WaitPost(() => _roundEnd.AutoCallStartTime = timing.CurTime - TimeSpan.FromMinutes(240));
        await RunTicksSync(10);
        Assert.That(_ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
    }

    [Test]
    public async Task StormEndsTheRound()
    {
        await StartF14Round();

        await Server.WaitPost(() => _roundEnd.RequestRoundEnd(TimeSpan.FromSeconds(1), checkCooldown: false));
        Assert.That(_roundEnd.ExpectedCountdownEnd, Is.Not.Null);
        Assert.That(_ticker.RunLevel, Is.EqualTo(GameRunLevel.InRound));

        await Pair.RunSeconds(2);
        Assert.That(_ticker.RunLevel, Is.EqualTo(GameRunLevel.PostRound));
    }
}
