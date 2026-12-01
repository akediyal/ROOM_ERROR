#import "../style.typ": *

= AR Implementation <ar>

This chapter covers the AR features shared by all three modes. They live mainly in `ARServices`, `AnchorFollower`, `LightEstimator` and the custom plane shader.

== Session start, availability and permission

When the app starts, `Game` asks AR Foundation whether ARCore is available on the device. On an unsupported phone the game shows a clear message instead of a black screen. ARCore asks for the camera permission when the session starts; if it has not been granted after a few seconds, the game shows its own explanation (@fig-perm) with a button that asks again, and it removes that screen as soon as permission is given.

#figure(
  box(width: 24%, framed(image("../assets/screenshots/device-permission.png"))),
  caption: [Camera permission flow on the test phone. The game's own explanation is visible behind the Android permission dialog.],
) <fig-perm>

== Plane detection and the plane visual

We request both horizontal and vertical plane detection. Horizontal planes are floors and tables; vertical planes are walls, which ROOM JAM uses for wall-mounted furniture and wall collision, and which ANOMALY uses for signage.

Each detected plane is drawn with our own shader, `RoomError/ARPlane`. It does two jobs. First it draws a faint measurement grid with dots every 25 cm, so the player can see which parts of the room have been detected. Second it acts as a *shadow catcher*: it samples the main light's shadow map and darkens the real floor under virtual furniture. Shadows matter a lot in AR, because without them objects tend to look as if they float. The grid can be faded globally, and in ROOM JAM it is only drawn within about a metre of the point the player is aiming at, so the floor does not look busy during play.

ARCore keeps refining planes: it grows them, merges them and occasionally stops tracking them. Our code only trusts planes that are currently tracked and not merged into another plane. Stale planes are hidden and ignored by raycasts, support tests and the floor-area counter.

== Raycasting and the crosshair

Placement in ROOM JAM and positioning the ROOMFIT canvas use an AR raycast from the centre of the screen against detected plane polygons. The player aims by moving the phone, and a crosshair marks the aim point. In ROOMFIT, once the canvas is anchored we no longer raycast against ARCore planes at all: the cell under the crosshair is found by intersecting the camera ray with the canvas's own mathematical plane, which is completely stable.

== Anchors

Content is attached to the real world through ARCore anchors @arcore-anchors. We tried two approaches during development:

- *Plane-attached anchors.* Our first version attached every piece to the plane it stood on. In testing, furniture visibly shifted whenever ARCore re-estimated that plane.
- *Free world anchors.* The final version requests anchors at the placement pose with `ARAnchorManager.TryAddAnchorAsync`. Content is placed in a holder straight away, and an `AnchorFollower` component moves the holder with the anchor once ARCore has created it.

The follower eases small corrections in over a few frames, so furniture does not twitch, and snaps on large ones (more than 15 cm or 10°), because sliding across the room would look worse than a jump. If ARCore stops tracking an anchor for more than 0.4 s, the follower hides that content instead of showing it in the wrong place. When ARCore recognises the room again and the anchor resumes, the content reappears at its correct real-world position.

Anchoring differs per mode. ROOMFIT uses one anchor for the canvas, ROOM JAM uses one anchor per placed piece, and ANOMALY uses a single *room anchor* for all furniture and environment props (see @anomaly).

== Light estimation

The camera manager requests ARCore's light estimation, including main light direction and intensity and ambient spherical harmonics @arcore-lighting. `LightEstimator` applies these to the scene's directional light and ambient lighting every frame, smoothing the values so lighting does not flicker. We clamp the light direction so it never grazes the floor, which keeps shadows readable even when the estimate is poor.

== Depth occlusion

On phones that support the ARCore Depth API, AR Foundation can use the environment depth image so that real objects hide virtual ones @arcore-depth. We support this as an option. The occlusion manager stays enabled and we switch occlusion by changing the requested depth mode, because toggling the component itself threw errors when no occlusion subsystem was present. Occlusion is off by default: it is noisy around edges, it costs processing time, and on our test phone we suspected it of affecting tracking. It is never used in ROOMFIT, where tabletop dioramas suffer most from depth noise.

== Tracking loss and recalibration

AR Foundation reports when tracking is lost and why (too fast, too dark, too few features, relocalising), and the game shows that reason in a banner. We found that this was not enough: on our test phone ARCore often corrected its pose without ever reporting a loss of tracking, so the camera position simply jumped. We therefore also treat any camera movement of more than 25 cm in a single frame as a *recalibration*. During a recalibration, and for 1.5 s after it, the banner reads "RECALIBRATING THE ROOM", placement is disabled and ANOMALY stops its timers. @challenges describes how we got there.

#figure(
  box(width: 27%, framed(image("../assets/screenshots/field-roomfit-canvas.png"))),
  caption: [Field test on the test phone (development build): a ROOMFIT canvas being positioned on a real marble floor. The detection grid, the canvas and its real-time shadows are visible. The overlapping CONFIRM button seen here was a layout bug that we fixed for the final version.],
) <fig-field>
