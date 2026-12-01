#import "../style.typ": *

= Team Contribution <team>

The three game modes gave us an obvious way to split the work: each of us took primary responsibility for one mode, which meant owning its design, its behaviour and its polish, and making sure it was finished. Aditya led ROOMFIT, Sarthak led ROOM JAM and Keerti led ANOMALY.

That split was about focus, not a strict separation. Large parts of the game are shared by all three modes: the AR layer (session, planes, raycasts, anchors and tracking handling), the furniture catalogue and its transformations, the interface toolkit, the audio and the build and test setup. We worked on these together, and we regularly worked on each other's modes during development, testing and integration. Most of our field testing was done with all three modes in one session, so a problem found in one mode was often fixed in a shared system that the other two also depended on.

#figure(
  include "../assets/diagrams/team.typ",
  caption: [How we divided the work: one primary owner per mode, shared work across the project, and contributions from everyone to every mode.],
) <fig-team>

#figure(
  caption: [Primary responsibilities. Every member also contributed to the shared systems and to the other two modes.],
  data-table(
    columns: (auto, auto, auto, 1fr),
    header: ([Member], [SAP ID], [Primary responsibility], [Focus within that mode]),
    [Aditya Kediyal], [500120527], [ROOMFIT], [Canvas placement and scaling, puzzle rules and scoring, the eight puzzles, completion flow],
    [Sarthak Rawat], [500120562], [ROOM JAM], [Life-size placement in the real room, floor and wall checks, delivery queue, scoring and summary],
    [Keerti Vardhan], [500119378], [ANOMALY], [Rounds and anomaly types, look-away behaviour, the room environment and its escalation],
  ),
)

Shared work, including the furniture models and transformations, the AR stability work described in @challenges, the user interface, the audio, the report and the testing on the phone, was carried by the whole team.
