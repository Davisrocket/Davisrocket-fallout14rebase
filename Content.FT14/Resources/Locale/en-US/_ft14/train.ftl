# #Cythisiax Added - Wendover train region names and messages
train-region-wendover = Wendover
train-region-glowing-sea = The Glowing Sea
train-region-end-of-round = The War Zone
train-region-ride = the Train Ride
# #Cythisiax Added - the random towns, a branch line off Wendover
train-region-random-town = A random town
# #Cythisiax Added - the stop past the Glowing Sea
train-region-mohave = Mohave Valley
# #Cythisiax Added - the empty land a vertibird flies over between maps
train-region-open-wastes = The Open Wastes
# #Cythisiax Added - warning when a train is coming back in to Wendover
train-approaching-wendover = A train is approaching Wendover.
train-announcement-sender = Wendover Rail
# #Cythisiax Added - the countdown before a train pulls out, only heard on the train's own map
train-depart-countdown = The train will depart in { $seconds ->
    [60] one minute
    [30] thirty seconds
    [10] ten seconds
   *[other] {$seconds} seconds
}.
train-departing-now = The train is departing. Stand clear of the track.
train-depart-cancelled = The train's departure has been called off.
# #Cythisiax Added - said when the train pulls out of Wendover, naming where it's off to
train-leaving-wendover = The train is leaving Wendover towards { $place ->
    [WarZone] the War Zone
    [GlowingSea] the Glowing Sea
    [RandomTown] a random town
    [Mohave] Mohave Valley
   *[other] the next stop
}.

# #Cythisiax Added - Train panel in the admin Staff tab.
train-panel-title = Train
train-panel-war-zone = War Zone
train-panel-wendover = Wendover
train-panel-glowing-sea = Glowing Sea
train-panel-mohave = Mohave Valley
train-panel-random-town = A random town
train-panel-new-town = Go to a new town
train-panel-towns-left = {$count} towns left this round
train-panel-send = Send train here
train-panel-here = Train is here
train-panel-going = On its way
train-panel-load = Load the train
train-panel-checking = Checking where the train is...

# #Cythisiax Added - place names and the train's status line, used by the panel, schedule boards and commands
train-place-name = { $place ->
    [WarZone] the War Zone
    [Wendover] Wendover
    [RandomTown] a random town
    [Mohave] Mohave Valley
   *[other] the Glowing Sea
}
train-place-next-stop = the next stop
train-place-a-stop = a stop
train-status-jumping = Jumping
train-status-countdown = Leaving for {$place} in {$seconds} seconds
train-status-parked = Parked at {$place}
train-status-launching = Heading into the east tunnel for the round end
train-status-halted = Stopped on the line, heading to {$place}
train-status-ride = On the train ride, heading to {$place}
train-status-waiting = Waiting to pull out for {$place}
train-status-rolling = Rolling to {$place}

# #Cythisiax Added - what the train panel and trip commands say after a button press
train-trip-sent = {$train} is heading to {$place}
train-trip-already = {$train} is already at {$place} or on its way there
train-trip-no-station = {$train} cannot go, {$place} has no train station loaded
train-trip-no-towns = {$train} cannot go, every random town has been used this round
train-trip-countdown = {$train} leaves for {$place} in {$seconds} seconds
train-trip-busy = {$train} is mid jump, try again in a second
train-trip-no-train = No trains right now. Load one first.
train-panel-note-loaded = Train loaded in the west tunnel, it will park at Wendover shortly
train-panel-note-not-loaded = No train loaded. It's already out, or no train spawner is on the map
train-panel-no-train = No train right now. Load one to get started.
train-panel-sending = Sending...
train-panel-no-answer = No answer from the server yet.

# #Cythisiax Added - things on board the train
train-horn-pulled = You yank the horn cord.
train-horn-wait = The horn is still catching its breath.
train-board-no-train = No train is running right now.
train-board-status = [color=gold]Wendover Rail[/color] {$status}.
train-ticket-machine-price = A ticket costs {$price} caps. Use caps on it to buy one.
train-ticket-machine-short = You need {$price} caps in one stack for a ticket.
train-ticket-machine-sold = The machine clunks and spits out a ticket.
train-ticket-good = It's still good for a ride.
train-ticket-used = It's been punched and used up.
train-fare-door-examine = Boarding costs {$fare} caps. Hold a ticket, or have the caps on you, and walk in. Getting off is free.
train-fare-paid = You pay the {$fare} cap fare and get a punched ticket.
train-fare-needed = You need a ticket or {$fare} caps to board.
train-console-title = Conductor console
train-console-not-conductor = Only the conductor knows how to work this.
train-engine-broken = It's sparking and smoking. A wrench would get it going again.
train-engine-fine = The engine is chugging along fine.
train-engine-repaired = You get the engine running again.

# #Cythisiax Added - trouble out on the train ride
train-event-roadblock = Raiders have blocked the line ahead. The train is stopping. Smash the barricade to get moving.
train-event-roadblock-cleared = The line is clear.
train-event-roadblock-crew = The crew dug the line clear.
train-event-ghouls = Ferals on the track. The train is stopping, keep the doors shut.
train-event-ghouls-over = The track is clear of ferals.
train-event-engine = The engine just gave out. Someone get a wrench on the engine hatch in the conductor cab.
train-event-engine-fixed = The engine roars back to life.
train-event-engine-self-fixed = The crew got the engine going again.
train-event-dust = A dust storm is rolling over the line. The train is slowing down until it passes.
train-event-dust-over = The dust storm has passed. Back to full speed.
# #Cythisiax Added - boarding call after trouble on the ride
train-event-boarding = All aboard! The train pulls out in {$seconds} seconds.
train-event-boarding-last = Last call! Leaving in {$seconds} seconds, anyone still outside gets hauled aboard.
