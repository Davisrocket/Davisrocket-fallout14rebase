// #Cythisiax Added - bound UI for multi-piece toggleable clothing (Fallout14 power armor), ported from the fork's radial menu idea as a plain list

using Content.Shared.Clothing.Components;
using Content.Shared.Clothing.EntitySystems;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;

namespace Content.Client._ft14.Clothing.ToggleableClothing;

public sealed partial class ToggleableClothingBoundUserInterface : BoundUserInterface
{
    [Dependency] private IEntityManager _entMan = default!;

    private ToggleableClothingWindow? _window;

    public ToggleableClothingBoundUserInterface(EntityUid owner, Enum uiKey) : base(owner, uiKey)
    {
        IoCManager.InjectDependencies(this);
    }

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<ToggleableClothingWindow>();
        _window.OnPieceSelected += piece =>
        {
            SendMessage(new ToggleableClothingUiMessage(piece));
            _window?.Close();
        };

        var pieces = new List<(NetEntity, string)>();

        // The Container is only accessible to the system, so the deployed check goes through it.
        var system = _entMan.System<ToggleableClothingSystem>();

        if (_entMan.TryGetComponent<ToggleableClothingComponent>(Owner, out var toggleable))
        {
            foreach (var piece in toggleable.ClothingUids.Keys)
            {
                var name = _entMan.GetComponent<MetaDataComponent>(piece).EntityName;
                var state = system.IsPieceDeployed(Owner, piece, toggleable)
                    ? Loc.GetString("toggleable-clothing-state-deployed")
                    : Loc.GetString("toggleable-clothing-state-stored");

                pieces.Add((_entMan.GetNetEntity(piece),
                    Loc.GetString("toggleable-clothing-piece-label", ("name", name), ("state", state))));
            }
        }

        _window.SetPieces(pieces);
        _window.OpenCentered();
    }
}
