// #Misfits Add - Server system for faction ATM / bank terminals.
//
// PERSISTENT PLACEMENT — admin places once, respawns every round automatically.
//
// Admin workflow:
//   1. Open Entity Spawn Panel → type ID → click to place on floor
//   2. Position saved to database immediately
//   3. Every round start re-spawns all recorded terminals at their saved tile
//   4. To remove: admin deletes the entity in-game → record purged from database
//
// Prototype IDs:
//   MisfitsATMNCR | MisfitsATMLegion | MisfitsATMBoS | MisfitsATMVault | MisfitsATMTown | MisfitsATMWasteland
using System.IO;
using System.Linq;
using System.Text.Json;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server.Database;
using Content.Server._ft14.Currency.Systems; // #Cythisiax Added - wallet system
using Content.Server._ft14.Currency.Tax; // #Cythisiax Added - tax bank
using Content.Shared._ft14.Currency;
using Content.Shared._ft14.Currency.Components;
using Content.Shared._ft14.FactionTerminal.Components;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared._ft14.FactionTerminal; // #Cythisiax Added - ATM window contract
using Content.Shared.Popups; // #Cythisiax Added - receiver popup
using Content.Shared.Verbs;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.ContentPack;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Placement; // #Cythisiax Added - admin placement events
using Robust.Shared.Player;

namespace Content.Server._ft14.FactionTerminal;

public sealed partial class FactionBankTerminalSystem : EntitySystem
{
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private IPlayerManager _playerManager = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private EntityLookupSystem _lookup = default!; // #Cythisiax Added - respawn dedup
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IResourceManager _resourceManager = default!;

    // #Cythisiax Added - systems the ATM window needs
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private PersistentCurrencySystem _currency = default!;
    [Dependency] private TaxBankSystem _taxBank = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    // #Cythisiax Added - biggest amount the ATM will touch in one go
    private const int MaxAtmAmount = 1_000_000;

    private ISawmill _log = default!;

    // All recorded placements keyed by "MapName:TileX:TileY".
    private readonly Dictionary<string, AtmPlacement> _placements = new();

    // Per-round dedup: prevents double-spawning if multiple grids fire for the same map.
    private readonly HashSet<string> _spawnedThisRound = new();

    public override void Initialize()
    {
        base.Initialize();

        _log = Logger.GetSawmill("faction_atm");

        // Interaction
        SubscribeLocalEvent<FactionBankTerminalComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
        // #Cythisiax Removed - ActivatableUI opens the window now, so no own activate handler
        // #Cythisiax Added - ATM window events
        Subs.BuiEvents<FactionBankTerminalComponent>(AtmUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnUiOpened);
            subs.Event<AtmRefreshMessage>(OnRefresh);
            subs.Event<AtmDepositHeldMessage>(OnDeposit);
            subs.Event<AtmWithdrawMessage>(OnWithdraw);
            subs.Event<AtmTransferMessage>(OnTransfer);
            subs.Event<AtmExchangeMessage>(OnExchange);
        });

        // #Cythisiax Edited - record / purge placements only on the admin placement manager's create / erase events
        SubscribeLocalEvent<PlacementEntityEvent>(OnPlacementEntityEvent);

        // Re-spawn saved terminals when the map grid initialises each round.
        SubscribeLocalEvent<MapGridComponent, MapInitEvent>(OnGridMapInit);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        LoadPlacementsAsync();
        MigrateJsonToDatabase();
    }

    // ── Placement recording ───────────────────────────────────────────────────

    // #Cythisiax Fixed - economy audit 7: placements are recorded only for ATMs an admin places at runtime and purged
    // only when an admin erases one, like MisfitsPersistentSpawnSystem. Map-file ATMs are never recorded (they would be
    // respawned on top of themselves), and a destroyed ATM or a server shutdown no longer wipes the record.
    private void OnPlacementEntityEvent(PlacementEntityEvent args)
    {
        foreach (var change in args.Entities)
        {
            if (!TryComp<FactionBankTerminalComponent>(change.Entity, out var comp))
                continue;

            if (args.PlacementEventAction == PlacementEventAction.Create)
                RecordPlacement((change.Entity, comp));
            else
                RemovePlacement((change.Entity, comp));
        }
    }

    private bool TryBuildPlacementKey(EntityUid uid, out string key, out string mapName, out int ix, out int iy)
    {
        key = string.Empty;
        mapName = string.Empty;
        ix = 0;
        iy = 0;

        var coords = Transform(uid).Coordinates;
        var gridUid = coords.GetGridUid(EntityManager);
        if (gridUid == null || !TryComp<MapGridComponent>(gridUid.Value, out var grid))
            return false;

        var tile = _maps.GetTileRef(gridUid.Value, grid, coords);
        ix = tile.GridIndices.X;
        iy = tile.GridIndices.Y;

        var mapUid = Transform(gridUid.Value).MapUid;
        mapName = mapUid != null && TryComp(mapUid.Value, out MetaDataComponent? meta)
            ? meta.EntityName
            : "Unknown";

        key = BuildKey(mapName, ix, iy);
        return true;
    }

    private void RecordPlacement(Entity<FactionBankTerminalComponent> ent)
    {
        if (!TryBuildPlacementKey(ent, out var key, out var mapName, out var ix, out var iy))
            return;

        // Store key on component so erase can look it up without hitting the transform.
        ent.Comp.PlacementKey = key; // #Cythisiax Fixed - no Dirty: the component is not networked (debug assert)

        if (_placements.ContainsKey(key))
            return; // already saved (e.g. same tile re-used)

        var protoId = MetaData(ent).EntityPrototype?.ID ?? string.Empty;
        if (string.IsNullOrEmpty(protoId))
            return;

        _placements[key] = new AtmPlacement
        {
            PlacementKey = key,
            PrototypeId = protoId,
            MapName = mapName,
            TileX = ix,
            TileY = iy,
        };

        _db.UpsertAtmPlacementAsync(_placements[key]);
        _log.Debug($"Recorded ATM '{protoId}' at {key}");
    }

    private void RemovePlacement(Entity<FactionBankTerminalComponent> ent)
    {
        var key = ent.Comp.PlacementKey;
        if (string.IsNullOrEmpty(key) && !TryBuildPlacementKey(ent, out key, out _, out _, out _))
            return;

        if (_placements.Remove(key))
        {
            _db.RemoveAtmPlacementAsync(key);
            _log.Debug($"Removed ATM placement at {key}");
        }
    }

    // ── Round-start re-spawn ──────────────────────────────────────────────────

    private void OnGridMapInit(Entity<MapGridComponent> grid, ref MapInitEvent args)
    {
        var mapUid = Transform(grid).MapUid;
        if (mapUid == null || !TryComp(mapUid.Value, out MetaDataComponent? meta))
            return;

        var mapName = meta.EntityName;

        foreach (var record in _placements.Values)
        {
            if (record.MapName != mapName)
                continue;

            var key = BuildKey(mapName, record.TileX, record.TileY);

            // Dedup: only spawn each placement once even if multiple grids init.
            if (!_spawnedThisRound.Add(key))
                continue;

            var tileLocal = _maps.GridTileToLocal(grid, grid.Comp,
                new Vector2i(record.TileX, record.TileY));

            // #Cythisiax Added - old rows may hold an ATM that the map file already places on that tile
            // (earlier versions recorded those): do not stack a second one on top.
            var alreadyThere = false;
            foreach (var other in _lookup.GetEntitiesInRange<FactionBankTerminalComponent>(tileLocal, 0.4f))
            {
                if (MetaData(other).EntityPrototype?.ID == record.PrototypeId)
                {
                    other.Comp.PlacementKey = key;
                    alreadyThere = true;
                    break;
                }
            }

            if (alreadyThere)
                continue;

            // #Misfits Fix - capture UID and stamp PlacementKey so an admin erase can find the record.
            var spawnedUid = Spawn(record.PrototypeId, tileLocal);
            if (TryComp<FactionBankTerminalComponent>(spawnedUid, out var atmComp))
            {
                atmComp.PlacementKey = key; // #Cythisiax Fixed - no Dirty: the component is not networked
            }
            _log.Debug($"Respawned ATM '{record.PrototypeId}' at {key}");
        }
    }

    private void OnRoundRestart(RoundRestartCleanupEvent _)
    {
        _spawnedThisRound.Clear();
    }

    // ── Interaction ───────────────────────────────────────────────────────────

    private void OnGetVerbs(Entity<FactionBankTerminalComponent> terminal,
        ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("faction-terminal-verb-access"),
            Priority = 10,
            // #Cythisiax Changed - opens the proper ATM window now
            Act = () => _ui.OpenUi(terminal.Owner, AtmUiKey.Key, user),
        });
    }

    // ── ATM window ────────────────────────────────────────────────────────────

    private void OnUiOpened(Entity<FactionBankTerminalComponent> terminal, ref BoundUIOpenedEvent args)
    {
        var user = args.Actor;

        // Private greeting to the user only.
        if (TryComp<ActorComponent>(user, out var actor))
        {
            var greetingMsg = Loc.GetString("faction-terminal-greeting", ("faction", GetTerminalName(terminal.Comp)));
            _chatManager.ChatMessageToOne(ChatChannel.Local, greetingMsg, greetingMsg,
                EntityUid.Invalid, false, actor.PlayerSession.Channel);
        }

        // Bystander emote, nearby players see the user using the terminal.
        _chat.TrySendInGameICMessage(user,
            Loc.GetString("misfits-chat-terminal-use", ("terminal", Name(terminal))),
            InGameICChatType.Emote, ChatTransmitRange.Normal, ignoreActionBlocker: true);

        SendState(terminal, user, null, true);
    }

    private void OnRefresh(Entity<FactionBankTerminalComponent> terminal, ref AtmRefreshMessage args)
    {
        SendState(terminal, args.Actor, null, true);
    }

    private bool TryGetWallet(EntityUid user, out PersistentCurrencyComponent wallet)
    {
        if (TryComp(user, out PersistentCurrencyComponent? comp) && _currency.IsReady(comp))
        {
            wallet = comp;
            return true;
        }

        wallet = default!;
        return false;
    }

    private static bool BadAmount(int amount) => amount <= 0 || amount > MaxAtmAmount;

    private void OnDeposit(Entity<FactionBankTerminalComponent> terminal, ref AtmDepositHeldMessage args)
    {
        var user = args.Actor;
        if (!TryGetWallet(user, out var wallet))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-loading"), false);
            return;
        }

        if (!_currency.TryGetHeldCurrency(user, out var item, out var type, out var amount))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-nothing-held"), false);
            return;
        }

        if (BadAmount(amount))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-bad-amount"), false);
            return;
        }

        var fee = AtmRates.Fee(amount);
        var credit = amount - fee;
        // #Cythisiax Fixed - delete the cash at once, before crediting, so a second deposit message in the same tick can't spend it again
        Del(item);
        _currency.SetBalance(wallet, type, _currency.GetBalance(wallet, type) + credit);
        _taxBank.CollectTax(user, type, fee);
        _currency.Commit(user, wallet);

        SendState(terminal, user,
            Loc.GetString("faction-atm-deposited", ("amount", credit), ("currency", _currency.GetDisplayName(type)), ("fee", fee)),
            true);
    }

    private void OnWithdraw(Entity<FactionBankTerminalComponent> terminal, ref AtmWithdrawMessage args)
    {
        var user = args.Actor;
        if (!TryGetWallet(user, out var wallet))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-loading"), false);
            return;
        }

        if (BadAmount(args.Amount))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-bad-amount"), false);
            return;
        }

        var type = args.Currency;
        var fee = AtmRates.Fee(args.Amount);
        var balance = _currency.GetBalance(wallet, type);
        if (balance < args.Amount + fee)
        {
            SendState(terminal, user, Loc.GetString("faction-atm-not-enough", ("fee", fee)), false);
            return;
        }

        // Spawn first so a failed spawn costs the player nothing and the tax is never taken.
        if (!_currency.TrySpawnCurrency(user, type, args.Amount))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-cant-spawn"), false);
            return;
        }

        _currency.SetBalance(wallet, type, balance - args.Amount - fee);
        _taxBank.CollectTax(user, type, fee);
        _currency.Commit(user, wallet);

        SendState(terminal, user,
            Loc.GetString("faction-atm-withdrew", ("amount", args.Amount), ("currency", _currency.GetDisplayName(type)), ("fee", fee)),
            true);
    }

    private void OnTransfer(Entity<FactionBankTerminalComponent> terminal, ref AtmTransferMessage args)
    {
        var user = args.Actor;
        if (!TryGetWallet(user, out var wallet))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-loading"), false);
            return;
        }

        if (BadAmount(args.Amount))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-bad-amount"), false);
            return;
        }

        // #Cythisiax Fixed - copied out first, the list check below can't read args directly
        var targetNet = args.Target;
        var target = GetEntity(targetNet);
        if (target == user
            || !target.IsValid()
            || !BuildTransferTargets(user).Any(t => t.Entity == targetNet)
            || !TryGetWallet(target, out var targetWallet))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-bad-target"), false);
            return;
        }

        var caps = _currency.GetBalance(wallet, CurrencyType.Bottlecaps);
        if (caps < args.Amount)
        {
            SendState(terminal, user, Loc.GetString("faction-atm-not-enough-nofee"), false);
            return;
        }

        _currency.SetBalance(wallet, CurrencyType.Bottlecaps, caps - args.Amount);
        _currency.SetBalance(targetWallet, CurrencyType.Bottlecaps,
            _currency.GetBalance(targetWallet, CurrencyType.Bottlecaps) + args.Amount);
        _currency.Commit(user, wallet);
        _currency.Commit(target, targetWallet);

        var senderName = wallet.CharacterName ?? Name(user);
        var targetName = targetWallet.CharacterName ?? Name(target);
        _popup.PopupEntity(
            Loc.GetString("faction-atm-received", ("amount", args.Amount), ("name", senderName)),
            target, target);

        SendState(terminal, user,
            Loc.GetString("faction-atm-sent", ("amount", args.Amount), ("name", targetName)),
            true);
    }

    private void OnExchange(Entity<FactionBankTerminalComponent> terminal, ref AtmExchangeMessage args)
    {
        var user = args.Actor;
        if (!TryGetWallet(user, out var wallet))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-loading"), false);
            return;
        }

        if (BadAmount(args.Amount))
        {
            SendState(terminal, user, Loc.GetString("faction-atm-bad-amount"), false);
            return;
        }

        var from = args.From;
        var to = args.To;
        int take;
        int give;

        if (from == CurrencyType.Bottlecaps && AtmRates.CanBuyWithCaps(to))
        {
            (give, take) = AtmRates.BuyWithCaps(to, args.Amount);
        }
        else if (to == CurrencyType.Bottlecaps && AtmRates.CanSellForCaps(from))
        {
            (give, take) = AtmRates.SellForCaps(from, args.Amount);
        }
        else
        {
            SendState(terminal, user, Loc.GetString("faction-atm-cant-exchange"), false);
            return;
        }

        if (give <= 0 || take <= 0)
        {
            SendState(terminal, user, Loc.GetString("faction-atm-too-small"), false);
            return;
        }

        var have = _currency.GetBalance(wallet, from);
        if (have < take)
        {
            SendState(terminal, user, Loc.GetString("faction-atm-not-enough-nofee"), false);
            return;
        }

        _currency.SetBalance(wallet, from, have - take);
        _currency.SetBalance(wallet, to, _currency.GetBalance(wallet, to) + give);
        _currency.Commit(user, wallet);

        SendState(terminal, user,
            Loc.GetString("faction-atm-exchanged",
                ("taken", take), ("from", _currency.GetDisplayName(from)),
                ("given", give), ("to", _currency.GetDisplayName(to))),
            true);
    }

    // ── State building ────────────────────────────────────────────────────────

    private string GetTerminalName(FactionBankTerminalComponent comp)
    {
        return comp.Faction switch
        {
            BankFaction.NCR               => Loc.GetString("faction-terminal-ncr"),
            BankFaction.Legion            => Loc.GetString("faction-terminal-legion"),
            BankFaction.BrotherhoodOfSteel => Loc.GetString("faction-terminal-bos"),
            BankFaction.VaultDwellers     => Loc.GetString("faction-terminal-vault"),
            BankFaction.Townsfolk         => Loc.GetString("faction-terminal-town"),
            BankFaction.Wasteland         => Loc.GetString("faction-terminal-wasteland"), // #Misfits Add
            _                             => "Unknown",
        };
    }

    private List<AtmTransferTarget> BuildTransferTargets(EntityUid user)
    {
        var list = new List<AtmTransferTarget>();
        foreach (var session in _playerManager.Sessions)
        {
            if (session.AttachedEntity is not { } other || other == user)
                continue;

            if (!TryComp(other, out PersistentCurrencyComponent? otherWallet) || !_currency.IsReady(otherWallet))
                continue;

            list.Add(new AtmTransferTarget(GetNetEntity(other), otherWallet.CharacterName ?? Name(other)));
        }

        list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return list;
    }

    private void SendState(Entity<FactionBankTerminalComponent> terminal, EntityUid user, string? message, bool good)
    {
        var state = new AtmStateMessage
        {
            TerminalName = GetTerminalName(terminal.Comp),
            Message = message ?? string.Empty,
            MessageGood = good,
            WastelandTaxTotal = _taxBank.GetWastelandTotalCaps(),
        };

        // #Cythisiax Fixed - the account only loaded on spawn, so if that got missed the ATM said loading forever
        // now it tries to load it again, and says so plainly when the body has no account at all
        if (!TryComp(user, out PersistentCurrencyComponent? wallet))
        {
            state.NoAccount = true;
        }
        else if (!_currency.IsReady(wallet) && TryComp<ActorComponent>(user, out var userActor))
        {
            _currency.TryLoad(user, wallet, userActor.PlayerSession);
        }

        if (wallet != null && _currency.IsReady(wallet))
        {
            state.Ready = true;
            state.AccountName = wallet.CharacterName ?? string.Empty;
            state.Bottlecaps = _currency.GetBalance(wallet, CurrencyType.Bottlecaps);
            state.NcrDollars = _currency.GetBalance(wallet, CurrencyType.NCRDollars);
            state.LegionDenarii = _currency.GetBalance(wallet, CurrencyType.LegionDenarii);
            state.PrewarMoney = _currency.GetBalance(wallet, CurrencyType.PrewarMoney);

            if (_currency.TryGetHeldCurrency(user, out _, out var heldType, out var heldAmount))
                state.HeldCash = $"{heldAmount} {_currency.GetDisplayName(heldType)}";

            state.TransferTargets = BuildTransferTargets(user);
        }

        if (_taxBank.TryGetFaction(user, out var factionId))
        {
            state.FactionName = _taxBank.GetFactionName(factionId);
            state.FactionTaxTotal = _taxBank.GetFactionTotalCaps(factionId);
        }

        // #Cythisiax Changed - sent only to this player, a shared screen state would show their money to anyone else at the machine
        _ui.ServerSendUiMessage(terminal.Owner, AtmUiKey.Key, state, user);
    }

    // ── Database persistence ─────────────────────────────────────────────────────

    private static string BuildKey(string mapName, int x, int y) => $"{mapName}:{x}:{y}";

    private async void LoadPlacementsAsync()
    {
        try
        {
            var all = await _db.GetAllAtmPlacementsAsync();
            foreach (var placement in all)
                _placements[placement.PlacementKey] = placement;

            _log.Debug($"Loaded {_placements.Count} ATM placements from database.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to load ATM placements: {ex}");
        }
    }

    // ── One-time JSON → database migration ─────────────────────────────────────

    private async void MigrateJsonToDatabase()
    {
        var userDataPath = _resourceManager.UserData.RootDir ?? ".";
        var jsonPath = Path.Combine(userDataPath, "atm_placements.json");

        if (!File.Exists(jsonPath))
            return;

        try
        {
            var json = File.ReadAllText(jsonPath);
            var data = JsonSerializer.Deserialize<Dictionary<string, LegacyAtmPlacementRecord>>(json);

            if (data != null && data.Count > 0)
            {
                _log.Info($"Migrating {data.Count} ATM placement records from JSON to database...");

                foreach (var (key, record) in data)
                {
                    var dbPlacement = new AtmPlacement
                    {
                        PlacementKey = key,
                        PrototypeId = record.PrototypeId,
                        MapName = record.MapName,
                        TileX = record.TileX,
                        TileY = record.TileY,
                    };

                    await _db.UpsertAtmPlacementAsync(dbPlacement);
                    _placements[key] = dbPlacement;
                }
            }

            File.Move(jsonPath, jsonPath + ".migrated");
            _log.Info("ATM placement JSON migration complete.");
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to migrate atm_placements.json to database: {ex}");
        }
    }
}

// ── Legacy data model for one-time JSON migration ──────────────────────────────

internal sealed partial class LegacyAtmPlacementRecord
{
    public string PrototypeId { get; set; } = string.Empty;
    public string MapName { get; set; } = string.Empty;
    public int TileX { get; set; }
    public int TileY { get; set; }
}
