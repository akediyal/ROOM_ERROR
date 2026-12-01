// ANOMALY: one round of the observation game.
#import "../../style.typ": *

#let s(t, d) = dbox(t, body: d, fill: white)

#block(width: 100%, {
  flow-h(
    s([Furnish], [spawn on detected floor, one room anchor]),
    s([Memorise], [countdown, READY to skip]),
    s([Plan], [pick targets and anomaly types]),
    s([Await look-away], [apply only when target is out of view]),
    s([Search], [tap the changed object]),
    s([Result], [revert, score, next round]),
  )
  v(6pt)
  grid(
    columns: (1fr, 1fr),
    column-gutter: 10pt,
    dbox([Watched for 9 s?], body: [lights flicker, change happens during a short blackout], fill: rgb("#fdf1ec"), accent: re-orange),
    dbox([Approaching furniture], body: [moves closer each time it leaves view, up to 3 times], fill: rgb("#fdf1ec"), accent: re-orange),
  )
})
