#import "../style.typ": *

= Furniture and Interaction Design <furniture>

== The catalogue

The game has 21 kinds of furniture. Six are catalogue-normal (stacking chair, three-seat sofa, meeting table, low cabinet, floor lamp, office plant), four are oddly proportioned (a single-file conference table five units long, an L-shaped conjoined sofa, an executive chair with an eleven-unit back, an oversized lamp), six transform, and five hang on walls (floating shelf, painting, vertical planter, 13-hour clock, wall-mounted chair). Every piece has a product code, a name, a tagline ("Contains its own smaller selves.") and a point value for ROOM JAM.

#figure(
  caption: [Transformable furniture. Footprints are in grid units; the shape change, not just the size change, is what makes these pieces useful in puzzles.],
  data-table(
    columns: (auto, auto, auto, 1fr),
    header: ([Piece], [State A], [State B], [What happens]),
    [Chairladder], [Chair 2 × 2], [Ladder 1 × 3], [Legs telescope into rails, the seat rises to become the platform, steps pop out one at a time.],
    [Murphy bed], [Stowed 4 × 1], [Deployed 4 × 7], [The bed swings down on a hinge, then its legs unfold. Its underside doubles as cabinet doors.],
    [Sofa centipede], [Short 3 × 2], [Long 7 × 1], [The sofa thins out and gains four segments, each with small legs that wiggle as it extends.],
    [Infinite drawer], [Closed 3 × 1], [Open T-shape], [Six nested drawer segments slide out in sequence, 1.5 m at life size.],
    [Recursive chair], [Packed 2 × 2], [Unpacked 4 × 1], [Three smaller copies hop off the seat and line up beside a shrinking original.],
    [Suspicious plant], [Dormant 1 × 1], [Flourishing 2 × 2], [The stalk shoots up to nearly two metres at life size and the leaves spread out.],
  ),
)

#figure(
  box(width: 86%, grid(columns: (1fr, 1fr, 1fr), column-gutter: 10pt, align: bottom,
    framed(image("../assets/screenshots/render-tall-chair.png")),
    framed(image("../assets/screenshots/render-centipede-bed.png")),
    framed(image("../assets/screenshots/render-recursive-chair.png")),
  )),
  caption: [Pieces from the catalogue lineup (editor renders of the final code). Left: the executive chair with its extended back next to the floor lamp. Middle: the sofa centipede, short and long, with the Murphy bed. Right: the recursive chair packed (its smaller copies stacked on the seat) and unpacked.],
) <fig-furniture>

== How models and transformations are built

We did not use imported 3D models. Each piece is assembled in code from a few primitives: boxes with chamfered edges (which catch highlights and look like manufactured products), cylinders, cones and spheres, using a fixed catalogue palette. One material is created per colour and reused, which keeps draw calls cheap.

A transformation is a set of *part poses*. Every moving part (a leg, a seat, a drawer segment, a whole nested chair) stores a local position, rotation and scale for each state of the piece. Switching state interpolates every part between its two poses, with its own delay and duration so the parts move in sequence. Parts can follow an arc (the recursive chairs hop), overshoot and settle (the bed bounces slightly as it lands), or wiggle (the centipede's legs). Parts that exist in only one state scale from or to zero. This approach needed no animation assets and was easy to adjust.

Collision uses simplified geometry. Each piece gets one box collider per rectangle of its current footprint, rebuilt when the state changes; these are used for tapping. ROOM JAM and ANOMALY use the same rectangles as oriented boxes in metres. An edit-mode test builds every piece in every state and checks that its rendered bounds stay within its footprint (with a small tolerance for handles and cushions) and do not exceed its height. This test caught three real mismatches during development.

== Controls

The phone is the main controller: players walk, crouch and turn to aim and to inspect. Touch input only adds what movement cannot do, and all main buttons are in the bottom third of the screen so the game can be played with one hand.

#figure(
  caption: [Controls in the three modes.],
  data-table(
    columns: (auto, 1fr, 1fr, 1fr),
    header: ([Action], [ROOMFIT], [ROOM JAM], [ANOMALY]),
    [Aim], [Crosshair at screen centre], [Crosshair at screen centre], [Look around],
    [Fine aim], [Tap or drag on the canvas], [], [],
    [Place], [#ui[PLACE]], [#ui[PLACE]], [],
    [Rotate], [#ui[ROTATE] (90°) or two-finger twist], [#ui[ROTATE] (45°) or free twist], [],
    [Transform], [Button with verb, e.g. #ui[DEPLOY BED]], [Same], [],
    [Placed piece], [Tap: transform in place or pick up], [Tap: transform in place], [Tap: report an anomaly],
    [Canvas], [Pinch or −/+, ⟲, #ui[MOVE CANVAS]], [], [],
    [Other], [#ui[UNDO], #ui[RESTART], tray ◀ ▶], [#ui[SKIP], #ui[UNDO], #ui[FINISH]], [#ui[READY], give up],
  ),
)

Taps are only treated as world taps when they do not land on UI and the finger has not moved, so a slightly sloppy press on a button never places furniture by accident.
