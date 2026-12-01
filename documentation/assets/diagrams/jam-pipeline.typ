// ROOM JAM: checks applied every frame to the placement preview.
#import "../../style.typ": *

#let s(t, d) = dbox(t, body: d, fill: white)
#let fail(t) = text(font: fonts.sans, size: 7pt, fill: re-orange, t)

#block(width: 100%, {
  flow-h(
    s([Raycast], [crosshair vs. tracked planes]),
    s([Smooth aim], [ease, keep surface height]),
    s([Wall snap], [square to wall within 55 cm]),
    s([Boxes], [footprint rects to oriented boxes]),
  )
  v(6pt)
  flow-h(
    s([Floor support], [≥ 72 % of samples on a plane]),
    s([Wall check], [no corner behind a wall]),
    s([Collision], [SAT vs. placed boxes]),
    dbox([Valid preview], body: [score preview, PLACE enabled], fill: rgb("#e9f7ef"), accent: rgb("#1f7a4a")),
  )
  v(4pt)
  set align(center)
  fail[Any failed check turns the preview red and names the reason (e.g. INSUFFICIENT FLOOR DATA, INTERSECTS A WALL, COLLISION).]
})
