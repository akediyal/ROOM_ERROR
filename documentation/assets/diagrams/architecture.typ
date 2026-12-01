// System architecture: layers of the ROOM//ERROR codebase.
#import "../../style.typ": *

#let layer(label, ..boxes, fill: palette.wash) = grid(
  columns: (2.6cm, 1fr),
  column-gutter: 8pt,
  align: (right + horizon, left),
  text(font: fonts.sans, size: 7.5pt, weight: "semibold", fill: palette.muted, upper(label)),
  block(width: 100%, inset: 6pt, radius: 3pt, fill: fill, stroke: 0.5pt + palette.rule,
    grid(columns: (1fr,) * boxes.pos().len(), column-gutter: 6pt, ..boxes.pos())),
)

#let b(t, s) = dbox(t, body: s, fill: white)

#block(width: 100%, {
  set text(size: 8pt)
  layer("Modes",
    b([ROOMFIT], [canvas, ghost, puzzle UI]),
    b([ROOM JAM], [real-room placement]),
    b([ANOMALY], [rounds, environment]),
  )
  v(4pt)
  layer("Shared runtime",
    b([Game + Mode], [boot, title, lifecycle]),
    b([ARServices], [planes, raycasts, anchors]),
    b([Furniture], [builder, part poses]),
    b([UI / Audio / FX], [UIKit, Sfx, PostFX]),
  )
  v(4pt)
  layer("Game rules (pure C#)",
    b([Board + Solver], [ROOMFIT rules]),
    b([JamSession + Box], [collision, scoring]),
    b([AnomalySession], [state machine]),
    b([Catalogue], [states, footprints]),
    fill: rgb("#eef3fb"),
  )
  v(4pt)
  layer("Engine and AR",
    b([Unity 6.6 + URP], [rendering, input, audio]),
    b([AR Foundation 6.7], [session, trackables]),
    b([ARCore], [tracking, planes, light]),
  )
})
