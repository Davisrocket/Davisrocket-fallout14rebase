// #Cythisiax Added - signing paper with a pen, ported from the old fork's DeltaV SignatureSystem.
using Content.Shared.Access.Systems;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Tag;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes;

namespace Content.Shared._ft14.Paper;

public sealed partial class PaperSignatureSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedIdCardSystem _idCard = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private TagSystem _tags = default!;

    private static readonly ProtoId<TagPrototype> WriteTag = "Write";
    private const string SignatureStampState = "paper_stamp-signature";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaperComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerbs);
    }

    private void OnGetAltVerbs(Entity<PaperComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (args.Using is not { } pen || !_tags.HasTag(pen, WriteTag))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Act = () => Sign(ent, user),
            Text = Loc.GetString("paper-sign-verb"),
            DoContactInteraction = true,
            Priority = 10,
        });
    }

    private void Sign(Entity<PaperComponent> paper, EntityUid signer)
    {
        // the name on their ID, or their own if they have none
        var name = Name(signer);
        if (_idCard.TryFindIdCard(signer, out var id) && !string.IsNullOrWhiteSpace(id.Value.Comp.FullName))
            name = id.Value.Comp.FullName;

        var stamp = new StampDisplayInfo
        {
            StampedName = name,
            StampedColor = Color.DarkSlateGray,
        };

        if (paper.Comp.StampedBy.Contains(stamp) || !_paper.TryStamp(paper, stamp, SignatureStampState))
        {
            _popup.PopupEntity(Loc.GetString("paper-signed-failure", ("target", paper.Owner)), signer, signer, PopupType.SmallCaution);
            return;
        }

        _popup.PopupEntity(Loc.GetString("paper-signed-self", ("target", paper.Owner)),
            Loc.GetString("paper-signed-other", ("user", signer), ("target", paper.Owner)),
            signer,
            signer);
        _audio.PlayPredicted(paper.Comp.Sound, paper, signer);

        // setting the same text again refreshes an open paper window
        _paper.SetContent(paper, paper.Comp.Content);
    }
}
