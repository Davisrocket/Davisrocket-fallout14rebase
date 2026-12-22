// #Cythisiax Added - Everything the ATM screen and the server need to agree on.
// The screen data, the buttons the player can press, and the exchange rates.
using Content.Shared._ft14.Currency.Components;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.FactionTerminal;

/// <summary>
/// Which window on the ATM. There's only the one.
/// </summary>
[Serializable, NetSerializable]
public enum AtmUiKey : byte
{
    Key,
}

/// <summary>
/// Someone you can send caps to from the ATM.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmTransferTarget
{
    public NetEntity Entity;
    public string Name;

    public AtmTransferTarget(NetEntity entity, string name)
    {
        Entity = entity;
        Name = name;
    }
}

/// <summary>
/// Everything the ATM screen shows. The server sends a fresh copy after every button press.
/// It goes only to the one player using it, so nobody else at the machine sees their money.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmStateMessage : BoundUserInterfaceMessage
{
    /// <summary>Name of the bank on this machine, like NCR or Wasteland.</summary>
    public string TerminalName = string.Empty;

    /// <summary>The character the account belongs to.</summary>
    public string AccountName = string.Empty;

    /// <summary>False while the account is still loading, or if it failed to load. Nothing can be done until it's true.</summary>
    public bool Ready;

    // true when the body using the ATM has no bank account at all, like a ghost or an animal
    public bool NoAccount;

    public int Bottlecaps;
    public int NcrDollars;
    public int LegionDenarii;
    public int PrewarMoney;

    /// <summary>What the player is holding that can go in the cash slot, like "250 Bottlecaps". Empty if nothing.</summary>
    public string HeldCash = string.Empty;

    /// <summary>Every cap ever taxed into the Wasteland Tax bank, counted in caps.</summary>
    public long WastelandTaxTotal;

    /// <summary>The player's faction name, empty if they have none.</summary>
    public string FactionName = string.Empty;

    /// <summary>Every cap ever taxed into the player's faction bank, counted in caps.</summary>
    public long FactionTaxTotal;

    /// <summary>People online right now who can be sent caps.</summary>
    public List<AtmTransferTarget> TransferTargets = new();

    /// <summary>The last thing the machine said, like "Deposited 99 caps". Empty for none.</summary>
    public string Message = string.Empty;

    /// <summary>True if the last thing worked, false if it was an error.</summary>
    public bool MessageGood = true;
}

/// <summary>Put whatever cash is in your hand into the account.</summary>
[Serializable, NetSerializable]
public sealed class AtmDepositHeldMessage : BoundUserInterfaceMessage
{
}

/// <summary>Take cash out of the account.</summary>
[Serializable, NetSerializable]
public sealed class AtmWithdrawMessage : BoundUserInterfaceMessage
{
    public CurrencyType Currency;
    public int Amount;

    public AtmWithdrawMessage(CurrencyType currency, int amount)
    {
        Currency = currency;
        Amount = amount;
    }
}

/// <summary>Send caps from your account to someone else's.</summary>
[Serializable, NetSerializable]
public sealed class AtmTransferMessage : BoundUserInterfaceMessage
{
    public NetEntity Target;
    public int Amount;

    public AtmTransferMessage(NetEntity target, int amount)
    {
        Target = target;
        Amount = amount;
    }
}

/// <summary>
/// Swap money inside the account. One side is always caps.
/// Amount is how much of the From money to swap.
/// </summary>
[Serializable, NetSerializable]
public sealed class AtmExchangeMessage : BoundUserInterfaceMessage
{
    public CurrencyType From;
    public CurrencyType To;
    public int Amount;

    public AtmExchangeMessage(CurrencyType from, CurrencyType to, int amount)
    {
        From = from;
        To = to;
        Amount = amount;
    }
}

/// <summary>Ask for the screen to be sent again, like after picking something up.</summary>
[Serializable, NetSerializable]
public sealed class AtmRefreshMessage : BoundUserInterfaceMessage
{
}

/// <summary>
/// The ATM fee and exchange rates. Caps are the main money, everything else is priced in caps.
/// Kept here so the screen can show the same numbers the server uses.
/// </summary>
public static class AtmRates
{
    /// <summary>
    /// Fee on deposits and withdrawals, 1 percent rounded up. So 1 to 100 caps costs 1, 101 to 200 costs 2.
    /// </summary>
    public static int Fee(int amount)
    {
        return amount <= 0 ? 0 : (amount + 99) / 100;
    }

    /// <summary>
    /// What one of these is worth in tenths of a cap. Tenths so the half cap NCR dollar stays a whole number.
    /// 2 NCR dollars make a cap, a denarius is 4 caps, 10 pre-war notes make a cap.
    /// </summary>
    public static int CapTenthsPerUnit(CurrencyType type)
    {
        return type switch
        {
            CurrencyType.Bottlecaps => 10,
            CurrencyType.NCRDollars => 5,
            CurrencyType.LegionDenarii => 40,
            CurrencyType.PrewarMoney => 1,
            _ => 0,
        };
    }

    /// <summary>
    /// True if caps can be swapped into this. Pre-war notes can't be bought, only sold,
    /// otherwise caps could be turned into a pile of Vault requisition budget.
    /// </summary>
    public static bool CanBuyWithCaps(CurrencyType type)
    {
        return type is CurrencyType.NCRDollars or CurrencyType.LegionDenarii;
    }

    /// <summary>True if this can be swapped into caps.</summary>
    public static bool CanSellForCaps(CurrencyType type)
    {
        return type is CurrencyType.NCRDollars or CurrencyType.LegionDenarii or CurrencyType.PrewarMoney;
    }

    /// <summary>
    /// Selling some other money for caps. Gives back how many caps you get and how much of the
    /// other money actually gets used. Leftovers that don't make a whole cap stay in the account.
    /// </summary>
    public static (int Caps, int Used) SellForCaps(CurrencyType type, int amount)
    {
        var tenths = CapTenthsPerUnit(type);
        if (amount <= 0 || tenths <= 0)
            return (0, 0);

        var caps = (int) ((long) amount * tenths / 10);
        var used = (int) ((long) caps * 10 / tenths);
        return (caps, used);
    }

    /// <summary>
    /// Buying some other money with caps. Gives back how much you get and how many caps it actually costs.
    /// Caps that don't buy a whole one stay in the account.
    /// </summary>
    public static (int Units, int CapsUsed) BuyWithCaps(CurrencyType type, int caps)
    {
        var tenths = CapTenthsPerUnit(type);
        if (caps <= 0 || tenths <= 0)
            return (0, 0);

        var units = (int) ((long) caps * 10 / tenths);
        var capsUsed = (int) ((long) units * tenths / 10);
        return (units, capsUsed);
    }
}
