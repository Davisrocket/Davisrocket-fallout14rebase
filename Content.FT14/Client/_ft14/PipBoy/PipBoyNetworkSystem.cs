// #Misfits Add - Client-side PipBoy Network System.
using Content.Shared._ft14.PipBoy;

namespace Content.Client._ft14.PipBoy;

public sealed class PipBoyNetworkSystem : SharedPipBoyNetworkSystem
{
    /// <summary>The private half of an open Pip-Boy screen arrived.</summary>
    public event Action<PipBoyPrivateDataEvent>? PrivateData;

    /// <summary>Home screen numbers, by Pip-Boy.</summary>
    public readonly Dictionary<NetEntity, PipBoyNumberEvent> Numbers = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<PipBoyPrivateDataEvent>(OnPrivateData);
        SubscribeNetworkEvent<PipBoyNumberEvent>(OnNumber);
    }

    private void OnPrivateData(PipBoyPrivateDataEvent args)
    {
        PrivateData?.Invoke(args);
    }

    private void OnNumber(PipBoyNumberEvent args)
    {
        Numbers[args.Loader] = args;
    }
}
