#import "../style.typ": *

= Challenges and Solutions <challenges>

== Unstable tracking on the test phone

The hardest problem appeared only when we tested on a real phone: a OnePlus CPH2767 running Android 17 with an Adreno 829 GPU and Google Play Services for AR 1.57. Placed furniture and detected surfaces kept shifting, which made ANOMALY almost unplayable and placement in the other modes frustrating.

Android's system log does not reliably keep Unity's messages on this phone (its log rate limiter dropped most of them), so we added a small log file written by the game itself, recording warnings, errors and a performance line every ten seconds. The data was clear:

- the game held a steady 30 frames per second, so it was not starving ARCore of processing time;
- ARCore's own messages showed its visual-inertial tracker repeatedly faulting and resetting its map;
- in our game log, the camera position jumped by more than 25 cm in a single frame 24 times in about 8.5 minutes in one session and 31 times in about 8 minutes in another, with occasional explicit reports of insufficient light and insufficient features;
- after such resets the detected floor area dropped from tens of square metres to zero, because the old planes were no longer tracked.

The tests were done early in the morning in a dim room with a glossy marble floor, which is a hard case for ARCore's feature tracking. To check whether our code was responsible, we ran our earlier AR Foundation lab experiment, a simple cube placer, in the same room on the same phone. Its cubes jumped in the same way. We concluded that the root cause was ARCore on this device in this environment, not the game.

We could not remove that cause, but we could stop it from breaking the game:

#figure(
  caption: [Changes made in response to field testing.],
  data-table(
    columns: (1fr, 1.4fr),
    header: ([Observed problem], [What we changed]),
    [Furniture shifted whenever ARCore re-estimated a plane.], [Free world anchors instead of plane-attached anchors; small anchor corrections eased in, large ones snapped (@ar).],
    [In ANOMALY, drift could look like an anomaly.], [One room anchor for all furniture and props, so drift moves the room as a whole.],
    [After a reset, furniture was drawn in the wrong place.], [Content of an untracked anchor is hidden until ARCore recognises the room again.],
    [Stale planes still counted as floor.], [Only currently tracked planes are used for raycasts, support tests and area totals.],
    [Pose jumps were not reported as tracking loss.], [Camera jumps over 25 cm per frame trigger a RECALIBRATING banner; placement and ANOMALY timers pause.],
    [Placement preview jittered and flickered.], [Smoothed aim point locked to surface height, eased facing, 72 %/62 % support hysteresis.],
    [Plane outlines growing during play looked like moving floor.], [Grid shown only near the aim point; outlines hidden during play.],
    [A ROOMFIT board could end up misplaced after a reset.], [MOVE CANVAS re-places the board with all pieces and progress kept.],
  ),
)

We also tried two changes that did not help and documented them instead of keeping them. Turning depth occlusion off did not stop the resets, although we kept it off by default because it adds load. Switching the camera from autofocus to fixed focus made no difference either (24 jumps in three minutes), so we restored autofocus, which gives a sharper image for tabletop ROOMFIT.

== Bugs found by testing

Several bugs were found by the automated tests and by looking at rendered images of the game, before they could reach a player:

- *Hidden parts showing.* Parts that should be invisible in a piece's default state, such as the ladder steps of the chairladder, were visible because the default pose was never applied after building a model.
- *Models outside their footprint.* The model consistency test found that the executive chair's tilted back leaned outside its footprint, the grown plant spilled over its 2 × 2 area and the shelf brackets hung below the wall mount.
- *Boot race.* The boot sequence could show the title screen after a mode had already started, destroying that mode.
- *Occlusion toggling.* Enabling and disabling the occlusion manager threw an exception when no occlusion subsystem was present; we switched to changing the requested depth mode.
- *Stripped engine code.* On the phone, building a sphere through Unity's primitive helper logged an error because code stripping had removed the sphere collider class. We now generate the sphere mesh ourselves.
- *Layout.* Rendered captures and phone screenshots showed overlapping controls: the ROOMFIT canvas card's CONFIRM button covering the rotate button (@fig-field), tray arrows overlapping the piece name, and a toast covering the UNDO button. All were fixed.
