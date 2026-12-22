// #Cythisiax Added - Draws painted things in their paint colour, on the item itself, in hand and worn (fork
// PaintedVisualizerSystem). Used by the spray cans and by loadout items with a colour tint (issue 89).
using Content.Client.Items.Systems;
using Content.Shared._ft14.Paint;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using static Robust.Client.GameObjects.SpriteComponent;

namespace Content.Client._ft14.Paint;

public sealed partial class PaintedObjectVisualsSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private ItemSystem _item = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaintedObjectComponent, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<PaintedObjectComponent, AfterAutoHandleStateEvent>(OnState);
        SubscribeLocalEvent<PaintedObjectComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<PaintedObjectComponent, HeldVisualsUpdatedEvent>(OnHeldVisuals);
        SubscribeLocalEvent<PaintedObjectComponent, EquipmentVisualsUpdatedEvent>(OnEquipmentVisuals);
    }

    /// <summary>Paints a client side preview entity.</summary>
    public void Tint(EntityUid uid, Color color)
    {
        var paint = EnsureComp<PaintedObjectComponent>(uid);
        paint.Color = color;
        paint.Enabled = true;
        Apply((uid, paint));
    }

    private void OnStartup(Entity<PaintedObjectComponent> ent, ref ComponentStartup args)
    {
        Apply(ent);
    }

    private void OnState(Entity<PaintedObjectComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Apply(ent);
    }

    private void Apply(Entity<PaintedObjectComponent> ent)
    {
        if (!ent.Comp.Enabled || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var index = 0;
        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is Layer layer)
                PaintLayer((ent.Owner, sprite), index, layer, ent.Comp);

            index++;
        }

        // redraw it in hands and on whoever wears it
        _item.VisualsChanged(ent);
    }

    // layers with their own shader, glowing bits and the like, keep it and only take the colour
    private void PaintLayer(Entity<SpriteComponent> sprite, int index, Layer layer, PaintedObjectComponent paint)
    {
        if (layer.Shader == null && layer.ShaderPrototype == null)
            sprite.Comp.LayerSetShader(index, _prototypes.Index<ShaderPrototype>(paint.ShaderName).Instance(), paint.ShaderName);

        _sprite.LayerSetColor((sprite.Owner, sprite.Comp), index, paint.Color);
    }

    private void OnShutdown(Entity<PaintedObjectComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        var index = 0;
        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is Layer layer)
            {
                if (layer.ShaderPrototype?.Id == ent.Comp.ShaderName)
                    sprite.LayerSetShader(index, null, null);

                if (layer.Color == ent.Comp.Color)
                    _sprite.LayerSetColor((ent.Owner, sprite), index, Color.White);
            }

            index++;
        }

        _item.VisualsChanged(ent);
    }

    private void OnHeldVisuals(Entity<PaintedObjectComponent> ent, ref HeldVisualsUpdatedEvent args)
    {
        PaintWorn(ent.Comp, args.User, args.RevealedLayers);
    }

    private void OnEquipmentVisuals(Entity<PaintedObjectComponent> ent, ref EquipmentVisualsUpdatedEvent args)
    {
        PaintWorn(ent.Comp, args.Equipee, args.RevealedLayers);
    }

    private void PaintWorn(PaintedObjectComponent paint, EntityUid wearer, HashSet<string> keys)
    {
        if (!paint.Enabled || paint.LifeStage >= ComponentLifeStage.Stopping || !TryComp<SpriteComponent>(wearer, out var sprite))
            return;

        foreach (var key in keys)
        {
            if (_sprite.LayerMapTryGet((wearer, sprite), key, out var index, false) && sprite[index] is Layer layer)
                PaintLayer((wearer, sprite), index, layer, paint);
        }
    }
}
