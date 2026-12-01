# ROOM//ERROR project report

The report source is written in [Typst](https://typst.app). The compiled result is [`report.pdf`](report.pdf).

## Structure

| Path | Contents |
|---|---|
| `report.typ` | Entry point: report metadata (title, team, supervisor, session), section order, appendix |
| `style.typ` | Page layout, typography, cover, headings, figures, tables, code blocks and diagram helpers |
| `sections/` | One file per chapter, numbered in reading order (`07-roomfit.typ` is the ROOMFIT chapter, and so on) |
| `assets/university-logo.pdf` | UPES logo used on the cover |
| `assets/screenshots/` | Phone screenshots (`device-*`), field-test capture (`field-*`) and editor renders of the final code (`render-*`) |
| `assets/diagrams/` | Diagrams drawn in Typst, included by the sections |
| `references.bib` | Bibliography (BibTeX), cited with `@key` |

## Compiling

Install Typst (0.13 or newer), then from this folder:

```sh
typst compile report.typ
```

`typst watch report.typ` recompiles on every save. The body font (Libertinus Serif) is built into Typst; headings use Segoe UI and fall back to Calibri or the body font where it is missing.

## Editing

- **Metadata:** the cover fields (names, SAP IDs, supervisor, course, `session`, `date`) are at the top of `report.typ`. `session` and `date` are `none` until filled in.
- **Screenshots:** replace a file in `assets/screenshots/` with one of the same name, or add a new file and reference it from a section with `framed(image("../assets/screenshots/<name>.png"))`. Paths are relative to the section file.
- **Adding a section:** create `sections/NN-name.typ` starting with `#import "../style.typ": *` and a `= Heading <label>`, then add an `#include` line in `report.typ` where it belongs.
- **Removing a section:** delete its `#include` line (and any `@label` references to it).
