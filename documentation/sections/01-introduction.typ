#import "../style.typ": *

= Introduction

Augmented reality on phones has become practical because an ordinary phone can now track its own motion and understand simple room geometry. Google's ARCore does this by combining camera images with the phone's motion sensors, finding feature points and fitting flat planes to floors, tables and walls @arcore-fundamentals. Unity's AR Foundation wraps these capabilities in a cross-platform API that a game can use directly @arfoundation.

For the Augmented Reality and Virtual Reality Development Lab, our team proposed an *AR Interactive Room Designer*: a markerless AR application, built with Unity, C\# and AR Foundation, in which a user places and arranges virtual 3D furniture in their own surroundings to see how a room could look. Furniture visualisation is a natural use of AR, and it exercises the main ideas of the course: tracking, plane detection, raycasting, anchoring and rendering virtual objects so that they appear to belong in the real space.

While planning the project we realised that a plain placement tool would only use these features once: you place a sofa, look at it, and you are done. We wanted the same technology to carry actual gameplay, where walking around an object, crouching to look at a gap or turning away from part of the room matters to the player. That led to #roomerror(), a game that starts with the look of a slightly outdated furniture planning program and then lets ordinary furniture behave incorrectly.

#roomerror() has three modes, all available from the start:

- *ROOMFIT*, a spatial packing puzzle on a showroom canvas that the player anchors and sizes;
- *ROOM JAM*, where the player tries to fit as much increasingly odd furniture as possible into their real room;
- *ANOMALY*, an observation game in which the room changes while the player is not looking.

This report explains what we built and how. @problem lists our objectives, @concept describes the concept, and @stack and @design cover the technology and the structure of the code. @ar describes the AR features we used. The three modes are covered in @roomfit, @jam and @anomaly, followed by the furniture system, the visual and audio design, the team's contributions, the main problems we met, testing, and limitations.
