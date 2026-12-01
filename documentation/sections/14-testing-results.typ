#import "../style.typ": *

= Testing and Results <testing>

== Automated tests

We tested at three levels. Because the rules have no engine dependency, the same rule checks run both in a .NET console program (`LogicTests/`) and inside Unity through the Unity Test Framework @utf.

#figure(
  caption: [Automated test suites and results on the final repository.],
  data-table(
    columns: (auto, auto, auto, 1fr),
    align: (left, center, center, left),
    header: ([Suite], [Tests], [Result], [What it covers]),
    [Rule checks (.NET and Unity)], [29], [29 passed], [Footprints, rotation and pivots; board bounds and collisions; contact ratio and scoring; undo and pick-up; transform clearance; requirements and completion; all eight puzzles solvable; four puzzles impossible without transforms; canvas scaling and cell mapping; oriented-box overlap and gaps; ROOM JAM queue, skips, undo and scoring; ANOMALY unlocks, look-away, blackout, strikes, creeping and a full six-round session],
    [Unity edit-mode], [50], [50 passed], [The 29 rule checks plus a model consistency test for all 21 furniture kinds in every state],
    [Unity play-mode], [10], [10 passed], [Boots the real scene; opens every mode; plays RF-01 and RF-08 to completion through the actual ROOMFIT code using solver solutions; transform, undo, pick-up, restart and MOVE CANVAS; ROOM JAM and ANOMALY play states; four capture tests that render reference images],
  ),
)

The play-mode tests run in the editor, where there is no AR device, so they skip the AR raycast step by giving the mode a fixed surface pose. Everything after that point (ghost previews, placement, scoring, transformations, completion reports, the ANOMALY environment) runs through the real game code. The editor renders in this report come from those capture tests.

== Build

The final APK is built in batch mode by the project's setup script: about 37 MB, package `com.roomerror.game`, IL2CPP for ARM64, minimum Android 10 (API 29), target API 36. The build completes with no errors, and the APK manifest declares the camera permission, the ARCore requirement and the AR camera feature.

== Testing on the phone

#figure(
  caption: [Device used for field testing.],
  data-table(
    columns: (auto, 1fr),
    header: ([Property], [Value]),
    [Phone], [OnePlus CPH2767],
    [Android], [17 (API 37)],
    [GPU], [Adreno 829],
    [AR services], [Google Play Services for AR 1.57],
    [Conditions], [Indoors, early morning, dim light, glossy marble floor and a wooden desk],
  ),
)

On this phone we confirmed that:

- the app installs, starts, explains and requests the camera permission, and shows the title screen with all three modes;
- the AR session starts, the camera background is shown, and horizontal planes are detected and drawn with the grid and shadows (@fig-field);
- a ROOMFIT canvas can be positioned, resized and anchored, and pieces can be placed on it;
- ROOM JAM and ANOMALY start their surveys and report the detected floor and wall area;
- the game ran at a steady 30 frames per second in all modes, with no crashes, and after our fixes the game's own log contained no errors.

What we could not confirm is stable spatial persistence in that room. As described in @challenges, ARCore repeatedly reset its tracking there, and an unrelated AR Foundation app showed the same behaviour. We have therefore verified how the game reacts to tracking problems, but not long, stable sessions, which need a second phone or better lighting and a matte, textured floor. We have not yet measured battery use or heat over long sessions.
