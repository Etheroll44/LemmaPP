# Lemma++ feature plan

[Roadmap](../ROADMAP.md) · [Engineering choices](TECHNOLOGY.md) · [Input checks](INPUT.md)

**Who it serves first** · Students, tutors and anyone working through mathematics with a pen. The first useful session starts with a blank canvas and ends with an editable solution someone can reopen tomorrow.

## A typical session

Open **New Canvas**. Choose a pen, write the problem and turn on a square grid. Draw the figure with segments and a circle, then hide the grid to write a proof. Pan to the right for scratch work. Lasso the figure and move it closer to the proof. Save the document, close it and pick up exactly where you left off.

The editor works locally without an account. A mouse and keyboard can reach every essential command. Pen input is a primary way to work in the desktop editor.

## Design goals

The following inventory combines existing features with plans. See the [user guide](../README.md) for the controls available in this beta and the [roadmap](../ROADMAP.md) for future work.

### Infinite canvas

- **Navigation** — Pan with the hand tool or Space and drag. Zoom around the pointer. Fit the drawing and return to the last view. Keep the grid aligned to document space.
- **Ink** — Pressure-sensitive or fixed-width pen, highlighter, colour and width presets, adjustable smoothing, pressure curve and a small pen test area. A tap produces a dot. Holding an assigned button temporarily erases or pans.
- **Editing** — Whole-stroke eraser, undo and redo, lasso, move, duplicate and delete. One gesture produces one undo step.
- **Geometry** — Points, line segments and circles defined by a centre and a point. Preview each construction. Snap to grid points or endpoints, show the target and allow snapping to be disabled. Never snap handwriting by default. Early snapping places points without persistent dependencies.
- **Files** — New, open, recent, save, save as, unsaved changes warning and local recovery. Reopen an editable document on either target OS.

### Workspace and printable selections

- Add typed text, image insertion, paste, selection scaling and rotation, partial erasing and ruler-straight lines from a held stroke. Make shape correction optional.
- Add tabs, focus mode, quick commands, a movable tool palette and configurable shortcuts. Keep tool settings when switching between pen and eraser.
- Place numbered print frames over the canvas. Move, resize, reorder and preview them. Each frame produces a PDF page. Exclude work outside the frame. Let users print the grid, keep the original theme or adapt ink to white paper. Preserve the editable original.

### Notebooks

- Offer A3, A4, A5 and custom widths and heights, in portrait or landscape. Change paper colour, lines, dots or grid independently per page. Set spacing, contrast and whether the ruling prints.
- Manage page order, per-page backgrounds and user templates. Copy selections between canvas and notebook. Export the entire notebook, a range or selected pages in order.
- Add named layers with ordering, visibility and locking. Keep diagrams separate from calculations. Add a favourite documents list.

### Construction tools

- Add a ruler, compass, protractor, rays, full lines, arcs, polygons, angle marks, dashed edges, labels, coordinate axes and length and angle readouts.
- Add midpoint and intersection snapping, parallel and perpendicular constructions, angle bisectors, medians and altitudes. Support typed dimensions where useful.
- Define what happens when inputs coincide or lines become parallel. Make a construction easy to cancel and undo. Persistent relationships that recompute an entire figure belong to a later geometry project.

### Formula library

- Search offline by topic, name, alias or symbol. Browse algebra, trigonometry, plane and solid geometry, vectors, probability and calculus. Grow a reviewed collection in small topic packs.
- Show mathematical notation, variable meanings, conditions of use, a worked example and a reference. Add favourites and personal entries.
- Insert an editable formula with its LaTeX source. Retain the inserted version when the library changes. Show a clear error for unsupported notation and keep the original text available for editing.

**Example entry** · The quadratic formula

| Field | Example |
| --- | --- |
| Stable identifier | `algebra.quadratic.roots` |
| Search terms | quadratic formula, roots, discriminant |
| Applicable equation | ax² + bx + c = 0, with real coefficients and a ≠ 0 |
| Formula | x = (−b ± √(b² − 4ac)) / (2a) |
| Conditions | Two real roots when the discriminant is positive, one repeated real root at zero, no real roots when negative. |
| Worked example | x² − 5x + 6 = 0 gives D = 25 − 24 = 1, so x = (5 ± 1) / 2. The roots are 2 and 3. |

The first catalog should favour correct conditions and examples over a large entry count. Keep formula names and explanations translatable independently of the math.

### Practice papers

Open an existing PDF as a notebook background. Keep the source intact, lock the background and store annotations separately. Add blank working pages between questions. Save an editable copy and export the marked-up result. Test rotation, page sizes, cropping and legibility before committing to a reader library.

### Russian and accessibility

English is the source language for UI, documentation and catalog entries. Extract strings from the first screen. Add the Russian UI, help, search aliases and formula descriptions after the English workflows settle. Keep mathematical values, file structure and user text independent of locale.

Support keyboard navigation, readable focus indicators, descriptive control names and scaling throughout development. Test longer Russian labels, decimal separators, Cyrillic filenames, font coverage and left-handed layouts before 1.0.

## Settings map

| Section | Contents |
| --- | --- |
| General | Language, theme, startup behaviour, recent documents |
| Workspace | Background, grid type and spacing, tabs, zoom and panel placement |
| Pen & Touch | Pressure curve, smoothing, test field, buttons, device profiles, pen-only writing and two-finger gestures on touch-enabled hardware |
| Construction | Units, precision, snap targets, snap distance and optional shape correction |
| Formulas | Catalog packs, personal entries, favourites and typesetting preferences |
| Shortcuts | Rebind commands, identify conflicts and restore defaults |
| Saving & PDF | Recovery interval, page defaults, print palette and grid visibility |

## Visual identity

The project uses **Lemma++** as its brand and `LemmaPlusPlus` in C# identifiers. The chosen **Prism** mark keeps the intersecting triangles and offset plus signs. Use the [PNG](../assets/branding/lemma-plus-plus-prism.png) for the interface and the [ICO](../assets/branding/lemma-plus-plus-prism.ico) for the Windows executable.

Keep the approved graphite workspace and violet active controls. Set the window to `#1E1E23`, panels to `#25252B`, the plain canvas to `#303035`, dividers to `#3B3B44`, accents to `#AB8CFF` and primary text to `#ECECF1`. Pair colour with an outline or icon to indicate selection. Use Inter or a system fallback with Cyrillic coverage.

## Future directions

| Direction | A useful first experiment |
| --- | --- |
| macOS | Package the same editor and repeat the pen, file, shortcut and PDF checks on a Mac. |
| Graphs and dynamic geometry | Plot a function with discontinuities, or move a triangle vertex and watch a dependent median follow it. |
| Brainstorming | Try a local board with movable sticky notes, connectors, groups and presentation frames. Test whether a small group can explain a decision from it. |
| Shared sessions | Investigate simultaneous editing, participant permissions, conflict handling and offline changes only after the local board proves useful. |

Symbolic solving, handwriting recognition, cloud accounts and a plugin system remain possible extensions. None is needed to complete the first mathematical workflow.
