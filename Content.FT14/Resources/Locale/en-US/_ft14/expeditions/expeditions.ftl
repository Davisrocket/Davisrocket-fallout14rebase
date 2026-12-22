n14-expedition-board-title = Expedition Board
# #Cythisiax Removed - unused keys for the board name and the exit countdown and cancel text

n14-expedition-exit-name = expedition return rope
n14-expedition-exit-desc = Climb this rope to return through the surface entrance that brought you here. Anything you are pulling comes with you.

n14-expedition-spawn-name = Expedition Spawn Point
n14-expedition-spawn-desc = Marker for where expedition players arrive. Only visible in the editor.

n14-expedition-select-tier = Select a destination type to begin.
n14-expedition-maps-available = {$count} locations available
n14-expedition-duration = Duration: {$minutes} minutes

n14-expedition-status-ready = Ready to launch
n14-expedition-status-countdown = Launching...
n14-expedition-status-active = Expedition in progress
n14-expedition-status-cooldown-label = Board on cooldown

n14-expedition-launch-button = Launch Expedition
n14-expedition-launch-button-active = Expedition Active

n14-expedition-confirm-title = ⚠ Warning
# #Cythisiax Changed - text now matches the current flow, the client window still has its own hardcoded copy
n14-expedition-confirm-warning = [bold][color=red]Expeditions are dangerous.[/color][/bold]\n\nRuns last about 20 minutes.\n\nThere is one return rope in the starting room. Climb it to come back up.\n\nIf you die down there your body is returned to the surface.\n\nAnything you leave behind is lost.\n\nOnly people who choose to go down are taken, so tell your friends to use the entrance too.
n14-expedition-confirm-proceed = Proceed
n14-expedition-confirm-cancel = Do Not Proceed

# #Cythisiax Changed - tells bystanders to use the entrance if they want to come
n14-expedition-countdown-start = The way down opens in {$seconds} seconds! {$tier}. Use the entrance if you want to come along.
n14-expedition-launched = Expedition launched! {$tier}. Good luck out there.
# #Cythisiax Added - arrival narration for procedural runs built from the ruin identity
n14-expedition-arrival = You climb down into the {$site}. It was brought low by {$failure}. What lingers here now is {$state}.
n14-expedition-arrival-hint-generic = Something is waiting in the dark.
n14-expedition-arrival-hint-wildlife = Small claws scrabble somewhere in the dark.
n14-expedition-arrival-hint-mirelurk = Something wet drags itself across stone nearby.
n14-expedition-arrival-hint-nightstalker = Two eyes catch the light for a moment and are gone.
n14-expedition-arrival-hint-radscorpion = Something chitinous clicks against the walls.
n14-expedition-arrival-hint-ant = A dry skittering rolls through the walls.
n14-expedition-arrival-hint-deathclaw = Long claws scrape stone far below.
n14-expedition-arrival-hint-supermutant = A heavy tread shakes dust from the ceiling.
n14-expedition-arrival-hint-ghoul = Something shuffles in the dark below.
n14-expedition-arrival-hint-robot = A servo whines somewhere ahead.
n14-expedition-arrival-hint-raider = Hushed voices and a clink of metal carry from ahead.
n14-expedition-joined = You joined the active expedition.
n14-expedition-death-extracting = You died in the expedition and have been returned to the surface entrance.
n14-expedition-launch-failed = Expedition launch failed — the location could not be loaded.
# #Cythisiax Added - shown near the entrance while the way down is being built
n14-expedition-opening-way = The ground shudders and the way down slowly gives. Stay close.

# #Cythisiax Changed - time warnings reworded to read in the world
n14-expedition-warning-5min = The way back is starting to close. Find your rope soon.
n14-expedition-warning-1min = The rope will not hold much longer. Get to it now.
n14-expedition-warning-30sec = The passage is giving way. Anything still down here is lost.

# #Cythisiax Changed - extraction line reworded to read in the world
n14-expedition-extracting = The way back gives out and drags you up. Whatever you left down here is gone.
n14-expedition-returned = You have returned from the expedition.
# #Cythisiax Changed - chat time line reworded to read in the world
n14-expedition-chat-time = The way back will hold for about {$minutes} more minutes.

n14-expedition-timer-expedition = Expedition: {$time} remaining
n14-expedition-timer-launch = Launching in {$seconds}s...
n14-expedition-timer-cooldown = Cooldown: {$time} remaining

n14-expedition-difficulty-abandoned-vault = Abandoned Vault
# #Misfits Add - procedural underground expedition difficulty names
# #Cythisiax Changed - dropped (Procedural) from the names, these lead into the fixed maps now
n14-expedition-difficulty-vault-procgen = Abandoned Vault
n14-expedition-difficulty-sewer-procgen = Sewers
n14-expedition-difficulty-metro-procgen = Metro Tunnels
n14-expedition-difficulty-unknown-procgen = Unknown Underground Site
# #Cythisiax Changed - renamed from auspicious entry
n14-expedition-entrance-name = unknown underground site
# #Cythisiax Changed - only people who choose to go are taken
n14-expedition-entrance-desc = Something lies below. Use it to head down, and anyone nearby who also uses it during the countdown goes with you. The destination is unknown.
# #Cythisiax Added - each entrance hints at what lies below
n14-expedition-entrance-bunker-name = sealed bunker hatch
n14-expedition-entrance-bunker-desc = A heavy hatch leaning open. Cold air drifts up from the dark, along with the faint tick of a generator still running. Use it to head down, and anyone nearby who also uses it during the countdown goes with you.
n14-expedition-entrance-manhole-name = open manhole
n14-expedition-entrance-manhole-desc = A manhole with its cover shoved aside. The smell of standing water rises from below. Use it to head down, and anyone nearby who also uses it during the countdown goes with you.
n14-expedition-entrance-ladder-name = square ladder shaft
n14-expedition-entrance-ladder-desc = A square shaft with a rusted ladder. A draught pulls past you and a long rail groan echoes far off. Use it to head down, and anyone nearby who also uses it during the countdown goes with you.
n14-expedition-entrance-well-name = boarded well
n14-expedition-entrance-well-desc = An old well with its boards pried loose. The smell of standing water hangs in the air. Use it to head down, and anyone nearby who also uses it during the countdown goes with you.
# #Cythisiax Changed - renamed from Auspicious Entry on the tactical map
n14-expedition-entrance-map-label = Unknown Underground Site
n14-expedition-entrance-busy = This entrance is already linked to an active expedition.
n14-expedition-entrance-cooldown = The passage is unstable. It will be usable again in {$minutes} minutes.
n14-expedition-entrance-too-far = Stay near the entrance to launch this expedition.
# #Cythisiax Added - opt in joining while the countdown runs
n14-expedition-entrance-join = You ready yourself to go down.
n14-expedition-entrance-leave = You step back and decide to stay up here.
n14-expedition-entrance-opening = The way down is already opening.
n14-expedition-join-verb = Go Down
n14-expedition-disabled = Expeditions are temporarily unavailable.

# Temporarily disabled (RAM/engine constraints — server OOM at 8 GB):
# n14-expedition-difficulty-surface = Surface
# n14-expedition-difficulty-underground = Underground

# Old tier names (kept for reference)
# n14-expedition-difficulty-bronze = Bronze
# n14-expedition-difficulty-iron = Iron
# n14-expedition-difficulty-silver = Silver
# n14-expedition-difficulty-gold = Gold
# n14-expedition-difficulty-mithril = Mithril
# n14-expedition-difficulty-diamond = Diamond

# #Cythisiax Added - boss fight lines shown as popups during the arena fight
expedition-boss-engage = {$name} has noticed you!
expedition-boss-sealing = The way out groans and starts to close!
expedition-boss-sealed = The way out is sealed. Nothing leaves until this is over.
expedition-boss-enrage = {$name} grows desperate!
expedition-boss-reset = The room falls quiet and the fight resets.
expedition-boss-death = {$name} collapses and goes still.
expedition-boss-vulnerable = {$name} is exposed. Hit it now!
expedition-boss-vulnerable-end = {$name} recovers and shrugs off the weakness.
expedition-boss-released = Time is nearly up and the barrier crackles and fails!
expedition-boss-strongbox-unlocked = The strongbox lock clunks open.
expedition-boss-way-out = A rope drops from above. The way out is open.

# #Cythisiax Added - glowing one lines
expedition-boss-glowing-radburst = Its skin begins to blaze! Get behind something solid!
expedition-boss-glowing-calldead = It lets out a wet, rattling howl and the dead answer.
expedition-boss-glowing-radpools = The floor begins to bubble and glow!
expedition-boss-glowing-phase2 = The glow deepens and the whole room hums.
expedition-boss-glowing-phase3 = It tears at its own flesh and its glow turns blinding!

# #Cythisiax Added - text for the gate and breaker objective in expedition dungeons
n14-expedition-objective-progress-vault = Breaker {$done} of {$total} restored. Somewhere a fan spins up.
n14-expedition-objective-progress-metro = Breaker {$done} of {$total} restored. Somewhere deep in the tunnels a motor groans awake.
n14-expedition-objective-progress-sewer = Valve {$done} of {$total} turned. Water gurgles through the pipes somewhere nearby.
n14-expedition-objective-already-vault = The breaker is already on.
n14-expedition-objective-already-metro = The breaker is already on.
n14-expedition-objective-already-sewer = The valve is already turned.
n14-expedition-objective-opened = Something heavy clunks and the way to the deep room is open.
n14-expedition-objective-gate-vault = The inner door has no power. {$left} of {$total} breakers are still tripped.
n14-expedition-objective-gate-metro = The shutter is dead. {$left} of {$total} breakers are still tripped.
n14-expedition-objective-gate-sewer = The grate will not budge. {$left} of {$total} valves are still shut.
n14-expedition-objective-part-on-vault = The breaker is switched on and glowing green.
n14-expedition-objective-part-on-metro = The breaker is switched on and glowing green.
n14-expedition-objective-part-on-sewer = The valve is turned all the way open.
n14-expedition-objective-part-off-vault = The breaker has tripped. Someone needs to switch it back on.
n14-expedition-objective-part-off-metro = The breaker has tripped. Someone needs to switch it back on.
n14-expedition-objective-part-off-sewer = The valve wheel is stuck shut. It looks like it still turns.
n14-expedition-objective-hint-vault = The inner door is dead. {$total} breakers somewhere in the side rooms should bring it back.
n14-expedition-objective-hint-metro = The deep shutter is dead. {$total} breakers somewhere in the side rooms should bring it back.
n14-expedition-objective-hint-sewer = The deep grate is sealed tight. {$total} valves somewhere in the side rooms should free it.

# #Cythisiax Added - timer warnings in three flavours, one per ruin theme, the plain keys above stay as the fallback
n14-expedition-warning-10min-vault = The vault lights flicker. The air plant is failing and the power is going with it.
n14-expedition-warning-10min-sewer = The pipes shudder. Somewhere behind you the water is starting to rise.
n14-expedition-warning-10min-metro = Dust rains from the tunnel roof. The old supports are starting to give.
n14-expedition-warning-5min-vault = The air tastes thin and the lights are dimming. Find your rope before the vault goes dark.
n14-expedition-warning-5min-sewer = Water is pouring in and rising fast. Get back to your rope before the tunnels flood.
n14-expedition-warning-5min-metro = The tunnel groans and chunks of ceiling are falling. Get back to your rope before it caves in.
n14-expedition-warning-1min-vault = The air is almost gone and the power is failing. Get to the rope now. Anything left behind is lost.
n14-expedition-warning-1min-sewer = The flood is up to your knees. Get to the rope now. Anything left behind is lost.
n14-expedition-warning-1min-metro = The tunnel is coming down around you. Get to the rope now. Anything left behind is lost.
n14-expedition-warning-30sec-vault = The last lights die and the doors lock down. The rope is your only way out.
n14-expedition-warning-30sec-sewer = The water is surging over everything. Climb out now.
n14-expedition-warning-30sec-metro = The roof is collapsing all around you. Climb out now.

# #Cythisiax Added - one line shown to the living party the first time a friend goes down
n14-expedition-rescue-hint = A friend who is down can be dragged to the rope and the rope will carry you both up.

# #Cythisiax Added - shown to the living party when the last five minutes begin
n14-expedition-director-waking = The whole place is waking up around you.

# #Cythisiax Added - lore notes found in quiet rooms and in front of the boss room, built from the ruin identity
n14-expedition-note-quiet-1 = We held out in this room longer than we should have. The {$site} fell because of {$failure}. {$family} If you can read this, rest a minute and then go.
n14-expedition-note-quiet-2 = Day nine, or maybe ten. I lost count. At first everyone talked about {$failure}. Now nobody talks at all. {$family}
n14-expedition-note-quiet-3 = To whoever finds this. The {$site} was safe once. Then came {$failure} and the rest followed. {$family} Take what you need.
n14-expedition-note-quiet-4 = I left this note on the table so someone knows we were here. This place was a {$site}, and it ended with {$failure}. {$family}

n14-expedition-note-gate-1 = Warning to anyone going deeper. The way ahead was sealed because of {$failure}. {$boss}
n14-expedition-note-gate-2 = I wrote this at the last door of the {$site}. Nobody who went past it came back. {$boss}
n14-expedition-note-gate-3 = Turn around if you can. Beyond this door is the deepest room of the {$site}. {$boss}
n14-expedition-note-gate-4 = Scratched on the wall and copied here. It started with {$failure} and it ends behind that door. {$boss}

n14-expedition-note-family-generic = Something else lives here now.
n14-expedition-note-family-wildlife = Things with small teeth keep getting in through the pipes.
n14-expedition-note-family-mirelurk = Something wet keeps dragging itself along the walls at night.
n14-expedition-note-family-nightstalker = Never trust a dark corner. Two eyes are watching from it.
n14-expedition-note-family-radscorpion = The clicking in the walls gets closer every night.
n14-expedition-note-family-ant = The floors hum with a dry skittering. The nest is deep.
n14-expedition-note-family-deathclaw = Whatever has claws that long lives at the bottom. Do not wake it.
n14-expedition-note-family-supermutant = Big green shapes patrol the halls. They hardly sleep.
n14-expedition-note-family-ghoul = The ones who stayed behind are not themselves any more. They shuffle and they glow.
n14-expedition-note-family-robot = The machines still run their old patrols and they do not know we are friends.
n14-expedition-note-family-raider = Armed strangers took the deep rooms. They watch every door.

n14-expedition-note-boss-generic = Something big waits in the last room.
n14-expedition-note-boss-wildlife = A huge old beast made its den in the last room. It is meaner than the rest.
n14-expedition-note-boss-mirelurk = The biggest shelled thing I ever saw sleeps in the last room.
n14-expedition-note-boss-nightstalker = The last room is dark and something huge hunts in it.
n14-expedition-note-boss-radscorpion = A giant queen scorpion guards the last room. Its sting is deadly.
n14-expedition-note-boss-ant = The queen of the nest sits in the last room.
n14-expedition-note-boss-deathclaw = A matriarch guards her young in the last room. Do not fight her in the open.
n14-expedition-note-boss-supermutant = A huge brute holds the last room and never backs down.
n14-expedition-note-boss-ghoul = It glows before it strikes. Get behind something solid when the light grows.
n14-expedition-note-boss-robot = The security machine in the last room locks the place down when it sees you.
n14-expedition-note-boss-raider = Their boss sits behind a pile of crates in the last room. Watch the doors.
