#import "../style.typ": *

= Limitations and Future Scope <limits>

== Limitations

- *Dependence on ARCore tracking quality.* The game is only as stable as ARCore's tracking. Dim light, glossy or plain floors and fast movement cause resets, which the game can hide and recover from but not prevent.
- *Approximate real-room collision.* ROOM JAM relies on detected planes. Floor support excludes real furniture only because ARCore does not find floor beneath it, and walls are treated as floor-to-ceiling over the span ARCore detected, so an open doorway inside that span counts as wall.
- *Frustum-based look-away.* ANOMALY decides visibility with the camera frustum, not with occlusion, so an object hidden behind a real pillar but inside the view counts as seen. The 9-second blackout covers that case, but it is less elegant.
- *Optional depth occlusion.* Occlusion is only available on Depth API phones, is noisy at edges, and is off by default.
- *No persistence between app sessions.* Anchors are not saved, so a furnished room is lost when the app is closed. Only best scores are stored.
- *Limited device coverage.* We tested on one phone, so we cannot say how common the tracking problems are on other devices.
- *Presentation details.* The game uses Unity's built-in font and portrait orientation only. Audio is synthesised at start-up, which adds a moment to the boot time, and uses Unity's standard 3D panning.

== Future scope

- *Test on more devices* and in better conditions, and add an in-game tracking-quality hint that suggests more light or a textured surface before the player starts.
- *Persistent rooms* using saved anchors, so a ROOM JAM room or an ANOMALY layout can be reloaded later.
- *Occlusion-aware look-away* that uses depth data, where available, to decide whether an object is really visible.
- *Better use of room understanding,* for example semantic plane labels to tell tables from floors, or meshing on devices that support it.
- *More content:* a puzzle editor that uses the existing solver to check new levels, more transforming furniture, and a shared-room mode where two phones see the same anchored furniture.
