// ROOM//ERROR project report.
// Compile from this folder:  typst compile report.typ
// Metadata lives here; each chapter is one file in sections/.

#import "style.typ": *

#show: report.with(
  title: roomerror(),
  short-title: "ROOM//ERROR · Project Report",
  subtitle: [A Markerless AR Spatial Furniture Game],
  kind: [Capstone Project / Project Based Learning],
  university: [University of Petroleum and Energy Studies (UPES)],
  school: [School of Computer Science],
  logo: image("assets/university-logo.pdf"),
  course: [Augmented Reality and Virtual Reality Development Lab],
  authors: (
    (name: "Aditya Kediyal", id: "500120527"),
    (name: "Sarthak Rawat", id: "500120562"),
    (name: "Keerti Vardhan", id: "500119378"),
  ),
  id-label: [SAP ID],
  supervisors: ((name: "Rahul Prasad", designation: "Assistant Professor"),),
  // Academic session and submission date: fill in when known, e.g. [2025–26] / [December 2026].
  session: none,
  date: none,
  keywords: ("augmented reality", "ARCore", "AR Foundation", "Unity", "spatial puzzle", "game"),
  accent: re-blue,
)

#include "sections/00-abstract.typ"
#pagebreak()
#contents-page(columns: 2)

#show: main-matter

#include "sections/01-introduction.typ"
#include "sections/02-problem-objectives.typ"
#include "sections/03-concept-originality.typ"
#include "sections/04-technology-stack.typ"
#include "sections/05-system-design.typ"
#include "sections/06-ar-implementation.typ"
#include "sections/07-roomfit.typ"
#include "sections/08-room-jam.typ"
#include "sections/09-anomaly.typ"
#include "sections/10-furniture-interaction.typ"
#include "sections/11-ui-visual-audio.typ"
#include "sections/12-team-contribution.typ"
#include "sections/13-challenges-solutions.typ"
#include "sections/14-testing-results.typ"
#include "sections/15-limitations-future.typ"
#include "sections/16-conclusion.typ"
#include "sections/17-references-credits.typ"

#show: appendix
#include "sections/18-appendix.typ"
