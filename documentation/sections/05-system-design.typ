#import "../style.typ": *

= System Design <design>

== Layers

We split the code into a small number of layers (@fig-arch). The most important decision was to keep all game rules in a separate assembly, `RoomError.Logic`, that has no reference to the Unity engine at all. It knows about cells, footprints, oriented boxes and anomaly rounds, but nothing about cameras or AR. The Unity side (`RoomError.Runtime`) turns AR data into inputs for those rules and turns the results back into visuals, sound and UI.

#figure(
  include "../assets/diagrams/architecture.typ",
  caption: [Layers of the #roomerror() code. The game rules at the bottom have no engine dependency and are tested on their own.],
) <fig-arch>

This split paid off in practice. The rules could be tested in a plain .NET console program in a few milliseconds, the puzzle solver could run thousands of searches while we designed levels, and bugs in the rules never needed a phone to reproduce.

== Main parts

#figure(
  caption: [Main source files and their responsibilities (lines of code in the final repository).],
  data-table(
    columns: (auto, auto, 1fr),
    align: (left, right, left),
    header: ([Part], [Lines], [Responsibility]),
    [`Logic/`], [1,560], [Furniture catalogue, ROOMFIT board, scoring and undo, solver, level data, canvas scale, ROOM JAM boxes and session, ANOMALY session],
    [`ARServices`], [379], [Plane raycasts, floor and wall support tests, wall intersection, anchors, tracking and recalibration state, occlusion],
    [`AnchorFollower`], [75], [Keeps content on an ARCore anchor, smooths corrections, hides content while the anchor is not tracked],
    [`FurnitureBuilder`, `FurnitureView`, `MeshKit`], [936], [Procedural furniture models, per-state part poses, colliders, oriented boxes],
    [`RoomfitMode`, `BoardView`], [919], [ROOMFIT flow, canvas positioning, ghost preview, tray, completion report],
    [`JamMode`], [534], [ROOM JAM placement, validation, measurement line, scoring UI],
    [`AnomalyMode`, `AnomalyEnvironment`], [980], [ANOMALY rounds, spawning, applying and reverting anomalies, world-space environment],
    [`Game`, `Mode`, `UIKit`, `Sfx`, `PostFX`, others], [1,786], [Boot, title, mode lifecycle, UI toolkit, audio synthesis, post-processing, light estimation, input],
  ),
)

== Scene and lifecycle

The scene is intentionally simple: an AR Session, an XR Origin whose camera carries the camera background, light estimation and occlusion managers, a plane manager, a raycast manager, an anchor manager, one directional light, and a `Game` object. Everything else is created at runtime.

`Game` checks ARCore availability, watches the camera permission, shows the title screen and starts modes. Each mode is a `Mode` component on its own GameObject that owns its world content, UI and anchors. Leaving a mode destroys that object, which removes all of its content and releases its anchors, so modes never leak state into each other. The AR session itself keeps running the whole time, so the room is already being scanned while the player reads the menu.

== One furniture definition, three uses

Every piece of furniture is defined once in the logic layer as a list of *states*. Each state has a footprint (a set of grid cells) and a height in logical units, where one unit is one ROOMFIT cell and 25 cm at life size. That single definition is used for:

- ROOMFIT occupancy on the grid;
- ROOM JAM and ANOMALY collision, after splitting the footprint into rectangles and turning them into oriented boxes in metres;
- the colliders the player taps, and the rendered model, which an automated test checks against the footprint in every state.

Because all three uses read the same data, a piece cannot look one size and collide like another.
