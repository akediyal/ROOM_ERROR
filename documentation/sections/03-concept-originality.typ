#import "../style.typ": *

= Project Concept and Originality <concept>

== From room designer to game

The original proposal asked a simple question: what would this furniture look like in my room? #roomerror() keeps that question and adds pressure to it. Instead of one sofa, the player has to fit a specific set of pieces onto a canvas, or as many pieces as possible into a real room, or remember exactly where twelve objects stood. The AR features are the same ones a room designer needs; the difference is that the game cannot be played without using them properly.

== Tone and theme

The game presents itself as a mundane piece of corporate software called the "Spatial Furnishing System", with the tagline "Everything fits somewhere." Menus look like a catalogue: paper-coloured panels, a corporate blue, product codes such as `RE-CHR-0042`, measurement ticks and masking-tape borders. The furniture is just as ordinary at first. Then it starts doing things furniture should not do. A chair unfolds into a stepladder, a cabinet's single drawer slides out one and a half metres, a sofa thins out and grows extra segments with small scurrying legs, and in ANOMALY a chair that was across the room is suddenly closer.

We aimed for funny and slightly uneasy rather than scary. There are no jumpscares. The interface stays readable in ROOMFIT, gets more playful in ROOM JAM ("CAPACITY 112% (THIS IS FINE)"), and only in ANOMALY do signs and labels begin to corrupt.

== What the three modes have in common

#figure(
  caption: [The three modes and how each uses the real space.],
  data-table(
    columns: (auto, 1fr, 1fr),
    header: ([Mode], [Player goal], [What the real space does]),
    [ROOMFIT], [Fit every piece of a puzzle onto an anchored, resizable canvas.], [Holds the canvas still while the player walks around it to judge gaps from different sides.],
    [ROOM JAM], [Place as much furniture as possible in the actual room.], [Detected floor, tables and walls decide where furniture fits.],
    [ANOMALY], [Spot what changed after looking away.], [Furniture surrounds the player; the camera view decides when changes may happen.],
  ),
)

== What is original in our approach

We do not claim that AR furniture placement is new. What we think is our own contribution is the way we combined familiar pieces:

- *Transformable furniture as puzzle pieces.* Several pieces change their footprint shape, not only their size (a 2 by 2 chair becomes a 1 by 3 ladder). We proved with a solver that four of the eight puzzles cannot be finished without these transformations.
- *One scale factor for a whole AR puzzle.* Board, furniture, colliders, highlights and effects all live in logical units under one transform, so resizing the canvas never changes the puzzle.
- *The camera view as a game rule.* ANOMALY only changes objects the player cannot currently see, so turning around becomes part of the game.
- *Real geometry as the board.* In ROOM JAM, ARCore's understanding of the room (where it has found floor, where the walls are) directly defines legal moves.
