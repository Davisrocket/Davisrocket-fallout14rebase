using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Throwing;

namespace Content.Shared._ft14.ItemToggleThrowingAngle;

public sealed class ItemToggleThrowingAngleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ItemToggleThrowingAngleComponent, ItemToggledEvent>(OnToggled);
    }

    private void OnToggled(Entity<ItemToggleThrowingAngleComponent> ent, ref ItemToggledEvent args)
    {
        var (uid, component) = ent;

        if (component.DeleteOnDeactivate)
        {
            if (args.Activated)
            {
                var newThrowingAngle = new ThrowingAngleComponent();

                if (component.ActivatedAngle is { } activatedAngle)
                    newThrowingAngle.Angle = activatedAngle;

                if (component.ActivatedAngularVelocity is { } activatedAngularVelocity)
                    newThrowingAngle.AngularVelocity = activatedAngularVelocity;

                AddComp(uid, newThrowingAngle);
            }
            else
            {
                RemCompDeferred<ThrowingAngleComponent>(uid);
            }
            return;
        }

        if (!TryComp<ThrowingAngleComponent>(uid, out var throwingAngle))
            return;

        if (args.Activated)
        {
            component.DeactivatedAngle ??= throwingAngle.Angle;
            if (component.ActivatedAngle is { } activatedAngle)
                throwingAngle.Angle = activatedAngle;

            component.DeactivatedAngularVelocity ??= throwingAngle.AngularVelocity;
            if (component.ActivatedAngularVelocity is { } activatedAngularVelocity)
                throwingAngle.AngularVelocity = activatedAngularVelocity;
        }
        else
        {
            if (component.DeactivatedAngle is { } deactivatedAngle)
                throwingAngle.Angle = deactivatedAngle;

            if (component.DeactivatedAngularVelocity is { } deactivatedAngularVelocity)
                throwingAngle.AngularVelocity = deactivatedAngularVelocity;
        }
    }
}
