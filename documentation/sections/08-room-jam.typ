#import "../style.typ": *

= ROOM JAM: Real-Space Packing <jam>

ROOM JAM drops the artificial canvas. The player's actual room is the board, and the question is simply how much increasingly ridiculous furniture it can take.

== Life-size furniture

ROOM JAM uses the same furniture definitions as ROOMFIT at a fixed scale of 0.25 m per unit. A chair is 50 × 50 × 85 cm, a three-seat sofa is 1 m wide, a floor lamp is 1.6 m tall and the deployed Murphy bed is 1 × 1.75 m. These sizes are not catalogue-accurate, but they are believable next to real furniture, and they stay consistent: a piece in ROOM JAM is exactly a ROOMFIT piece at a different scale.

The player first sweeps the phone across the floor until about 1 m² has been detected, and can keep scanning while playing. Pieces then arrive one at a time. A card at the bottom shows the current piece with its product code, its size in metres, its tagline and point value, the next piece, and a "weirdness" meter.

== Checking a placement

Every frame, the preview of the current piece goes through the checks in @fig-jam-pipe. The preview is a ghost like in ROOMFIT, placed at the crosshair's hit point and turned to face the player.

#figure(
  include "../assets/diagrams/jam-pipeline.typ",
  caption: [Checks applied to the ROOM JAM preview every frame.],
) <fig-jam-pipe>

*Smoothing.* The raw raycast hit jumps whenever the crosshair crosses a plane edge or ARCore updates a plane. We ease the aim point towards the hit, keep it at the height of the surface it landed on, snap only when the surface or distance changes a lot, and ease the facing angle as well. The result is a preview that glides instead of jittering.

*Wall snapping.* If the piece comes within 55 cm of a detected wall, it rotates square to the wall (in 90° steps relative to the player's chosen rotation) and slides back until it is about 1 cm from it. This makes tidy, tight placements easy, which is how people actually arrange furniture.

*Floor support.* The piece's footprint is sampled at its corners, edge midpoints and centre. At least 72 % of the samples must lie inside the polygon of a tracked horizontal plane at the same height. Once a placement is valid it stays valid down to 62 %, so the preview does not flicker at the edge of the scanned area. Because ARCore does not detect floor underneath real furniture, this rule also stops the player from placing a virtual sofa through a real one.

*Walls.* No footprint corner may be more than 4 cm behind a detected wall. ARCore's wall polygons rarely reach the floor, so we treat each wall as floor-to-ceiling over the horizontal span it was detected.

*Other furniture.* The footprint is split into rectangles and each becomes a yaw-oriented box with a height range. Boxes are tested with the separating axis theorem @ericson2004. The height ranges mean a chair can go under a wall shelf, and a piece can be placed on a real table, which counts as an elevated, unusual placement.

== Wall-mounted pieces

Some pieces belong on walls: a floating shelf, a corporate painting, a vertical planter, a 13-hour clock and, late in a run, a wall-mounted chair. When the crosshair hits a vertical plane, the piece is turned to face out of the wall and hung at the height the player aims at, never lower than 15 cm above the floor. It must lie within the wall's detected span and must not collide with anything already placed. Floor pieces aimed at a wall, or wall pieces aimed at the floor, show a red preview with an explanation.

== Persistence

Each placed piece gets its own world anchor (@ar). The player can place something by one wall, walk to the other side of the room, place more, and come back to find the first piece where it was. Tapping a placed piece shows its catalogue entry and, for transformable furniture, a button to transform it in place after the same clearance checks.

#figure(
  box(width: 36%, framed(image("../assets/screenshots/render-jam-ghost.png"))),
  caption: [ROOM JAM HUD and placement ghost (editor render of the final code): score, pieces placed, floor claimed and capacity, the SKIP, UNDO and FINISH controls, and the green preview of the first delivery, a stacking chair.],
) <fig-jam>

== Scoring and the delivery queue

A placement scores the piece's catalogue value (from 60 for a plant up to 500 for the Murphy bed) plus bonuses: *tight placement* +100 when the gap to other furniture or to a wall is 10 cm or less, *unusual placement* +150 for floor furniture on a wall or a raised surface (or for furniture that should not exist at all), and *transformed* +120. A yellow dimension line with a centimetre label shows the gap to the nearest piece whenever it is under 60 cm, in the style of planning software.

The queue starts with a chair and a table and becomes stranger as the room fills: catalogue-normal pieces for the first three placements, odd ones (conference table, chairladder, recursive chair) until seven, absurd ones (conjoined sofa, centipede, infinite drawer, Murphy bed) until twelve, and after that the wall-mounted chair joins in. Older tiers still appear sometimes. The player starts with three skips and earns one more every five placements, can undo the last placement, and can finish at any time. The final report lists pieces placed, floor area claimed in m², tight and unusual placements, transformations and the score, followed by a rating that ends at "ROOM IS FULL. ROOM WAS ALWAYS FULL."
