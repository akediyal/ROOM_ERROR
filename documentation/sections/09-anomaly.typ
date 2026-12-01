#import "../style.typ": *

= ANOMALY: Spatial Observation <anomaly>

ANOMALY turns the room itself into a memory test. The player scans the room by turning around, the game furnishes it, and then something changes while the player is not looking.

== A round

@fig-an-cycle shows one round. After the survey (about 2 m² of floor), furniture is spawned on random points of the detected floor between 0.9 and 3.5 m from the player, at least 25 cm apart, fully supported and not through any wall. Among valid spots the game prefers the one furthest from existing pieces, so objects end up spread around the player and the whole room has to be checked. Every object carries a small catalogue tag with its product code and name.

#figure(
  include "../assets/diagrams/anomaly-cycle.typ",
  caption: [One ANOMALY round. The orange boxes show the two look-away behaviours.],
) <fig-an-cycle>

The player then sees *MEMORISE THE ROOM*, the number of objects present, and a countdown that ends with a large 5, 4, 3, 2, 1. A READY button skips ahead. When time is up, the rule engine (`AnomalySession`) chooses which objects to change and how. It weighs its choices towards objects that are currently out of view and towards anomaly types that were just unlocked.

== Changes happen only out of view

The key rule is that a change is applied to an object only while that object is outside the camera's view. Each frame the game tests the object's bounds, slightly enlarged, against the camera frustum. The screen tells the player "SURVEY COMPLETE. PLEASE TURN AROUND." and the change is applied as soon as the target has left the view. If the player keeps watching for 9 seconds, the virtual fluorescent lights flicker, the screen briefly goes dark and the change happens during the blackout. Either way the player never sees an object move.

The *approaching* anomaly uses the same idea during the search phase. Every time the object leaves the view it moves 35 % of the way towards the player (never closer than 70 cm) and turns to face them, up to three times.

== Rounds and anomaly types

#figure(
  caption: [ANOMALY progression over six rounds.],
  data-table(
    columns: (auto, auto, auto, auto, 1fr),
    align: (center, center, center, center, left),
    header: ([Round], [Objects], [Changes], [Memorise], [Newly unlocked anomaly types]),
    [1], [5], [1], [24 s], [moved, rotated, vanished],
    [2], [6], [1], [22 s], [grew, shrank, duplicated],
    [3], [7], [1], [20 s], [transformed (drawer opens, bed deploys, plant grows, chair becomes a ladder), upside down],
    [4], [8], [2], [18 s], [approaching, levitating, swapped with another object],
    [5], [9], [2], [16 s], [none new],
    [6], [10], [3], [15 s], [none new],
  ),
)

Some types only make sense for some objects, and the rules respect that: plants and lamps are never "rotated" because the change would be invisible, only transformable furniture can transform, and a swap always involves two different kinds of furniture. If an object vanishes, its collider stays in place, so "if something is missing, tap where it was" works.

== Search and scoring

The player taps the object they think has changed. A correct tap scores 300 points plus a time bonus of up to 400 that shrinks to zero over 45 seconds; the object then glitches back to its original state and a short message explains what was wrong ("IT WAS GETTING CLOSER."). A wrong tap costs 75 points and counts as a strike. Three strikes, 75 seconds without finding everything, or giving up ends the round, and any missed changes are shown in red with a label before the room is reset. Clearing a round adds a bonus of 250 points times the round number. The final observation report lists anomalies found and missed, false reports, the average response time and the score.

== One anchor for the whole room

In ANOMALY, spatial drift is especially dangerous: if one object shifted on its own because of an anchor correction, it would look exactly like an anomaly. We therefore attach all furniture and all environment props to a single *room anchor* created at the player's starting point. If ARCore corrects its map, the whole room moves together and the relative positions, which are what the player memorises, stay exact. If the room anchor stops being tracked, the furniture is hidden, the round pauses, and the game asks the player to point at where the furniture was.

== Making the room wrong

We wanted ANOMALY to feel like "my room has become wrong" rather than "my camera has a filter". Most of the effect is therefore in world space and changes as the player walks around:

- floating fluorescent ceiling panels with a soft halo and a spatial hum, which flicker more often in later rounds;
- hazard tape marking an aisle on the floor, an "AISLE 0" stencil and a YOU ARE HERE ring at the starting point;
- corporate signs placed on detected walls ("PLEASE REMAIN IN THE SHOWROOM", "ALL ITEMS ARE WHERE THEY WERE"), whose text starts to corrupt from round 3;
- dust particles and low fog sheets that thicken with each round;
- from round 3, impossible props: a chair on the ceiling, a door frame to nowhere under an EXIT sign, a sofa sinking into the floor, a stack of chairs taller than the room.

The screen-space part is deliberately small: URP post-processing adds a slight colour drift, vignette and grain that grow with the round number, plus brief chromatic glitches when a search starts or an anomaly is found (@fig-an-fx).

#figure(
  box(width: 86%, grid(columns: (1fr, 1fr, 1fr), column-gutter: 10pt, align: bottom,
    framed(image("../assets/screenshots/render-anomaly-nofx.png")),
    framed(image("../assets/screenshots/render-anomaly-fx.png")),
    framed(image("../assets/screenshots/render-anomaly-ceiling.png")),
  )),
  caption: [ANOMALY environment, editor renders of the final code. Left: late-round scene without post-processing, with the YOU ARE HERE sign, catalogue tags and floor tape. Middle: the same view with the round's post-processing; the sign already reads "YOU AЯE HERE". Right: looking up at a fluorescent panel and the door frame to nowhere.],
) <fig-an-fx>
