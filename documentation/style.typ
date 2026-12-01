// =====================================================================
//  ROOM//ERROR report style
//  Derived from the team's general academic report template, with a few
//  project helpers at the end (wordmark, diagram boxes). Self-contained:
//  report.typ only needs this file, sections/ and assets/.
// =====================================================================
// ---------------------------------------------------------------- tokens

#let palette = (
  ink: rgb("#1d2127"),
  muted: rgb("#5b6470"),
  faint: rgb("#8a929c"),
  rule: rgb("#d5d9de"),
  wash: rgb("#f3f5f7"),
  code-bg: rgb("#f5f6f8"),
  accent: rgb("#2f5da8"),
)

#let fonts = (
  body: ("Libertinus Serif", "New Computer Modern"),
  sans: ("Segoe UI", "Calibri", "Libertinus Serif"),
  mono: ("Cascadia Mono", "DejaVu Sans Mono"),
)

// Shared state so helpers can read report-level settings.
#let _accent = state("tpl-accent", palette.accent)
#let _meta = state("tpl-meta", (:))
#let _in-appendix = state("tpl-appendix", false)

// ---------------------------------------------------------------- small helpers

/// Small-caps style label in the sans face (used for headers, captions, cover labels).
#let label-text(body, size: 8pt, fill: palette.muted, tracking: 0.08em) = text(
  font: fonts.sans, size: size, fill: fill, tracking: tracking, weight: "semibold", upper(body),
)

/// Thin horizontal rule.
#let hrule(width: 100%, stroke: 0.5pt + palette.rule) = line(length: width, stroke: stroke)

/// A quiet aside box for notes or key points.
#let note(title: none, body) = context {
  let accent = _accent.get()
  block(
    width: 100%,
    inset: (left: 12pt, right: 10pt, y: 8pt),
    stroke: (left: 2pt + accent),
    fill: palette.wash,
    radius: (right: 2pt),
    {
      if title != none {
        label-text(title, fill: accent)
        v(3pt, weak: true)
      }
      set text(size: 0.95em)
      body
    },
  )
}

/// Keyboard / UI control label, e.g. #ui[PLACE].
#let ui(body) = box(
  inset: (x: 3pt, y: 0pt),
  outset: (y: 2pt),
  radius: 2pt,
  stroke: 0.4pt + palette.rule,
  fill: palette.wash,
  text(font: fonts.sans, size: 0.78em, weight: "semibold", tracking: 0.03em, body),
)

// ---------------------------------------------------------------- figures

/// A sub-figure for use inside `subfigures`. Numbered (a), (b), ... within its parent.
#let subfig(body, caption: none, label: none) = {
  let f = figure(
    body,
    caption: caption,
    kind: "subfigure",
    supplement: none,
    numbering: "(a)",
    outlined: false,
  )
  if label != none [#f #label] else { f }
}

/// A figure made of several sub-figures laid out in a grid.
#let subfigures(columns: 2, gutter: 10pt, caption: none, ..items) = figure(
  kind: image,
  caption: caption,
  grid(
    columns: if type(columns) == int { (1fr,) * columns } else { columns },
    column-gutter: gutter,
    row-gutter: gutter,
    align: center + bottom,
    ..items.pos()
  ),
)

/// Screenshot frame: hairline border and slight rounding around an image.
/// Pass the image itself (paths resolve relative to the calling file): #framed(image("shot.png"))
#let framed(img, width: 100%, border: true, radius: 2pt) = box(
  width: width,
  radius: radius,
  clip: true,
  stroke: if border { 0.5pt + palette.rule } else { none },
  { set image(width: 100%); img },
)

// ---------------------------------------------------------------- tables

/// Booktabs-style table: rule above, below the header and at the end; no vertical lines.
#let data-table(columns: auto, align: left, header: (), ..cells) = {
  let ncols = if type(columns) == int { columns } else if type(columns) == array { columns.len() } else { header.len() }
  let body = cells.pos()
  let rows = calc.ceil(body.len() / calc.max(ncols, 1))
  table(
    columns: columns,
    align: align,
    inset: (x: 6pt, y: 5pt),
    stroke: (x, y) => (
      top: if y == 0 { 0.9pt + palette.ink } else if y == 1 { 0.5pt + palette.ink } else { 0.3pt + palette.rule },
      bottom: if y == rows { 0.9pt + palette.ink } else { none },
    ),
    fill: (x, y) => if y == 0 { palette.wash } else { none },
    table.header(..header.map(h => text(font: fonts.sans, size: 0.85em, weight: "semibold", h))),
    ..body,
  )
}

// ---------------------------------------------------------------- cover

/// Cover page. All fields are optional except `title`.
/// authors: array of (name: ..., id: ..., role: ...) dictionaries (id/role optional)
/// supervisors: array of (name: ..., designation: ...) dictionaries
#let cover-page(
  title: [],
  subtitle: none,
  kind: none,
  university: none,
  school: none,
  department: none,
  logo: none,
  logo-width: 4.2cm,
  course: none,
  authors: (),
  supervisors: (),
  author-label: "Submitted by",
  supervisor-label: "Submitted to",
  id-label: none,
  session: none,
  date: none,
  accent: palette.accent,
) = page(
  margin: (x: 2.4cm, top: 2.2cm, bottom: 2cm),
  header: none,
  footer: none,
  numbering: none,
  {
    set align(center)
    set par(justify: false, first-line-indent: 0pt)
    if logo != none {
      box(width: logo-width, logo)
      v(1.1cm)
    }
    if university != none {
      text(font: fonts.sans, size: 13pt, weight: "semibold", fill: palette.ink, university)
      linebreak()
    }
    if school != none {
      v(2pt)
      text(font: fonts.sans, size: 11pt, fill: palette.muted, school)
    }
    if department != none {
      linebreak()
      text(font: fonts.sans, size: 10pt, fill: palette.muted, department)
    }

    v(1fr)
    line(length: 3.2cm, stroke: 1.2pt + accent)
    v(0.9cm)
    text(font: fonts.sans, size: 34pt, weight: "bold", fill: palette.ink, tracking: -0.01em, title)
    if subtitle != none {
      v(0.45cm)
      text(font: fonts.sans, size: 15pt, weight: "regular", fill: palette.ink, subtitle)
    }
    if kind != none {
      v(0.6cm)
      label-text(kind, size: 9pt, fill: accent, tracking: 0.12em)
    }
    if course != none {
      v(0.5cm)
      text(font: fonts.sans, size: 10.5pt, fill: palette.muted, [Course: ])
      text(font: fonts.sans, size: 10.5pt, fill: palette.ink, course)
    }
    v(0.9cm)
    line(length: 3.2cm, stroke: 1.2pt + accent)
    v(1fr)

    // Submission block: authors left, supervisors right.
    let person(name, sub) = {
      text(font: fonts.sans, size: 11pt, weight: "semibold", fill: palette.ink, name)
      if sub != none {
        linebreak()
        text(font: fonts.sans, size: 9.5pt, fill: palette.muted, sub)
      }
    }
    let author-sub(a) = {
      let parts = ()
      if a.at("id", default: none) != none {
        parts.push(if id-label != none [#id-label #a.id] else [#a.id])
      }
      if a.at("role", default: none) != none { parts.push(a.role) }
      if parts.len() == 0 { none } else { parts.join[ · ] }
    }
    set align(left)
    grid(
      columns: (1fr, 1fr),
      column-gutter: 1cm,
      {
        label-text(author-label, size: 8pt)
        v(6pt)
        for a in authors {
          person(a.name, author-sub(a))
          v(7pt)
        }
      },
      align(right, {
        if supervisors.len() > 0 {
          label-text(supervisor-label, size: 8pt)
          v(6pt)
          for s in supervisors {
            person(s.name, s.at("designation", default: none))
            v(7pt)
          }
        }
      }),
    )
    if session != none or date != none {
      v(0.8cm)
      set align(center)
      text(font: fonts.sans, size: 9.5pt, fill: palette.muted, {
        if session != none { session }
        if session != none and date != none [ · ]
        if date != none { date }
      })
    }
  },
)

// ---------------------------------------------------------------- front matter blocks

#let abstract-page(body, keywords: none, title: "Abstract") = {
  heading(level: 1, numbering: none, outlined: true, title)
  set par(justify: true)
  body
  if keywords != none {
    v(10pt)
    text(font: fonts.sans, size: 9pt, weight: "semibold", fill: palette.muted)[Keywords: ]
    text(size: 10pt, keywords)
  }
}

#let contents-page(title: "Contents", depth: 2, columns: 1) = {
  heading(level: 1, numbering: none, outlined: false, title)
  show outline.entry.where(level: 1): it => {
    v(6pt, weak: true)
    text(font: fonts.sans, weight: "semibold", size: 9.5pt, it)
  }
  show outline.entry.where(level: 2): it => text(size: 9.5pt, it)
  let body = outline(title: none, depth: depth, indent: 1.2em)
  if columns > 1 { std.columns(columns, gutter: 1.2cm, body) } else { body }
}

// ---------------------------------------------------------------- appendix

/// Use as `#show: appendix`: headings become "Appendix A", "A.1", ...
#let appendix(body) = {
  _in-appendix.update(true)
  counter(heading).update(0)
  set heading(numbering: "A.1", supplement: [Appendix])
  body
}

// ---------------------------------------------------------------- main show rule

#let report(
  // metadata
  title: [Report],
  short-title: none,
  subtitle: none,
  kind: none,
  authors: (),
  supervisors: (),
  university: none,
  school: none,
  department: none,
  logo: none,
  course: none,
  session: none,
  date: none,
  id-label: none,
  keywords: (),
  // design
  accent: palette.accent,
  body-size: 10.5pt,
  paper: "a4",
  margin: (inside: 2.5cm, outside: 2.3cm, top: 2.6cm, bottom: 2.5cm),
  chapter-pagebreak: false,
  float-figures: true,
  draw-cover: true,
  doc,
) = {
  let plain-title = if type(title) == str { title } else { "Report" }
  set document(
    title: if short-title != none { short-title } else { plain-title },
    author: authors.map(a => a.name),
    keywords: keywords,
  )

  set page(
    paper: paper,
    margin: (x: margin.at("outside", default: 2.3cm), top: margin.top, bottom: margin.bottom),
    header-ascent: 35%,
    footer-descent: 35%,
    header: context {
      let n = counter(page).get().first()
      if n <= 1 and page.numbering == none { return }
      let here-page = here().page()
      let starting = query(heading.where(level: 1)).filter(h => h.location().page() == here-page)
      let before = query(heading.where(level: 1).before(here()))
      let current = if starting.len() > 0 { starting.first() } else if before.len() > 0 { before.last() } else { none }
      set text(font: fonts.sans, size: 8pt, fill: palette.faint)
      grid(
        columns: (1fr, 1fr),
        align(left, upper(if short-title != none { short-title } else { plain-title })),
        align(right, if current != none and current.numbering != none {
          numbering(current.numbering, ..counter(heading).at(current.location()).slice(0, 1))
          h(5pt)
          upper(current.body)
        } else if current != none { upper(current.body) }),
      )
      v(-4pt)
      line(length: 100%, stroke: 0.4pt + palette.rule)
    },
    footer: context {
      if page.numbering == none { return }
      set text(font: fonts.sans, size: 8.5pt, fill: palette.muted)
      align(center, counter(page).display(page.numbering))
    },
  )

  // Typography
  set text(font: fonts.body, size: body-size, fill: palette.ink, lang: "en", region: "gb", hyphenate: true)
  set par(justify: true, leading: 0.68em, spacing: 1.05em, first-line-indent: 0pt)
  show raw: set text(font: fonts.mono, size: 0.86em)
  show raw.where(block: false): it => box(
    fill: palette.code-bg, inset: (x: 1.5pt), outset: (y: 2.5pt), radius: 1.5pt, it,
  )
  show raw.where(block: true): it => block(
    width: 100%, fill: palette.code-bg, inset: 9pt, radius: 2pt, stroke: 0.4pt + palette.rule,
    { set par(justify: false); it },
  )
  set list(indent: 0.6em, body-indent: 0.6em, marker: ([•], [–]))
  show list: set par(justify: false)
  show enum: set par(justify: false)
  set enum(indent: 0.6em, body-indent: 0.6em)
  set terms(separator: [: ], hanging-indent: 1.2em)
  show link: it => text(fill: accent, it)
  set math.equation(numbering: "(1)")
  show math.equation: set text(font: ("New Computer Modern Math",))

  // Headings
  set heading(numbering: "1.1")
  show heading: set text(font: fonts.sans, fill: palette.ink)
  show heading.where(level: 1): it => context {
    if chapter-pagebreak { pagebreak(weak: true) }
    v(1.6em, weak: true)
    block(below: 1.0em, sticky: true, {
      set text(size: 16pt, weight: "bold")
      if it.numbering != none {
        if _in-appendix.get() {
          text(fill: accent, [Appendix ] + counter(heading).display(it.numbering))
        } else {
          text(fill: accent, counter(heading).display(it.numbering))
        }
        h(10pt)
      }
      it.body
      v(6pt, weak: true)
      line(length: 100%, stroke: 0.5pt + palette.rule)
    })
  }
  show heading.where(level: 2): it => block(above: 1.5em, below: 0.75em, sticky: true, {
    set text(size: 12pt, weight: "semibold")
    if it.numbering != none {
      text(fill: accent, counter(heading).display(it.numbering))
      h(7pt)
    }
    it.body
  })
  show heading.where(level: 3): it => block(above: 1.2em, below: 0.6em, sticky: true,
    text(size: 10.5pt, weight: "semibold", fill: palette.ink, it.body))

  // Figures (floating to the top or bottom of a page avoids large gaps)
  set figure(gap: 8pt, placement: if float-figures { auto } else { none })
  show figure.where(kind: image): it => {
    counter(figure.where(kind: "subfigure")).update(0)
    it
  }
  show figure.caption: it => context {
    set text(font: fonts.sans, size: 8.5pt, fill: palette.muted)
    set par(justify: false)
    if it.kind == "subfigure" {
      it
    } else {
      text(weight: "semibold", fill: palette.ink, it.supplement + [ ] + it.counter.display(it.numbering) + [.])
      h(4pt)
      it.body
    }
  }
  show figure.where(kind: table): set figure.caption(position: top)
  show figure.where(kind: table): set figure(placement: none) // tables stay where they are written
  show figure: set block(breakable: false)
  set table(inset: (x: 6pt, y: 5pt))
  show table: set text(size: 0.92em)
  show table: set par(justify: false)

  // Bibliography
  set bibliography(style: "ieee", title: none)

  _accent.update(accent)
  _meta.update((title: title, authors: authors))

  if draw-cover {
    cover-page(
      title: title, subtitle: subtitle, kind: kind, university: university, school: school,
      department: department, logo: logo, course: course, authors: authors, supervisors: supervisors,
      id-label: id-label, session: session, date: date, accent: accent,
    )
  }

  // Front matter in roman numerals, main matter restarts at 1 (see `main-matter`).
  set page(numbering: "i")
  counter(page).update(1)
  doc
}

/// Use as `#show: main-matter` before the first numbered chapter: arabic page numbers from 1.
#let main-matter(body) = {
  pagebreak(weak: true)
  set page(numbering: "1")
  counter(page).update(1)
  body
}

/// References section with a numbered heading (or not) and the configured style.
#let references(path, title: "References", numbered: true, full: false) = {
  heading(level: 1, numbering: if numbered { "1.1" } else { none }, title)
  set text(size: 9.5pt)
  bibliography(path, full: full)
}


// =====================================================================
//  Project helpers
// =====================================================================

#let re-orange = rgb("#e8592b")
#let re-blue = rgb("#2f5da8")

/// The ROOM//ERROR wordmark with the double slash in the game's accent colour.
#let roomerror(size: none) = {
  let t = box[ROOM#text(fill: re-orange, "//")ERROR] // never split across lines
  if size == none { t } else { text(size: size, t) }
}

/// Diagram box: a titled rounded rectangle.
#let dbox(title, body: none, fill: palette.wash, stroke: 0.6pt + palette.rule, width: 100%, accent: none) = block(
  width: width,
  inset: (x: 7pt, y: 6pt),
  radius: 3pt,
  fill: fill,
  stroke: stroke,
  {
    set par(justify: false, leading: 0.5em)
    set text(hyphenate: false)
    set align(center)
    text(font: fonts.sans, size: 8.5pt, weight: "semibold", fill: if accent != none { accent } else { palette.ink }, title)
    if body != none {
      v(2pt, weak: true)
      text(font: fonts.sans, size: 7.5pt, fill: palette.muted, body)
    }
  },
)

#let arrow-r = align(center + horizon, text(font: fonts.sans, size: 11pt, fill: palette.faint, sym.arrow.r))
#let arrow-d = align(center, text(font: fonts.sans, size: 11pt, fill: palette.faint, sym.arrow.b))

/// Horizontal chain of boxes separated by arrows.
#let flow-h(..items, gap: 3pt) = {
  let xs = items.pos()
  let cols = ()
  let cells = ()
  for (i, x) in xs.enumerate() {
    cols.push(1fr)
    cells.push(x)
    if i < xs.len() - 1 { cols.push(auto); cells.push(arrow-r) }
  }
  grid(columns: cols, column-gutter: gap, align: center + horizon, ..cells)
}
