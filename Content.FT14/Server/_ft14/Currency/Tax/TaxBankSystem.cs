// #Cythisiax Added - Holds the tax banks. One for the whole wasteland and one for each faction.
// Saved to a json file so no database change is needed.
using System.IO;
using System.Linq;
using System.Text.Json;
using Content.Shared._ft14.Currency.Components;
using Content.Shared._ft14.FactionTerminal;
using Content.Shared.NPC.Systems;
using Robust.Shared.ContentPack;
using Robust.Shared.Timing;

namespace Content.Server._ft14.Currency.Tax;

public sealed partial class TaxBankSystem : EntitySystem
{
    [Dependency] private NpcFactionSystem _npcFaction = default!;
    [Dependency] private IResourceManager _resourceManager = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const string WastelandId = "Wasteland";
    private const string FileName = "tax_banks.json";
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(30);

    // Order matters, the first match wins.
    private static readonly string[] FactionIds =
    {
        "NCR", "CaesarLegion", "BrotherhoodOfSteel", "Tribal", "Vault",
        "Enclave", "Eighties", "Rangers", "GreatKhans",
    };

    private static readonly Dictionary<string, string> FactionNames = new()
    {
        ["NCR"] = "NCR",
        ["CaesarLegion"] = "Legio Vera",
        ["BrotherhoodOfSteel"] = "509th Brotherhood of Steel",
        ["Tribal"] = "Tribals",
        ["Vault"] = "Vault-Tec",
        ["Enclave"] = "Enclave",
        ["Eighties"] = "The Eighties",
        ["Rangers"] = "NCR Rangers",
        ["GreatKhans"] = "Great Khans",
    };

    private const string WastelandName = "Wasteland Tax";

    private ISawmill _log = default!;
    private readonly Dictionary<string, BankData> _banks = new();
    private bool _dirty;
    private TimeSpan _nextSave;

    public override void Initialize()
    {
        base.Initialize();
        _log = Logger.GetSawmill("tax_bank");

        _banks[WastelandId] = new BankData();
        foreach (var id in FactionIds)
            _banks[id] = new BankData();

        Load();
        _nextSave = _timing.RealTime + SaveInterval;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        if (_dirty)
            Save();
    }

    public override void Update(float frameTime)
    {
        if (!_dirty || _timing.RealTime < _nextSave)
            return;

        Save();
    }

    /// <summary>
    /// Splits a tax. Factioned payers send half (rounded down) to the wasteland and the rest to their faction.
    /// </summary>
    public void CollectTax(EntityUid payer, CurrencyType type, int amount)
    {
        if (amount <= 0)
            return;

        if (TryGetFaction(payer, out var factionId))
        {
            var wasteland = amount / 2;
            AddToBank(WastelandId, type, wasteland);
            AddToBank(factionId, type, amount - wasteland);
        }
        else
        {
            AddToBank(WastelandId, type, amount);
        }

        _dirty = true;
    }

    public bool TryGetFaction(EntityUid player, out string factionId)
    {
        foreach (var faction in FactionIds)
        {
            if (_npcFaction.IsMember(player, faction))
            {
                factionId = faction;
                return true;
            }
        }

        factionId = string.Empty;
        return false;
    }

    public string GetFactionName(string factionId)
    {
        return FactionNames.TryGetValue(factionId, out var name) ? name : factionId;
    }

    public long GetWastelandTotalCaps()
    {
        return GetBank(WastelandId).TotalTenths / 10;
    }

    public long GetFactionTotalCaps(string factionId)
    {
        return _banks.TryGetValue(factionId, out var bank) ? bank.TotalTenths / 10 : 0;
    }

    public IEnumerable<(string Id, string Name, long TotalCaps, IReadOnlyDictionary<CurrencyType, long> Balance)> GetAllBanks()
    {
        yield return (WastelandId, WastelandName, GetWastelandTotalCaps(), GetBank(WastelandId).Balance);

        foreach (var id in FactionIds)
        {
            yield return (id, GetFactionName(id), GetFactionTotalCaps(id), GetBank(id).Balance);
        }
    }

    private void AddToBank(string id, CurrencyType type, int amount)
    {
        if (amount <= 0)
            return;

        var bank = GetBank(id);
        bank.Balance.TryGetValue(type, out var current);
        bank.Balance[type] = current + amount;
        bank.TotalTenths += (long) amount * AtmRates.CapTenthsPerUnit(type);
    }

    // #Cythisiax Fixed - makes the bank if it's missing instead of crashing, a test hit a missing Wasteland bank
    private BankData GetBank(string id)
    {
        if (!_banks.TryGetValue(id, out var bank))
        {
            bank = new BankData();
            _banks[id] = bank;
        }

        return bank;
    }

    private string GetPath()
    {
        return Path.Combine(_resourceManager.UserData.RootDir ?? ".", FileName);
    }

    private void Load()
    {
        var path = GetPath();
        if (!File.Exists(path))
            return;

        try
        {
            var json = File.ReadAllText(path);
            var data = JsonSerializer.Deserialize<Dictionary<string, SavedBank>>(json);
            if (data == null)
                return;

            foreach (var (id, saved) in data)
            {
                if (!_banks.TryGetValue(id, out var bank))
                    continue;

                bank.TotalTenths = saved.TotalTenths;
                foreach (var (typeName, value) in saved.Balance)
                {
                    if (Enum.TryParse<CurrencyType>(typeName, out var type))
                        bank.Balance[type] = value;
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Couldn't read {FileName}, starting from zero. {ex}");
            foreach (var bank in _banks.Values)
            {
                bank.TotalTenths = 0;
                bank.Balance.Clear();
            }
        }
    }

    private void Save()
    {
        _dirty = false;
        _nextSave = _timing.RealTime + SaveInterval;

        try
        {
            var data = _banks.ToDictionary(
                x => x.Key,
                x => new SavedBank
                {
                    TotalTenths = x.Value.TotalTenths,
                    Balance = x.Value.Balance.ToDictionary(b => b.Key.ToString(), b => b.Value),
                });

            var path = GetPath();
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(data, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, path, true);
        }
        catch (Exception ex)
        {
            _dirty = true;
            _log.Error($"Couldn't save {FileName}. {ex}");
        }
    }

    private sealed partial class BankData
    {
        public long TotalTenths;
        public readonly Dictionary<CurrencyType, long> Balance = new();
    }

    private sealed partial class SavedBank
    {
        public long TotalTenths { get; set; }
        public Dictionary<string, long> Balance { get; set; } = new();
    }
}
