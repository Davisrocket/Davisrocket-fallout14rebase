using Content.Shared.Actions;

namespace Content.Shared._ft14.TreeOfLife;

// #Cythisiax Added - the powers an admin or tribe rep gets while they are the Tree of Life

// Opens the tree's own rites, offering and law window
public sealed partial class TreeOfLifeCommuneActionEvent : InstantActionEvent;

// Heals one person and gives them a short burst of speed
public sealed partial class TreeOfLifeBlessActionEvent : EntityTargetActionEvent;

// Roots wrap around someone's legs and slow them right down
public sealed partial class TreeOfLifeEntangleActionEvent : EntityTargetActionEvent;

// Healing roots push up out of the ground at the tree
public sealed partial class TreeOfLifeBloomActionEvent : InstantActionEvent;

// The tree calls a beast for the tribe to hunt
public sealed partial class TreeOfLifeCallBeastActionEvent : InstantActionEvent;

// The tree asks for a fresh offering right now, skipping the wait
public sealed partial class TreeOfLifeDemandOfferingActionEvent : InstantActionEvent;

// Steps out of the tree, back into their old body or out as a ghost
public sealed partial class TreeOfLifeLeaveActionEvent : InstantActionEvent;
