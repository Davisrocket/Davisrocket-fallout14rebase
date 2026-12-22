# #Cythisiax Added - job requirement reason text for the ported EE character requirements (wording copied from the fork's customization/character-requirements.ftl)

character-sex-requirement = You must{$inverted ->
    [true]{" "}not
    *[other]{""}
} be [color=white]{$sex}[/color]

character-gender-requirement = You must {$inverted ->
    [true] not have
    *[other] have
} the pronouns [color=white]{$gender}[/color]

character-species-requirement = You must{$inverted ->
    [true]{" "}not
    *[other]{""}
} be a {$species}

character-overall-time-requirement = You must{$inverted ->
    [true]{" "}not
    *[other]{""}
} have between [color=yellow]{$min}[/color] and [color=yellow]{$max}[/color] of overall playtime

character-logic-or-requirement = You must{$inverted ->
    [true]{" "}not
    *[other]{""}
} fit [color=red]at least one[/color] of [color=white]these[/color]:{$options}

character-whitelist-requirement = You must{$inverted ->
    [true]{" "}not
    *[other]{""}
} be whitelisted
