// SPDX-License-Identifier: AGPL-3.0-or-later
// #Cythisiax Added - the port's language system.

using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ft14.Language;

/// <summary>Languages an entity knows by itself (species, job, mutation). Field names follow the fork's YAML.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LanguageKnowledgeComponent : Component
{
    [DataField("speaks"), AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Speaks = new();

    [DataField("understands"), AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Understands = new();
}

/// <summary>
///     What an entity can speak and understand right now, from its knowledge and every grant it carries, and the
///     language it speaks in. Computed by <see cref="SharedLanguageSystem"/>; added on demand.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class LanguageSpeakerComponent : Component
{
    public override bool SendOnlyToOwner => true;

    [DataField, AutoNetworkedField]
    public ProtoId<LanguagePrototype>? CurrentLanguage;

    /// <summary>In priority order: knowledge first, then grants.</summary>
    [ViewVariables, AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Spoken = new();

    [ViewVariables, AutoNetworkedField]
    public HashSet<ProtoId<LanguagePrototype>> Understood = new();

    /// <summary>The "Languages" action, given while the entity speaks two or more.</summary>
    [DataField, AutoNetworkedField]
    public EntityUid? MenuAction;
}

/// <summary>Speaks Universal and understands everything (ghosts, admins).</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class UniversalLanguageSpeakerComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled = true;
}

/// <summary>
///     Grants languages to whoever wears or holds this item, or carries this status effect. Any translator is an
///     item with a grant; it replaces EE's handheld, implant and intrinsic translators.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class LanguageGrantComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Speaks = new();

    [DataField, AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Understands = new();

    /// <summary>Also grants while held in a hand, not only while worn.</summary>
    [DataField, AutoNetworkedField]
    public bool WorksInHand = true;
}

/// <summary>
///     Raised on an entity after knowledge and grants are collected, so other systems can add or take away
///     languages (a brain injury, a mutation...).
/// </summary>
[ByRefEvent]
public record struct DetermineLanguagesEvent()
{
    public List<ProtoId<LanguagePrototype>> Spoken = new();
    public HashSet<ProtoId<LanguagePrototype>> Understood = new();
}

/// <summary>Raised on an entity after its languages changed.</summary>
[ByRefEvent]
public record struct LanguagesChangedEvent;

/// <summary>Client asks to speak in a language it knows.</summary>
[Serializable, NetSerializable]
public sealed class LanguageSelectMessage(string language) : EntityEventArgs
{
    public readonly string Language = language;
}

public sealed partial class OpenLanguageMenuActionEvent : InstantActionEvent;
