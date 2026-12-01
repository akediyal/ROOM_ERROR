# ROOM//ERROR

**SPATIAL FURNISHING SYSTEM** — *"Everything fits somewhere."*

A markerless AR game for Android about ordinary showroom furniture that behaves incorrectly.
It starts out looking like slightly outdated corporate furniture-planning software. Then a
drawer opens two metres, a sofa grows legs, and the chair you were looking at is closer
than it was.

> **ROOM//ERROR prioritises believable spatial gameplay over realistic furniture simulation.**
> Furniture is approximately the right size for your room, follows consistent spatial rules,
> and collides with simple boxes and grid cells. It is not an interior-design simulator.

APK: `Builds/ROOM_ERROR.apk` (see [Install](#apk-installation)).

---

## Contents

1. [Course context](#course-context)
2. [Concept](#concept)
3. [Technology stack and why](#technology-stack)
4. [Game modes](#game-modes)
5. [Controls](#controls)
6. [AR features](#ar-features)
7. [Furniture system](#furniture-system)
8. [ROOMFIT scaling system](#roomfit-scaling-system)
9. [ROOM JAM spatial behaviour](#room-jam-spatial-behaviour)
10. [ANOMALY system](#anomaly-system)
11. [Architecture](#architecture)
12. [Build instructions](#build-instructions)
13. [APK installation](#apk-installation)
14. [Requirements](#androidarcore-requirements)
15. [Assets, credits, licences](#assets-credits-and-licences)
16. [Testing: what was tested, what was not](#testing)
17. [Known limitations](#known-limitations)
18. [Autonomous decisions](#autonomous-decisions)

---

## Course context

Course-end AR/VR project (team of three). The submitted proposal was:

> **AR Interactive Room Designer** — a markerless AR application developed using Unity, C#, and
> AR Foundation, where users can place and arrange virtual 3D furniture in their surroundings to
> visualise room layouts.

ROOM//ERROR is the game-oriented evolution of that proposal. It still demonstrates everything the
proposal promised — markerless AR, plane detection, raycast placement, anchored furniture you can
walk around, arrangement of furniture in the real room — and then builds three games on top of it.

## Concept

The visual language is a mundane, trustworthy catalogue/planning tool: paper-white panels, a
corporate blue, product codes (`RE-CHR-0042`), measurement ticks, masking-tape boundaries,
showroom plaques. As the game goes on, that language is corrupted *slightly*: duplicated words,
look-alike glyphs, impossible product codes (`RE-CAB-∞`), signs that disagree with the room.

| Mode | Strangeness |
|---|---|
| ROOMFIT | Clean and readable. The furniture is strange; the interface is not. |
| ROOM JAM | Playful. Capacity readouts exceed 100% ("THIS IS FINE"). The catalogue runs out of sensible items. |
| ANOMALY | Liminal. Floating fluorescent panels hum, signs glitch, fog gathers, a chair appears on the ceiling. Never jumpscares. |

## Technology stack

| | |
|---|---|
| Engine | **Unity 6000.6.11f1** (Unity 6.6), URP 17.6 |
| AR | **AR Foundation 6.7.1 + Google ARCore XR Plug-in 6.7.1** |
| Language | C# 9 |
| Input | Input System 1.20 (EnhancedTouch) |
| Android | IL2CPP, ARM64, OpenGL ES 3, min SDK 29 (Android 10), portrait |
| Logic tests | .NET 11 console harness (outside Unity) + Unity Test Framework 1.8 (EditMode + PlayMode) |

**Why this stack.** The proposal names Unity + C# + AR Foundation, and on inspection it was also the
most practical choice on this machine: Unity 6000.6.11f1 with Android Build Support (bundled SDK,
NDK and OpenJDK) was installed, and the team's earlier experiments (`Exp04`–`Exp06`) had already
produced working AR Foundation 6.7 APKs with this exact editor. That made a fully headless,
reproducible build feasible (`-batchmode -executeMethod`), and it gives the game URP lighting and
shadows, a physics raycaster for tapping furniture, audio with spatialisation, and AR Foundation's
plane detection, raycasts, anchors, light estimation and depth occlusion. A native Kotlin/SceneView
path was considered but would have meant re-creating rendering, animation and audio tooling for no
gain in AR capability. No departure from the proposal's stack was needed.

## Game modes

All three modes are available immediately from the title screen. There is no unlocking.

### MODE 01 — ROOMFIT (spatial puzzle)

1. Choose one of **8 puzzles** (all unlocked).
2. Aim at a table or floor until a grid appears.
3. Position the showroom canvas, **resize it** (pinch or −/+; roughly 15 cm to 2 m depending on the puzzle) and rotate it; confirm to anchor it.
4. **Fit everything.** The active piece shows a holographic preview that is **green** (valid) or
   **red** (with a reason: *OUTSIDE CANVAS / FIXTURE IN THE WAY / COLLISION*). Cells it will occupy
   are highlighted on the canvas, and the preview names the bonus you'd get (*TIGHT FIT*, …).
5. Walk around the canvas — gaps that are hard to judge from one side are obvious from another.

Scoring: placement +50, **TIGHT FIT +100** (≥60% of the piece's perimeter touching walls, fixtures or
furniture), **PERFECT FIT +250** (fully enclosed), **TRANSFORM FIT +200** (tight while transformed),
**ROOM COMPLETE +1000** plus up to +500 for space used. The completion report shows SPACE USED,
TIGHT/PERFECT/TRANSFORM FITS, UNDOS, SCORE and a RATING (C → S). Best scores are saved locally.

| # | Puzzle | Canvas | Teaches |
|---|---|---|---|
| RF-01 | Orientation Day | 6×4 | Exact fill, basic pieces |
| RF-02 | Reception Area | 8×5 | Working around structural columns |
| RF-03 | Storage Closet | 7×5 | **Chairladder required** (chairs don't fit; ladders do) |
| RF-04 | Murphy's Law | 8×8 | Client requirement: **bed must finish deployed** — reserve clearance |
| RF-05 | The Long Meeting | 8×6 | **Sofa Centipede + Chairladder required** |
| RF-06 | Infinite Storage | 8×7 | **Drawer must finish open** + recursive chairs required |
| RF-07 | Conjoined Lounge | 8×8 | Two L-shaped conjoined sofas, 63 of 64 cells |
| RF-08 | Everything Fits Somewhere | 10×9 | Bed deployed, drawer open, plant flourishing — everything |

Every puzzle is **proven solvable** by an exact solver in the test suite, and RF-03/05/06/07 are
**proven unsolvable without transforming furniture**, so transformations are genuinely part of the
puzzle rather than decoration.

### MODE 02 — ROOM JAM (real-space packing)

The room itself is the board. Scan ~1 m² of floor, then furniture arrives one piece at a time at
**life size** (a chair is 50×50×85 cm; a sofa is 1 m wide). Walk around your real room, find space,
place it. Place something by the door, walk to the window, place something else, come back — it is
still where you left it (each piece has its own AR anchor attached to the plane it sits on).

- Floor pieces must be **supported by detected floor** (≥72% of sample points over a detected plane
  polygon at that height). Because ARCore does not detect floor *under* real furniture, this
  naturally stops you placing a virtual sofa through your real one.
- Pieces **cannot penetrate detected walls**, and **snap flush against a wall** when brought near one.
- Pieces collide with each other (oriented boxes, 3D: you can put a chair *under* a wall shelf).
- **Wall pieces** (shelf, painting, vertical plant, 13-hour clock, and eventually a wall-mounted chair)
  attach to detected vertical planes at the height you aim at.
- You can place furniture on **tables and other raised surfaces** (unusual placement bonus).
- A planning-software **dimension line** shows the gap to the nearest piece in centimetres.
- Scoring: piece value, **TIGHT PLACEMENT** (≤10 cm from furniture or wall) +100, **UNUSUAL PLACEMENT**
  (floor furniture on a wall or a raised surface, or furniture that shouldn't exist) +150,
  **TRANSFORMED** +120.
- The queue escalates from catalogue-normal → odd → absurd → wall-mounted chair.
- **SKIP** (3 to start, +1 every 5 placements), **UNDO** the last placement, **FINISH** any time
  (and KEEP GOING after the report).

### MODE 03 — ANOMALY (spatial observation)

Scan the room by turning around. Furniture is anchored all around you at life size, deliberately
spread so you have to turn to see it all.

```
MEMORISE THE ROOM
6 OBJECTS PRESENT
        5 4 3 2 1
SURVEY COMPLETE. PLEASE TURN AROUND.
SOMETHING IS DIFFERENT.
```

Changes are applied **only to objects outside the camera's view** (frustum test against each
object's bounds). If you refuse to look away for 9 s, the fluorescent lights flicker and the room
changes in the dark. Tap the changed object; if something vanished, **tap where it was** (its
collider remains). Three wrong taps fail the round.

Six rounds, 5 → 10 objects, 1 → 3 simultaneous anomalies. Anomaly types unlock as you go:

| Round | New anomaly types |
|---|---|
| 1 | moved, rotated, vanished |
| 2 | grew, shrank, **duplicated** ("turn away, turn back: two chairs") |
| 3 | **transformed** (drawer opened, bed deployed, plant grew, chair became ladder), upside down |
| 4+ | **approached** (each time you look away it moves closer and turns to face you, up to 3 times), levitating, swapped |

Rotationally symmetric objects (plants, lamps) are never "rotated"; only transformable furniture
"transforms". The round report gives found / missed and the final OBSERVATION REPORT includes
average response time and false reports.

## Controls

The **phone is the camera controller** — walk, crouch, lean and turn. Touch only complements it.
All primary buttons sit in the bottom third for one-handed use.

| Action | ROOMFIT | ROOM JAM | ANOMALY |
|---|---|---|---|
| Aim | Crosshair at screen centre (move the phone) | Crosshair | — |
| Fine aim | Tap a cell / drag on the canvas | — | — |
| Place | **PLACE** | **PLACE** | — |
| Rotate | ROTATE (90°) or two-finger twist | ROTATE (45°) or twist (free) | — |
| Transform active piece | TRANSFORM (button shows verb: *UNFOLD LADDER*, *DEPLOY BED*, …) | TRANSFORM | — |
| Placed piece | Tap it → transform in place / pick up | Tap it → transform in place | Tap = report anomaly |
| Canvas size | Pinch or −/+ (before confirming) | — | — |
| Other | ◀ ▶ cycle tray, UNDO, RESTART | SKIP, UNDO, FINISH | READY, I CANNOT FIND IT |

## AR features

| Feature | Use | Fallback |
|---|---|---|
| Horizontal plane detection | All modes: floors, tables | Required |
| Vertical plane detection | ROOM JAM wall pieces, wall collision and snapping; ANOMALY signage | Wall pieces can be skipped; free-standing signs used |
| Raycasts against plane polygons | Placement reticle/crosshair | — |
| Plane-attached anchors (`ARAnchorManager.AttachAnchor`) | ROOMFIT canvas, every ROOM JAM piece, every ANOMALY piece | Free `ARAnchor` |
| Light estimation (ARCore Environmental HDR) | Main light direction/intensity/colour and ambient spherical harmonics | Ambient intensity only, or fixed light |
| Shadows on real surfaces | Custom plane shader catches real-time shadows from virtual furniture | — |
| Environment depth occlusion (`AROcclusionManager`) | ROOM JAM and ANOMALY (real objects hide virtual ones) | Off automatically if unsupported; toggle on title screen; off in ROOMFIT (tabletop dioramas) |
| Tracking state | Banner with the specific reason (too fast, too dark, relocalising, …); ANOMALY timers pause | — |
| Camera permission | Explained in-app with a re-request button if denied | — |
| ARCore availability | Checked at boot; clear message on unsupported devices | — |

No LiDAR or depth sensor is required.

## Furniture system

All furniture is built procedurally from chamfered boxes, cylinders, frustums and spheres in a
consistent catalogue palette (`FurnitureBuilder.cs`). Every piece is authored in **logical units**
(1 unit = 1 ROOMFIT cell = 25 cm at life size), faces +Z, and has one or more **states**, each with
a footprint (set of cells) and a height. The same definition drives the puzzle grid, the real-room
collision boxes, the colliders you tap, and the rendered model; an EditMode test builds every model
in every state and asserts it matches its footprint.

Transformations are **part poses**: every moving part stores a local pose per state, and changing
state interpolates parts with staggered timing, hinges, hops and overshoot — plus a synthesised
sound that is far too serious.

| Piece | States (footprint, units) | Behaviour |
|---|---|---|
| Chair, Sofa, Table, Cabinet, Lamp, Plant | 2×2, 4×2, 3×2, 2×1, 1×1, 1×1 | Catalogue normal |
| Conference table (single-file) | 5×1 | The I-piece |
| Conjoined sofa | L-shape (12 cells) | Two sofas, one decision |
| Executive chair (extended) / Oversized lamp | 2×2, 11 / 15 units tall | Absurd height |
| **CHAIRLADDER** | CHAIR 2×2 ↔ LADDER 1×3 | Legs telescope into rails, seat becomes the platform, steps pop out one by one |
| **MURPHY BED** | STOWED 4×1 ↔ DEPLOYED 4×7 | Bed swings down on a hydraulic hinge, then its legs unfold |
| **SOFA CENTIPEDE** | SHORT 3×2 ↔ LONG 7×1 | Thins and extends, gaining segments and many scurrying little legs |
| **INFINITE DRAWER** | CLOSED 3×1 ↔ OPEN T-shape (3×1 + 1×6) | Six telescoping drawer segments with industrial clunks |
| Recursive chair | PACKED 2×2 ↔ UNPACKED 4×1 | Contains three smaller copies of itself; they hop out in a row |
| Suspicious plant | DORMANT 1×1 ↔ FLOURISHING 2×2 | Grows to two metres |
| Wall shelf, painting, vertical plant, 13-hour clock, wall-mounted chair | wall-mounted | ROOM JAM walls |

## ROOMFIT scaling system

Levels are authored in units (e.g. a 10×9 canvas, a 4×2 sofa). When you set the canvas size, the
game derives **one uniform metres-per-unit factor** (`CanvasScale`, clamped 2.5–20 cm per unit) and
applies it as the scale of a single root transform. Under that root, *everything* is in units: the
platform, the tape boundary, rulers and plaque, fixtures, furniture models, colliders, cell
highlights, award text and confetti. A small canvas makes a dollhouse; a large one makes a
knee-high showroom; the puzzle is identical. No piece is ever individually resized to fit. The plaque
on the platform states the scale: `1 UNIT = 6.2 CM · SCALE 1:4.0`.

## ROOM JAM spatial behaviour

- Furniture uses the fixed life-size factor (0.25 m per unit), so ROOMFIT pieces and ROOM JAM pieces
  are the same objects at different scales.
- Collision: each state's footprint is decomposed into rectangles → yaw-oriented boxes in metres with
  a height range → SAT overlap test. The same boxes measure gaps for TIGHT PLACEMENT and the dimension
  line.
- Rules applied consistently: floor items must be supported by detected floor polygons; detected
  walls are treated as floor-to-ceiling over the horizontal span ARCore detected; wall items must be
  within that span.

## ANOMALY system

- Pure rule engine (`AnomalySession`): rounds, unlocks, weighted anomaly choice that prefers objects
  currently unseen, look-away application, 9 s blackout fallback, creep tracking, tap judgement,
  strikes, scoring.
- Presentation (`AnomalyMode`): spawns furniture on random points of detected floor polygons around the
  player (0.9–3.5 m, ≥25 cm apart, not through walls), applies changes in world space, reverts them
  with a glitch when found, reveals missed ones in red.
- World-space environment (`AnomalyEnvironment`): fluorescent panels floating at ceiling height with
  **spatial hum** and flicker; hazard-tape aisle and stencils on the floor; a YOU ARE HERE ring;
  corporate signs on detected walls whose text corrupts in later rounds; dust motes and low fog;
  impossible props from round 3 (a chair on the ceiling, a door to nowhere under an EXIT sign, a sofa
  sinking into the floor, a chair stack taller than the room). Walking around changes your view of all
  of it.
- Screen-space seasoning (restrained): URP vignette, colour drift, grain, brief chromatic glitch pulses.

## Architecture

```
Assets/RoomError/
  Logic/        Engine-independent rules (no UnityEngine): Furniture catalogue, Board + Roomfit session,
                Solver, Levels, CanvasScale, RoomJam (Box SAT, JamSession), Anomaly (AnomalySession)
  Runtime/      Game (boot, title, modes), Mode base, RoomfitMode + BoardView, JamMode,
                AnomalyMode + AnomalyEnvironment, ARServices (raycasts, plane support, walls, anchors,
                occlusion, visibility), LightEstimator, FurnitureBuilder + FurnitureView (models, part
                poses, colliders, boxes), MeshKit, Palette, Sprites, Sfx (audio synthesis), UIKit, PostFX
  Shaders/      RoomError/Unlit, RoomError/Ghost (holographic preview), RoomError/ARPlane (grid + shadow catcher)
  Editor/       RoomErrorSetup: generates scene, prefab, materials, icon, player/URP settings; builds the APK
  Tests/Editor  NUnit EditMode tests (rules + model/footprint consistency)
  Tests/Play    PlayMode smoke tests (boot, all modes, full ROOMFIT puzzles through the real mode code)
LogicTests/     dotnet harness: runs the same rule checks outside Unity; level generator
```

Design choices: rules are plain C# so they can be tested in milliseconds; the scene, materials and
prefab are generated by code so the project builds headlessly and nothing depends on hand-edited
scene files; UI is built in code (uGUI) in one consistent style.

## Build instructions

Requirements: Unity **6000.6.11f1** with Android Build Support (SDK/NDK/OpenJDK modules).

Headless (what was used to produce the APK):

```powershell
& "<Unity 6000.6.11f1>\Editor\Unity.exe" -batchmode -quit -projectPath . -buildTarget Android -executeMethod RoomError.EditorTools.RoomErrorSetup.CI -logFile Logs/build.log
```

`CI` = `Setup` (regenerates scene/prefab/materials/settings) + `BuildAndroid` → `Builds/ROOM_ERROR.apk`.
In the editor the same actions are under the **ROOM ERROR** menu.

Tests:

```powershell
dotnet run --project LogicTests
```

```powershell
& "<Unity>\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode.xml
```

```powershell
& "<Unity>\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode.xml
```

## APK installation

1. Enable *Developer options → USB debugging* (or allow installs from unknown sources).
2. `adb install -r Builds/ROOM_ERROR.apk` (or copy the APK to the phone and open it).
3. If prompted, install/update **Google Play Services for AR**.
4. Grant camera permission. Play in a well-lit room with some floor visible.

## Android/ARCore requirements

- ARCore-supported Android phone ([list](https://developers.google.com/ar/devices)), Android 10+ (API 29), 64-bit (ARM64).
- Google Play Services for AR installed (the app prompts).
- Depth occlusion is used only on devices that support the ARCore Depth API; everything else works without it.
- OpenGL ES 3.

## Assets, credits and licences

- **All 3D models, textures, icons, UI sprites and sounds are generated procedurally by the game's own
  code** (`FurnitureBuilder`, `MeshKit`, `Sprites`, `Sfx`, `RoomErrorSetup.CreateIcon`). No third-party
  art or audio assets are included.
- Font: Unity's built-in `LegacyRuntime.ttf`, shipped with the engine.
- Unity packages (AR Foundation, ARCore XR Plug-in, URP, Input System, uGUI, Test Framework) under the
  Unity Companion License.
- No Backrooms (or any other franchise) assets, names or audio are used. All branding is original.

## Testing

### What was actually tested (automated, on the development PC)

| Suite | Count | Result | Covers |
|---|---|---|---|
| `LogicTests` (dotnet, outside Unity) | 29 checks | **29/29 pass** | footprints/rotation/pivots, board bounds & collision, contact ratio, scoring, undo/pick-up id stability, transform clearance, completion & requirements, **every puzzle solvable**, **RF-03/05/06/07 unsolvable without transforms**, canvas scaling, cell mapping, oriented-box overlap & gaps, ROOM JAM queue/rerolls/scoring/undo, anomaly unlocks, applicability, look-away, blackout, taps & strikes, creeping, six-round session |
| Unity EditMode | 50 tests | **50/50 pass** | the same 29 rule checks inside Unity + a model/footprint consistency test for all 21 furniture kinds in every state (rendered bounds must match logical footprint and height) |
| Unity PlayMode | 9 tests | **9/9 pass** | boots the real `Main` scene; opens every mode and returns; **plays RF-01 and RF-08 to completion through `RoomfitMode`** using solver solutions (ghosts, placement, scoring, transforms, report UI, one view per piece in the right state); transform-in-place / undo / pick-up / restart; ROOM JAM play UI, skip, transform, summary; ANOMALY setup, environment escalation through round 6, blackout; four capture tests that render reference images |
| Android build | — | **succeeds headlessly** | `RoomErrorSetup.CI`: IL2CPP ARM64 APK, ~37 MB |

The automated tests caught and drove fixes for real bugs, including: parts hidden in a base state being
visible (ladder steps on the chair), three models rendering outside their collision footprints, the
boot sequence replacing an already-started mode, and `AROcclusionManager` throwing when toggled.

Reference renders (editor, neutral backdrop instead of a camera feed) are in `docs/screenshots/`:

| | | |
|---|---|---|
| ![title](docs/screenshots/title.png) | ![board](docs/screenshots/roomfit_board.png) | ![hud](docs/screenshots/roomfit_hud.png) |
| ![anomaly](docs/screenshots/anomaly.png) | ![jam](docs/screenshots/jam_ghost.png) | ![recursive](docs/screenshots/recursive_chair.png) |

### What could NOT be tested

**No Android device was connected over ADB during development**, so nothing was run on a phone.
The following therefore still need human verification on an ARCore device:

- AR session start, ARCore install/update prompt, camera-permission flow.
- Plane detection quality, raycast placement, and whether anchored content stays put while walking
  around it, leaving the room and coming back (the core "AR is the world" requirement).
- Tracking-loss banner and recovery.
- Light estimation and shadow appearance on real floors; depth occlusion on Depth-API devices.
- Touch: crosshair aiming, tap/drag to pin a cell, pinch-resize, two-finger twist.
- ROOM JAM floor-support, wall snapping/collision and wall-mounted pieces on real walls.
- ANOMALY look-away timing in a real room, spawn spacing, readability of world-space signage.
- Audio playback, spatial hum, volume balance.
- Frame rate, thermal behaviour and memory on a mid-range phone.

**Suggested on-device checklist (≈15 min):** install → grant camera → ROOMFIT RF-01 on a table:
resize the canvas, walk all the way around it, crouch to look under the table, complete the puzzle →
RF-04: deploy the bed in place → ROOM JAM: place a chair by one wall, walk to the far side, place a
sofa, return and confirm the chair is still there; try a painting on a wall; skip; undo → ANOMALY:
play two rounds, turn away and check the change only happens out of view → cover the camera to force
tracking loss and confirm the banner and recovery.

## Known limitations

- **Field test (OnePlus CPH2767, Android 17, ARCore 1.57, dim light, glossy marble floor):** ARCore's tracker
  repeatedly corrected/reset its pose (one jump every ~3–20 s, with occasional "insufficient light/features"),
  discarding detected planes. The team's earlier AR Foundation experiment (Exp04) showed the same jumping on
  the same phone, so this is ARCore on that device/environment, not game code. The game now handles it:
  furniture hides while its anchor is untracked, stale planes are ignored, a RECALIBRATING banner appears,
  ANOMALY pauses, and ROOMFIT's MOVE CANVAS re-places the board with progress kept. Test in good light over a
  matte, textured floor, and on more than one phone.

- Depends on ARCore plane detection: very plain/glossy floors and white walls detect slowly or not at all.
- Real-room collision is approximate by design: floor pieces need detected floor beneath them (which
  usually excludes real furniture), and walls are treated as floor-to-ceiling over their detected
  horizontal span, so open doorways inside a detected wall span count as wall.
- Depth occlusion only on devices with the ARCore Depth API; it can be noisy at edges. Off in ROOMFIT.
- ANOMALY "look-away" uses the camera frustum, not occlusion: an object hidden behind a real pillar but
  inside the view counts as visible (the 9 s lights-flicker fallback covers this).
- Anchors and scores are per session/local; there is no persistent or cloud anchor support, so a room
  is not restored after the app is closed.
- Portrait only; the built-in Unity font is used (no custom typeface).
- Audio is synthesised at start-up (adds a moment to boot) and uses Unity's standard 3D panning.
- Editor play mode cannot simulate AR here, so automated tests bypass the AR raycast step.

## Autonomous decisions

1. **Stack:** Unity 6000.6.11f1 + AR Foundation 6.7.1 + ARCore, matching the proposal and an
   already-proven local setup (earlier course experiments built AR Foundation APKs with this editor).
2. **OpenGL ES 3 only** (not Vulkan) for the most conservative ARCore camera-background compatibility.
3. **Portrait, one-handed:** primary actions in the bottom third; aiming with the screen-centre
   crosshair so the player's body is the controller.
4. **One furniture definition, two scales:** 1 unit = 25 cm in the real room; ROOMFIT derives its own
   uniform unit (2.5–20 cm) from the canvas size.
5. **Collision:** ROOMFIT uses the cell grid; ROOM JAM uses yaw-oriented boxes + plane-polygon support +
   wall spans. No mesh colliders anywhere.
6. **Transformations must matter:** chairladder, centipede and recursive chair trade footprint shape
   (not just size), so transforming is a real puzzle move; bed/drawer/plant are client requirements.
7. **Puzzles generated, then verified:** fixture layouts were searched with a generator, and a solver
   proves each puzzle solvable (and that the transform puzzles need transforms).
8. **Everything procedural:** models, textures, icon and all audio are generated in code — no licensing
   risk and a fully headless build.
9. **Scene generated by code** (`RoomErrorSetup`) so no hand-edited scene file can drift.
10. **Anchors attached to planes** where possible; free anchors otherwise.
11. **Occlusion** switched by requested depth mode (manager always enabled); off by default in ROOMFIT.
12. **ARCore required, Depth optional** in the ARCore settings.
13. **ANOMALY fairness:** changes only out of view; after 9 s of being watched the lights flicker and the
    change happens in the dark rather than waiting forever. Vanished objects keep their collider so
    "tap where it was" works.
14. **ROOM JAM wall snapping:** pieces brought within ~55 cm of a wall rotate square to it and sit flush,
    which makes tight packing achievable and keeps the room tidy-looking.
15. **No meta systems:** no currencies, shops or unlocks; only local best scores.
