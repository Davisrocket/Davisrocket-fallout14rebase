// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Paper;
using Content.Shared._ft14.Genetics.Console;
using Content.Shared.Paper; // #Cythisiax Added - Wizden namespace

namespace Content.Server._ft14.Genetics.Console;

public sealed partial class GeneticsPrintoutSystem : EntitySystem
{
    [Dependency] private PaperSystem _paper = default!;

    public override void Initialize()
        => SubscribeLocalEvent<PaperComponent, GeneticsPrintoutPopulateEvent>(OnPopulate);

    private void OnPopulate(Entity<PaperComponent> ent, ref GeneticsPrintoutPopulateEvent args)
        => _paper.SetContent(ent, args.Text);
}
