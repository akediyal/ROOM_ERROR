// Team model: shared project work, one primary owner per mode, everyone contributing across modes.
#import "../../style.typ": *

#let owner(mode, name) = dbox(mode, body: [#name · primary], fill: white)

#block(width: 100%, {
  set align(center)
  box(width: 62%, dbox(roomerror(), body: [shared work: AR layer, furniture system, UI, audio, testing, integration], fill: rgb("#eef3fb")))
  v(4pt)
  arrow-d
  v(2pt)
  grid(
    columns: (1fr, 1fr, 1fr),
    column-gutter: 12pt,
    owner([ROOMFIT], [Aditya]),
    owner([ROOM JAM], [Sarthak]),
    owner([ANOMALY], [Keerti]),
  )
  v(4pt)
  block(width: 100%, inset: (y: 4pt), stroke: (top: 0.6pt + palette.rule),
    text(font: fonts.sans, size: 7.5pt, fill: palette.muted)[all three members contributed to every mode during development, testing and integration])
})
