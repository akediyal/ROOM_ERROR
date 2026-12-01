#import "../style.typ": *

= Problem Statement and Objectives <problem>

Many beginner AR projects treat the camera image as a background: objects are dropped into the scene, but nothing about the experience depends on where the user stands or how the room is shaped. A furniture viewer has the same weakness. Placing a model once demonstrates plane detection, but it does not show whether the virtual objects really hold their position in the room, react to real walls and floors, or reward the user for moving around.

The problem we set ourselves was therefore:

#note(title: "Problem statement")[
Build an Android AR application in which virtual furniture behaves as if it occupies the real room, and make that spatial behaviour the basis of the gameplay, while staying within what a reasonably modern ARCore phone can do without depth sensors.
]

From this we derived the following objectives.

+ *Markerless placement.* Detect horizontal and vertical surfaces and place furniture on them with raycasts, without printed markers.
+ *Spatial persistence.* Anchor placed content so that the player can walk away, look elsewhere and come back to find it where it was.
+ *Interaction with the real environment.* Use detected floors and walls as rules: furniture needs supporting floor, cannot pass through walls, and can be mounted on walls.
+ *Consistent scale.* Keep furniture believable in the real room, and keep a scaled puzzle internally consistent when its canvas is resized.
+ *Three playable modes.* Deliver ROOMFIT, ROOM JAM and ANOMALY as complete modes with scoring and results, all available immediately.
+ *Handle real-world conditions.* Deal with camera permission, ARCore availability, tracking loss and optional hardware features such as depth occlusion.
+ *Testability.* Keep the game rules independent from AR so they can be tested automatically, and produce a working APK throughout development.
