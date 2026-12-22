// #Cythisiax Added - Admin command to see what's sitting in every tax bank.
using Content.Server.Administration;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ft14.Currency.Tax;

[AdminCommand(AdminFlags.Admin)]
public sealed partial class TaxBankCommand : IConsoleCommand
{
    [Dependency] private IEntitySystemManager _systems = default!;

    public string Command => "taxbank";
    public string Description => "Shows every tax bank, its lifetime total in caps and what it holds.";
    public string Help => "taxbank";

    public void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var banks = _systems.GetEntitySystem<TaxBankSystem>();

        foreach (var (id, name, totalCaps, balance) in banks.GetAllBanks())
        {
            shell.WriteLine($"{name} ({id}) - lifetime {totalCaps} caps");

            if (balance.Count == 0)
            {
                shell.WriteLine("  empty");
                continue;
            }

            foreach (var (type, amount) in balance)
            {
                shell.WriteLine($"  {type}: {amount}");
            }
        }
    }
}
