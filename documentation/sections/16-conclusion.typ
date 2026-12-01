#import "../style.typ": *

= Conclusion <conclusion>

We set out to build the AR room designer from our proposal and ended up building a game on top of it. #roomerror() uses the same AR capabilities a furniture planner needs, which are plane detection, raycasting, anchors, light estimation, shadows on real surfaces and optional depth occlusion, but it makes the player rely on them. In ROOMFIT the anchored canvas has to hold still while the player walks around it, in ROOM JAM the detected room defines what fits, and in ANOMALY the camera view decides when the room is allowed to change.

The decisions that helped us most were structural. Keeping the rules separate from the engine let us test them thoroughly and prove every puzzle solvable. Using one furniture definition for the grid, the collision boxes, the colliders and the models kept scale consistent everywhere. Building furniture, textures and sound in code gave the game a coherent look and sound without any third-party assets.

Field testing also taught us that an AR game has to plan for the moments when tracking fails. Our test phone, in a dim room with a glossy floor, showed us problems we would never have found in the editor, and most of our final changes were about handling them gracefully. The game is complete and playable; the next step is to confirm its spatial stability on more phones and in better conditions.
