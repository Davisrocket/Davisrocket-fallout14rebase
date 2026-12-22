// #Cythisiax Added - surgery on Wizden nubody, reworked from the fork's Shitmed surgery (Content.*/_Shitmed/Surgery, itself from
// RMC-14; contamination and anesthesia from Delta-V by way of _Misfits). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Shared._ft14.CCVar;
using Content.Shared._ft14.Medical.Surgery;
using Content.Shared.Examine;
using Content.Shared.IgnitionSource.Components;
using Content.Shared.Item.ItemToggle.Components;
using Content.Shared.Smoking;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Content.Shared.Verbs;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Medical.Surgery;

public sealed partial class F14SurgerySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    private static readonly ProtoId<ToolQualityPrototype> SharpQuality = "Slicing";
    private const float SharpScalpelSpeed = 0.3f;
    private const float SharpBoneSawSpeed = 0.2f;

    /// <summary>Entity prototype id to the profile it or its nearest ancestor is listed in.</summary>
    private readonly Dictionary<string, F14SurgeryToolProfilePrototype?> _profileCache = new();

    /// <summary>Entity prototype id to the profile that names it.</summary>
    private Dictionary<string, F14SurgeryToolProfilePrototype>? _listedProfiles;

    private void InitializeTools()
    {
        // Broadcast, because Wizden's items carry no component of ours.
        SubscribeLocalEvent<GetVerbsEvent<ExamineVerb>>(OnGetToolExamineVerbs);
    }

    private void ClearToolCache()
    {
        _profileCache.Clear();
        _listedProfiles = null;
    }

    /// <summary>Whether the item can be used as this kind of tool, and how fast.</summary>
    public bool TryGetToolSpeed(EntityUid item, F14SurgeryToolKind kind, out float speed)
    {
        if (TryComp<F14SurgeryToolComponent>(item, out var comp))
        {
            if (comp.Kinds.TryGetValue(kind, out speed))
                return true;
        }
        else if (GetToolProfile(item) is { } profile && profile.Kinds.TryGetValue(kind, out speed))
        {
            return true;
        }

        // Anything sharp will cut and saw, badly.
        speed = kind switch
        {
            F14SurgeryToolKind.Scalpel => SharpScalpelSpeed,
            F14SurgeryToolKind.BoneSaw => SharpBoneSawSpeed,
            _ => 0f,
        };

        return speed > 0f && _tool.HasQuality(item, SharpQuality);
    }

    private bool IsAnyTool(EntityUid item)
    {
        foreach (var kind in Enum.GetValues<F14SurgeryToolKind>())
        {
            if (kind is not (F14SurgeryToolKind.Organ or F14SurgeryToolKind.Limb) && TryGetToolSpeed(item, kind, out _))
                return true;
        }

        return false;
    }

    private void GetToolSounds(EntityUid item, out SoundSpecifier? start, out SoundSpecifier? end)
    {
        if (TryComp<F14SurgeryToolComponent>(item, out var comp))
        {
            start = comp.StartSound;
            end = comp.EndSound;
            return;
        }

        var profile = GetToolProfile(item);
        start = profile?.StartSound;
        end = profile?.EndSound;
    }

    private F14SurgeryToolProfilePrototype? GetToolProfile(EntityUid item)
    {
        if (MetaData(item).EntityPrototype?.ID is not { } id)
            return null;

        if (_profileCache.TryGetValue(id, out var cached))
            return cached;

        if (_listedProfiles == null)
        {
            _listedProfiles = new Dictionary<string, F14SurgeryToolProfilePrototype>();
            foreach (var profile in _proto.EnumeratePrototypes<F14SurgeryToolProfilePrototype>())
            {
                foreach (var entity in profile.Entities)
                {
                    _listedProfiles[entity.Id] = profile;
                }
            }
        }

        F14SurgeryToolProfilePrototype? found = null;

        // Nearest first, abstract parents included.
        foreach (var (parentId, _) in _proto.EnumerateAllParents<EntityPrototype>(id, includeSelf: true))
        {
            if (_listedProfiles.TryGetValue(parentId, out found))
                break;
        }

        _profileCache[id] = found;
        return found;
    }

    /// <summary>Lighters, welders and energy tools have to be on, guns loaded, matches lit.</summary>
    private bool IsToolReady(EntityUid tool, EntityUid user)
    {
        if (TryComp<ItemToggleComponent>(tool, out var toggle) && !toggle.Activated)
        {
            _popup.PopupEntity(Loc.GetString("f14-surgery-popup-tool-turn-on"), tool, user);
            return false;
        }

        if (HasComp<GunComponent>(tool))
        {
            var ammo = new GetAmmoCountEvent();
            RaiseLocalEvent(tool, ref ammo);
            if (ammo.Count <= 0)
            {
                _popup.PopupEntity(Loc.GetString("f14-surgery-popup-tool-reload"), tool, user);
                return false;
            }
        }

        if (TryComp<MatchstickComponent>(tool, out var match) && match.State != SmokableState.Lit)
        {
            var key = match.State == SmokableState.Burnt
                ? "f14-surgery-popup-tool-match-replace"
                : "f14-surgery-popup-tool-match-light";
            _popup.PopupEntity(Loc.GetString(key), tool, user);
            return false;
        }

        return true;
    }

    private string GetToolName(F14SurgeryToolKind kind)
    {
        return Loc.GetString($"f14-surgery-tool-name-{kind.ToString().ToLowerInvariant()}");
    }

    private void OnGetToolExamineVerbs(GetVerbsEvent<ExamineVerb> args)
    {
        var item = args.Target;

        if (!args.CanInteract || !args.CanAccess || !_cfg.GetCVar(F14SurgeryCVars.Enabled))
            return;

        // Something that is merely sharp does not advertise itself.
        if (!HasComp<F14SurgeryToolComponent>(item) && GetToolProfile(item) == null)
            return;

        var message = FormattedMessage.FromMarkupOrThrow(Loc.GetString("f14-surgery-tool-header"));
        message.PushNewline();

        foreach (var kind in Enum.GetValues<F14SurgeryToolKind>())
        {
            if (kind is F14SurgeryToolKind.Organ or F14SurgeryToolKind.Limb || !TryGetToolSpeed(item, kind, out var speed))
                continue;

            var color = speed switch
            {
                < 1f => "red",
                > 1f => "green",
                _ => "white",
            };

            message.PushMarkup(Loc.GetString("f14-surgery-tool-line",
                ("tool", GetToolName(kind)),
                ("speed", speed.ToString("N2")),
                ("color", color)));
        }

        _examine.AddDetailedExamineVerb(args,
            MetaData(item),
            message,
            Loc.GetString("f14-surgery-tool-examine-text"),
            "/Textures/Interface/VerbIcons/scissors.svg.236dpi.png", // packaged builds have no loose files inside an rsi
            Loc.GetString("f14-surgery-tool-examine-message"));
    }
}
