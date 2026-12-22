// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Paper; // #Cythisiax Edited - Wizden moved PaperComponent to Shared
using Content.Shared.UserInterface;
using Content.Shared._ft14.Paper;

namespace Content.Server._ft14.Paper;

public sealed partial class BlockReadingSystem : EntitySystem
{
    public override void Initialize()
        => SubscribeLocalEvent<PaperComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);

    private void OnOpenAttempt(Entity<PaperComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (HasComp<BlockReadingComponent>(args.User))
            args.Cancel();
    }
}
