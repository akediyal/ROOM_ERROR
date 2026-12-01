#import "../style.typ": *

= UI, Visual Style and Audio <ui>

== Interface

All menus and HUDs are built in code with uGUI through a small toolkit (`UIKit`) that provides panels, labels, buttons, toasts and award pop-ups in one consistent style. The layout is designed for portrait phones at a reference size of 1080 × 1920 and fitted to the device's safe area, so notches and rounded corners never cover a control.

The style imitates slightly dated corporate planning software: paper-coloured panels, dark ink text, one corporate blue, an orange accent used for the double slash in the name, thin rules, product codes and small capitalised labels. The title screen (@fig-ui, left) presents the three modes as catalogue cards with a mode number, a one-line description and a small icon, plus sound and depth-occlusion toggles. Each mode starts with a survey card that explains what to scan and shows live progress (@fig-ui, right).

#figure(
  box(width: 82%, grid(columns: (0.9fr, 1.1fr), column-gutter: 14pt, align: horizon,
    box(width: 80%, framed(image("../assets/screenshots/device-title.png"))),
    stack(spacing: 7pt,
      framed(image("../assets/screenshots/device-scan-roomfit.png")),
      framed(image("../assets/screenshots/device-scan-jam.png")),
      framed(image("../assets/screenshots/device-scan-anomaly.png")),
    ),
  )),
  caption: [Screenshots from the installed final build on the test phone. Left: the title screen with all three modes available. Right: the survey cards of ROOMFIT, ROOM JAM and ANOMALY, each with its own instructions and progress line.],
) <fig-ui>

Text corruption is used sparingly. A helper replaces a few letters with look-alike glyphs (O becomes Ø, R becomes Я), occasionally doubles a word or inserts a stray `//`. The title's subtitle glitches very rarely; in ANOMALY, signs and product tags corrupt more as the rounds go on. ROOMFIT stays clean, since it is the mode where reading the interface matters most.

== Visual effects in the world

Most visual feedback is placed in the 3D scene rather than on the screen: holographic ghosts for placement previews, green and red cell highlights, world-space award text that rises above the piece that earned it, a dimension line in ROOM JAM, catalogue tags on ANOMALY furniture, and paper confetti when a ROOMFIT puzzle is completed. Because these exist in the room, they behave correctly when the player walks around them. Real-time shadows from the main light fall on the canvas and, through the plane shader, on the real floor.

== Audio

All sound is synthesised when the game starts, at 22,050 Hz, from sine, square and sawtooth waves, filtered noise and simple envelopes. No audio files are included. The sounds were designed to support the joke that the furniture takes itself very seriously:

- *Interface:* soft clicks, a two-note corporate chime for confirmations, a dull buzzer for invalid placements, ascending chimes for tight and perfect fits, a five-note jingle for a completed room.
- *Furniture:* the chairladder ratchets and whines before a latch clicks; the Murphy bed hisses like hydraulics and lands with a heavy thud; the centipede's servo rises over the patter of many small feet; the infinite drawer slides for almost two seconds with an industrial clunk for every segment.
- *Ambience:* a quiet showroom muzak loop (four electric-piano chords), a 120 Hz fluorescent hum attached to each virtual ceiling panel as a 3D sound source, and in ANOMALY a low beating drone, electrical flicker sounds and occasional distant thuds played behind the player.

One-shot sounds that belong to an object, such as a transformation, are played as spatial sound at that object's position, so a drawer opening behind the player is heard from behind. The music is gently detuned in later ANOMALY rounds. Sound can be muted from the title screen.
