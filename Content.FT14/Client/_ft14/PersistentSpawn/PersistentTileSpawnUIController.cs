// #Misfits Add - UI controller for the Persistent Tile Spawn Window.
// Manages the tile list, search filtering, and wires up placement via
// PersistentTileSpawnHijack so tile placements go through our persistence system.
// #Cythisiax Edited - rebuilt on the current engine TileSpawningUIController (placement lock, selected-tile restore, icon regions),
// keeping the persistent hijack; non-readonly [Dependency] (RA0051), engine colours instead of the theme ones.
using System.Linq;
using Robust.Client.Graphics;
using Robust.Client.Placement;
using Robust.Client.Placement.Modes;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using static Robust.Client.UserInterface.Controls.BaseButton;

namespace Content.Client._ft14.PersistentSpawn;

/// <summary>
/// Mirrors <see cref="Robust.Client.UserInterface.Controllers.Implementations.TileSpawningUIController"/>
/// but routes all tile placement through the persistent-tile network channel.
/// </summary>
public sealed partial class PersistentTileSpawnUIController : UIController, IOnSystemChanged<PlacementSystem> // #Cythisiax Edited - placement is an entity system on engine 299
{
    [UISystemDependency] private readonly PlacementSystem _placement = default!; // #Cythisiax Edited - engine 299 replaced IPlacementManager with PlacementSystem
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private ITileDefinitionManager _tiles = default!;
    // #Cythisiax Added - injected instead of resolved by hand when the hijack is built
    [Dependency] private IEntityManager _entityManager = default!;
    [Dependency] private IEntityNetworkManager _entityNetworkManager = default!;

    private PersistentTileSpawnWindow? _window;
    private PersistentTileSpawnHijack? _hijack;
    private readonly List<ITileDefinition> _shownTiles = new();

    // #Cythisiax Edited - the current tile type being placed (0 is the erase button), as in the engine controller
    private int? _currentTileType;

    /// <summary>
    /// True while this UI itself changes the placement. Placement changed events and select/deselect events
    /// must then not touch the UI or the placement again.
    /// </summary>
    private bool _placementLock;

    private bool _mirrorableTile; // Tracks if the chosen tile even can be mirrored.
    private bool _mirroredTile;

    // #Cythisiax Edited - hook placement events when the PlacementSystem loads, as the engine TileSpawningUIController does
    public void OnSystemLoaded(PlacementSystem system)
    {
        system.PlacementChanged += OnPlacementChanged;
        system.DirectionChanged += OnDirectionChanged;
        system.MirroredChanged += OnMirroredChanged;
    }

    public void OnSystemUnloaded(PlacementSystem system)
    {
        system.PlacementChanged -= OnPlacementChanged;
        system.DirectionChanged -= OnDirectionChanged;
        system.MirroredChanged -= OnMirroredChanged;
    }

    // ── Public API ─────────────────────────────────────────────────────────────

    public void ToggleWindow()
    {
        EnsureWindow();

        if (_window!.IsOpen)
        {
            _window.Close();
        }
        else
        {
            _window.Open();
            UpdateDirectionLabel();
            UpdateMirroredButton();
            _window.SearchBar.GrabKeyboardFocus();
        }
    }

    public void CloseWindow()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.Close();
    }

    // ── Window setup ───────────────────────────────────────────────────────────

    private void EnsureWindow()
    {
        if (_window is { Disposed: false })
            return;

        _window = UIManager.CreateWindow<PersistentTileSpawnWindow>();
        _window.OnClose += WindowClosed;
        _window.ClearButton.OnPressed += OnTileClearPressed;
        _window.SearchBar.OnTextChanged += OnTileSearchChanged;
        _window.TileList.OnItemSelected += OnTileItemSelected;
        _window.TileList.OnItemDeselected += OnTileItemDeselected;
        _window.EraseButton.Pressed = _currentTileType == 0;
        _window.EraseButton.OnToggled += OnTileEraseToggled;
        _window.MirroredButton.Disabled = !_mirrorableTile;
        _window.RotationLabel.FontColorOverride = _mirrorableTile ? Color.White : Color.Gray;
        _window.MirroredButton.Pressed = _mirroredTile;
        _window.MirroredButton.OnToggled += OnTileMirroredToggled;

        // Create the placement hijack wired to our persistence system
        _hijack = new PersistentTileSpawnHijack(
            _entityManager,
            _entityNetworkManager,
            _entityManager.System<SharedTransformSystem>(),
            _tiles);

        BuildTileList();
    }

    // ── Placement ──────────────────────────────────────────────────────────────

    private void StartTilePlacement(int tileType)
    {
        if (_window == null || _window.Disposed)
            return;

        var newObjInfo = new PlacementInformation
        {
            PlacementOption = nameof(AlignTileAny),
            TileType = tileType,
            Range = 400,
            IsTile = true,
        };

        _currentTileType = tileType;
        _placementLock = true;
        // The hijack sends every placement to the persistent tile channel. Placing tile 0 (space) is how the server
        // is told to erase the tile and drop its persistent record.
        _placement.BeginPlacing(newObjInfo, _hijack);
        if (tileType == 0)
            _window.TileList.ClearSelected();
        else
            _window.EraseButton.Pressed = false;
        _placementLock = false;
    }

    private void StopTilePlacement()
    {
        if (_currentTileType == null)
            return;

        _currentTileType = null;
        _placement.Clear();
    }

    // ── Event handlers ─────────────────────────────────────────────────────────

    private void OnTileEraseToggled(ButtonToggledEventArgs args)
    {
        if (args.Pressed)
            StartTilePlacement(0);
        else
            StopTilePlacement();
    }

    private void OnTileMirroredToggled(ButtonToggledEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        _placement.Mirrored = args.Pressed;
        _mirroredTile = _placement.Mirrored;
        args.Button.Pressed = args.Pressed;
    }

    private void WindowClosed()
    {
        if (_window == null || _window.Disposed)
            return;

        StopTilePlacement();
    }

    private void OnPlacementChanged(object? sender, EventArgs e)
    {
        if (_window == null || _window.Disposed)
            return;

        if (_placementLock)
            return;

        _currentTileType = null;
        _placementLock = true;
        _window.TileList.ClearSelected();
        _placementLock = false;
        _window.EraseButton.Pressed = false;
        _window.MirroredButton.Pressed = _placement.Mirrored;
    }

    private void OnTileClearPressed(ButtonEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        StopTilePlacement();
        _window.SearchBar.Clear();
        BuildTileList(string.Empty);
        _window.ClearButton.Disabled = true;
    }

    private void OnTileSearchChanged(LineEdit.LineEditEventArgs args)
    {
        if (_window == null || _window.Disposed)
            return;

        BuildTileList(args.Text);
        _window.ClearButton.Disabled = string.IsNullOrEmpty(args.Text);
    }

    private void OnTileItemSelected(ItemList.ItemListSelectedEventArgs args)
    {
        if (_placementLock)
            return;

        var definition = _shownTiles[args.ItemIndex];
        StartTilePlacement(definition.TileId);
        UpdateMirroredButton();
    }

    private void OnTileItemDeselected(ItemList.ItemListDeselectedEventArgs args)
    {
        if (_placementLock)
            return;

        // The lock keeps OnPlacementChanged from clearing the list while the user is picking another item,
        // which would hide the new selection.
        _placementLock = true;
        StopTilePlacement();
        _placementLock = false;
    }

    // ── Direction / mirror ─────────────────────────────────────────────────────

    private void OnDirectionChanged(object? sender, EventArgs e)
    {
        UpdateDirectionLabel();
    }

    private void OnMirroredChanged(object? sender, EventArgs e)
    {
        UpdateMirroredButton();
    }

    private void UpdateDirectionLabel()
    {
        if (_window == null || _window.Disposed)
            return;

        _window.RotationLabel.Text = _placement.Direction.ToString();
    }

    private void UpdateMirroredButton()
    {
        if (_window == null || _window.Disposed)
            return;

        if (_placement.CurrentPermission != null && _placement.CurrentPermission.IsTile)
        {
            var allowed = _tiles[_placement.CurrentPermission.TileType].AllowRotationMirror;
            _mirrorableTile = allowed;
            _window.MirroredButton.Disabled = !_mirrorableTile;
            _window.RotationLabel.FontColorOverride = _mirrorableTile ? Color.White : Color.Gray;
        }

        _mirroredTile = _placement.Mirrored;
        _window.MirroredButton.Pressed = _mirroredTile;
    }

    // ── Tile list building ─────────────────────────────────────────────────────

    private void BuildTileList(string? searchStr = null)
    {
        if (_window == null || _window.Disposed)
            return;

        _placementLock = true;

        _window.TileList.Clear();

        IEnumerable<ITileDefinition> tileDefs = _tiles.Where(def => !def.EditorHidden);

        if (!string.IsNullOrEmpty(searchStr))
        {
            tileDefs = tileDefs.Where(s =>
                Loc.GetString(s.Name).Contains(searchStr, StringComparison.CurrentCultureIgnoreCase) ||
                s.ID.Contains(searchStr, StringComparison.OrdinalIgnoreCase));
        }

        tileDefs = tileDefs.OrderBy(d => Loc.GetString(d.Name));

        _shownTiles.Clear();
        _shownTiles.AddRange(tileDefs);

        foreach (var entry in _shownTiles)
        {
            Texture? texture = null;
            var path = entry.Sprite?.ToString();

            if (path != null)
                texture = _resources.GetResource<TextureResource>(path);

            var item = _window.TileList.AddItem(Loc.GetString(entry.Name), texture);
            if (entry.TileId == _currentTileType)
                item.Selected = true;

            if (texture != null)
                item.IconRegion = new UIBox2(0, 0, texture.Width / entry.Variants, texture.Height);
        }

        _placementLock = false;
    }
}
