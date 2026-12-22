# #Cythisiax Added - reason text for the trait-only character requirements ported from the fork (see CharacterTraitRequirements.cs)

character-job-requirement = {$inverted ->
    [true] You must not be playing any of these jobs: [color=white]{$jobs}[/color]
    *[other] You must be playing one of these jobs: [color=white]{$jobs}[/color]
}

character-department-requirement = {$inverted ->
    [true] You must not be in any of these departments: [color=white]{$departments}[/color]
    *[other] You must be in one of these departments: [color=white]{$departments}[/color]
}

character-trait-requirement = {$inverted ->
    [true] You must not have any of these traits: [color=white]{$traits}[/color]
    *[other] You must have one of these traits: [color=white]{$traits}[/color]
}

character-special-requirement = {$inverted ->
    [true] Your {$stat} must be below [color=white]{$min}[/color]
    *[other] Your {$stat} must be at least [color=white]{$min}[/color]
}

character-item-group-requirement = {$inverted ->
    [true] You must have {$max} or more traits from the [color=white]{$group}[/color] group
    *[other] You can pick at most [color=white]{$max}[/color] trait(s) from the [color=white]{$group}[/color] group
}
