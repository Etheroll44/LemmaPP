# Release notes

## Lemma++ 0.5.0 Beta

Tag [`v0.5.0-beta`](https://github.com/Etheroll44/LemmaPP/releases/tag/v0.5.0-beta) · Windows x64 and Linux x64 (experimental)

**Standalone packages** now include .NET 10. Extract the Windows ZIP and open `Lemma++.exe`, or extract the Linux tarball and run `./Lemma++`. See [Download and run](README.md#download-and-run) for the archive names and Linux commands.

This beta brings the existing drawing, geometry, formula and export tools together in one release. It keeps the same [drawing formats](docs/FILES.md) and local data folders.

- Draw on an infinite canvas with pressure-sensitive ink, custom RGB colors, highlighting, two erasers, snapping and undo.
- Measure and edit segments and circles. Construct midpoints, perpendiculars, bisectors, intersections and circumcircles from a selection.
- Mix handwriting with images, text and editable formulas. Search 100 formulas offline by English or Russian keywords.
- Keep personal notes locally, attach a note to a drawing and switch between open documents.
- Preview print regions, select PDF pages and export a selection to PDF, PNG or JPEG.
- Reuse cached pixels when drawing and erasing on dense canvases.

### Known limits

- Sheets share an infinite canvas. Independent notebook pages and PDF import are planned.
- The formula editor supports a subset of LaTeX. New constructions are independent of their source objects.
- Linux desktop and physical pen behavior still need [manual checks](docs/INPUT.md).

See the [user guide](README.md) for shortcuts and the editable example.
