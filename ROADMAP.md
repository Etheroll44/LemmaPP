# Lemma++ roadmap

**Lemma 0.5.0 - Beta** · [Release notes](CHANGELOG.md) · [Feature plan](docs/PRODUCT.md) · [Engineering choices](docs/TECHNOLOGY.md)

## Before a stable desktop release

- [ ] Open the [example drawing](samples/right-triangle.lemma) on Windows and Linux. Edit it on each system and check the round trip, including embedded images and formulas.
- [ ] Test [pen input](docs/INPUT.md) on real tablets. Record pressure, buttons, hover, display scaling and Linux session type.
- [ ] Exercise autosave recovery, file conflicts, malformed input and mixed-size PDF export with longer documents.
- [ ] Verify desktop packaging, accessibility, keyboard navigation and upgrade behavior.

## Planned work

| Area | A useful check |
| --- | --- |
| Notebooks | Combine blank and squared pages. Duplicate or reorder a page with its contents and print a range. |
| Practice papers | Import a PDF, annotate it, add a working page and save a separate copy. |
| Geometry | Add labels, rulers and optional links between constructions and their source points. |
| Formulas | Expand supported notation, examples and personal entries while preserving editable source. |
| Russian interface | Switch languages and reopen the same exercise without changing numeric values or formula source. |
| Distribution | Provide packages that include the runtime and document upgrades. |

Future experiments include macOS, graph plotting and a shared-screen board with movable notes and connectors.
