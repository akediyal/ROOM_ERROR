#import "../style.typ": *

= ROOMFIT: Spatial Puzzle <roomfit>

ROOMFIT is a packing puzzle in the spirit of falling-block and suitcase-packing games, except that the pieces are furniture and the board is a small showroom platform sitting on a real table or floor. The goal is printed on every puzzle: *fit everything*.

== Flow

+ *Choose a brief.* All eight puzzles are listed and playable from the start (@fig-rf-levels).
+ *Find a surface.* The player aims at a table or the floor until a grid appears.
+ *Position the canvas.* The canvas follows the crosshair, facing the player. Pinch or −/+ changes its physical size, twist or ⟲ rotates it, and a readout shows the result, for example `CANVAS 0.62 × 0.50 M · 1 UNIT = 6.2 CM`.
+ *Play.* After CONFIRM the canvas is anchored and the player places pieces, walking around it as needed.
+ *Complete.* When every piece is placed and every client requirement is met, a "ROOM COMPLETE" report appears.

#figure(
  grid(columns: (1fr, 1fr), column-gutter: 14pt, align: bottom,
    box(width: 62%, framed(image("../assets/screenshots/device-roomfit-levels.png"))),
    box(width: 62%, framed(image("../assets/screenshots/render-roomfit-hud.png"))),
  ),
  caption: [Left: puzzle selection on the test phone. Right: the play HUD from the final code (editor render with a neutral backdrop instead of the camera image), showing score, status line, award pop-ups, tray card with footprint icon, and the ROTATE, TRANSFORM and PLACE buttons.],
) <fig-rf-levels>

== Canvas scaling

Levels are authored in logical units. RF-08, for example, is 10 by 9 units, and a sofa is 4 by 2. When the player picks the canvas size, the game derives a single metres-per-unit factor from the longer side:

$ s = "clamp"(L / max(W, D), 0.025 "m", 0.20 "m") $

where $L$ is the chosen physical length and $W times D$ the board size in units. That factor becomes the scale of one root transform, and *everything* on the canvas is built in units underneath it: the platform, the masking-tape border, the rulers and the scale plaque, the structural columns, every furniture model, its colliders, the cell highlights, award text and even the completion confetti. A canvas with $s = 2.5$ cm per unit is a dollhouse; one with $s = 20$ cm per unit is knee-high. The puzzle itself never changes, and no piece is ever resized on its own to make it fit. The plaque on the front of the platform states the current scale, for example `1 UNIT = 6.2 CM · SCALE 1:4.0` compared with the life-size catalogue.

== Placing pieces

The active piece is shown as a holographic *ghost* using our `RoomError/Ghost` shader (scan lines and a rim glow). The ghost sits on the cell under the crosshair, so the player aims by moving the phone; tapping a cell or dragging on the canvas pins the ghost to that cell until the crosshair moves to a different cell. The cells it would occupy are highlighted green or red, and the hint line names the problem (`OUTSIDE CANVAS`, `FIXTURE IN THE WAY`, `COLLISION`) or previews the bonus the placement would earn.

The rules are a simple occupancy grid. A placement is the piece, its state, a rotation in quarter turns and the cell under its *pivot*. Every state of a piece contains the same pivot cell, so a piece transforms in place around the point the player is aiming at. Placed pieces can be tapped to transform them where they stand, provided the new footprint has clearance, or picked back up into the tray. UNDO reverses the last place, transform or pick-up, and RESTART clears the canvas. MOVE CANVAS lifts the anchored canvas with all its pieces so it can be put down somewhere else, or re-aligned after ARCore loses track, without losing progress.

#figure(
  box(width: 76%, grid(columns: (1.12fr, 1fr), column-gutter: 12pt, align: bottom,
    framed(image("../assets/screenshots/render-roomfit-board.png")),
    framed(image("../assets/screenshots/render-roomfit-crouch.png")),
  )),
  caption: [The final puzzle (RF-08) nearly complete, rendered from the final code. Left: walking to the far corner shows the deployed Murphy bed, the chairladder in its ladder state, the extended sofa centipede and the unpacked recursive chairs. Right: crouching to table height to check a gap between the centipede and a column.],
) <fig-rf-board>

== Scoring

Scoring is meant to be readable at a glance. The contact ratio is the fraction of a piece's outer edges that touch the canvas border, a fixture or another piece.

#figure(
  caption: [ROOMFIT scoring rules.],
  data-table(
    columns: (1fr, auto, 2fr),
    align: (left, right, left),
    header: ([Award], [Points], [Condition]),
    [Placed], [+50], [Every valid placement],
    [Tight fit], [+100], [Contact ratio at least 60 %],
    [Perfect fit], [+250], [Contact ratio 100 % (fully enclosed), instead of tight fit],
    [Transform fit], [+200], [Placed or transformed in a non-default state with at least 60 % contact],
    [Room complete], [+1000], [All pieces placed and all requirements met],
    [Space used], [up to +500], [Proportional to the share of free cells that are filled],
  ),
)

Awards are stored with each piece, so undoing a placement also removes its points and the player cannot farm bonuses by placing and undoing. The completion report shows space used, tight, perfect and transform fits, undos, the score and a rating from C (acceptable) to S (spatially perfect). The best score per puzzle is saved on the phone.

== The eight puzzles

@tbl-puzzles lists the eight puzzles. We did not want to ship puzzles that might be impossible, so we wrote an exact solver (`Solver.cs`). It always fills the first empty cell in scan order, either by covering it with some piece in some state and rotation or by leaving it empty if the level has spare cells. This is a simple depth-first relative of exact-cover search @knuth2000 and it solves our largest puzzle quickly. We also used it in reverse while designing levels: a small generator places structural columns at random and keeps only layouts the solver can complete. For RF-03, RF-05, RF-06 and RF-07 we additionally required that the solver *fails* when transformations are disabled, which guarantees that the transforming furniture is part of the solution rather than decoration. Both properties are checked by the automated tests on every run.

#figure(
  caption: [ROOMFIT puzzles. "Transforms required" means our solver proved the puzzle cannot be solved with every piece in its default state.],
  data-table(
    columns: (auto, 1.6fr, auto, auto, 2fr),
    align: (left, left, center, center, left),
    header: ([ID], [Name], [Size], [Pieces], [Special rule]),
    [RF-01], [Orientation Day], [6 × 4], [6], [Exact fill with basic pieces],
    [RF-02], [Reception Area], [8 × 5], [9], [Four structural columns],
    [RF-03], [Storage Closet], [7 × 5], [7], [Transforms required (chairladders)],
    [RF-04], [Murphy's Law], [8 × 8], [9], [Bed must finish deployed],
    [RF-05], [The Long Meeting], [8 × 6], [12], [Transforms required (centipede, chairladder)],
    [RF-06], [Infinite Storage], [8 × 7], [10], [Drawer must finish open; transforms required],
    [RF-07], [Conjoined Lounge], [8 × 8], [13], [Two L-shaped sofas; transforms required],
    [RF-08], [Everything Fits Somewhere], [10 × 9], [11], [Bed deployed, drawer open, plant flourishing],
  ),
) <tbl-puzzles>
