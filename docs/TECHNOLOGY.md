# Lemma++ engineering choices

[Roadmap](../ROADMAP.md) · [Feature plan](PRODUCT.md) · [Input checks](INPUT.md)

See the [current release notes](../CHANGELOG.md) for supported tools and limits.

## Core stack

| Area | Choice | Why it fits |
| --- | --- | --- |
| Language and runtime | [C# 14](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-versioning) on [.NET 10 LTS](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) | One language for the desktop shell, geometry, ink and tests. The .NET 10 support window runs through November 2028. |
| Desktop UI | [Avalonia 12](https://www.nuget.org/packages/Avalonia/) with AXAML and [CommunityToolkit.Mvvm](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/) | Style the charcoal interface once. Bind commands, settings and tabs in the shell. Handle high-frequency input directly in the canvas control. |
| Drawing | One custom Avalonia control and [SkiaSharp](https://docs.avaloniaui.net/docs/graphics-animation/custom-rendering) | Cache the viewport and add new samples as they arrive. Draw temporary selection and construction guides above the cached layer. |
| PDF export | [SKDocument.CreatePdf](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.skdocument.createpdf) | Replay the same geometry into a print canvas. Inspect the PDF to verify that ordinary strokes and shapes stay vector paths. Some effects can rasterize. |
| Files | `System.Text.Json` and `System.IO.Compression` | Keep a versioned manifest, editable content and optional assets in one portable archive. |
| Language resources | [ResX](https://docs.avaloniaui.net/docs/app-development/localizing) | English defaults in `Strings.resx`. Add `Strings.ru.resx` with the same keys when the English flows settle. |
| Development | .NET CLI, NuGet, Git, VS Code with C# Dev Kit and Avalonia support | Use VS Code for development and Git messages. Keep the same build and test commands available in a terminal and CI. |
| Tests | xUnit, [Avalonia.Headless.XUnit](https://docs.avaloniaui.net/docs/testing/headless-xunit), [GitHub Actions](https://docs.github.com/en/actions/tutorials/build-and-test-code/net) | Test the model and UI on Windows and Linux. Keep a separate physical pen test record. |

The shared versions live in [Directory.Packages.props](../Directory.Packages.props). Each project has a NuGet lock file. The Windows publish profile includes only native libraries for the build machine's architecture.

### Why choose C# here?

The project is also a way to learn techniques used in games. A zoomable view needs camera transforms. A lasso needs hit testing. A large document needs visibility queries. Smooth handwriting requires attention to input sampling, frame time and allocations. All four can be built and profiled directly in C#.

If a tablet feature fails, isolate the cause in the driver, event delivery or drawing code. Keep hardware workarounds inside the input adapter.

## Code boundaries

Desktop captures pointer input. Core converts positions to double-precision document coordinates and stores immutable strokes. Mouse samples carry no pressure. No tablet identifier enters the data model. One document unit equals one logical screen pixel at 100%.

HomeViewModel owns the session. Each sketch and the test pad have a separate DrawingViewModel, InkEditor and InkDocument. The document shares unchanged list branches across history snapshots. Each sketch has a 128-edit undo limit. WorkspacePreferences is shared. SettingsStore writes changed preferences via a temporary file when closing Settings, returning Home or closing the window.

The renderer receives immutable frames. A series identifier stays constant for appended samples and strokes. InkLayer tracks the last completed stroke and the sample count of the live stroke, so skipped frames and pen-up can use the same path. Whole-device-pixel pans reuse the overlap and rasterize newly revealed strips. The main raster has a target budget of 16 million pixels. See the [benchmark](../CONTRIBUTING.md#measure-drawing-cost).

The eraser groups consecutive strokes in batches of 32 for one gesture and checks only groups overlapping the tip's swept bounds. Partial cuts process hits in reverse paint order, keeping indices valid when a stroke splits into multiple pieces. The preview tracks the last 16 changed areas so the renderer can catch up across skipped frames. Whole-stroke erasing uses the difference between the previous and current hidden sets. Small changes replay overlapping strokes into a temporary padded surface to avoid seams. Large changes, history gaps, grid changes and zoom changes trigger a full redraw.

The following boundaries describe the intended editor as it grows.

| Responsibility | Owns | Test case |
| --- | --- | --- |
| Document | Stable object IDs, strokes, shapes, text, formula source, page order, export frames | Save and reload a two-page exercise without losing any editable objects. |
| Editor | Tool state, selection, gestures, undo and redo | Undoing one line removes exactly one stroke, including all its pressure samples. |
| View | Pan, zoom, transforms and visible bounds per tab | Zooming keeps the document point under the pointer stationary. |
| Renderer | Geometry, brushes, clipping, screen and print palettes | A print preview changes ink contrast without changing the saved document. |
| Shell | Home, tabs, menus, panels, shortcuts, accessible labels and translations | Changing language leaves filenames, formulas and measurements intact. |
| Platform services | Pointer events, file dialogs, paths, fonts, recovery and packaging | Capture loss and switching applications never leave the pen drawing. |

Keep the document independent of Avalonia controls and Skia handles. A drawing tool receives document coordinates. Completing an action produces a single undoable edit. A selection drag shows a preview until release. This also keeps future board tools independent of the math catalog.

## Ink and coordinates

1. Capture input type, pointer ID, timestamp, position and any available pressure, tilt, eraser and button data. Distinguish an unavailable pressure channel from a real zero.
2. Convert screen coordinates to document space once. Use double precision in canvas units. Subtract the view origin before rendering to preserve small details far from the origin.
3. Keep the sampled stroke and brush settings. Use pressure to adjust segment width. Draw a dot for a single contact. Keep smoothing adjustable so small subscripts survive.
4. Draw active ink immediately. Commit one stroke on release and repaint the affected area. Profile large documents before adding a spatial index or tile cache. Cached pixels can always be rebuilt.
5. Use the same geometry for screen, preview and PDF. Convert millimetres to PDF points with `mm × 72 / 25.4`. Clip each export frame and apply the print palette to a copy of the drawing commands.

## Document and recovery

The [file format](FILES.md) uses two entries in a ZIP archive. Each .lemma file contains one drawing with embedded assets, optional drawing notes and ordered print frames.

| Archive entry | Contents |
| --- | --- |
| `manifest.json` | Format version, document ID, title and paper kind |
| `surfaces/canvas.json` | Grid settings, viewport, palette index and ordered strokes |

Write a complete temporary sibling file, check it, then replace the saved file using the platform's safe replacement operation. Keep recovery snapshots separate. Test interrupted writes, unavailable space, unsupported future versions and broken archives. Preserve the last good file on failure. Keep device profiles, recent paths and UI language out of shared documents.

## Potential extensions

| Feature | First candidate | Decision test |
| --- | --- | --- |
| Formula catalog | The current catalog is compiled into the app. For a larger catalog, consider SQLite. Keep reviewed text files in Git and build a [SQLite FTS5](https://www.sqlite.org/fts5.html) index through [Microsoft.Data.Sqlite](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/). | Search English and Russian names and aliases offline. Check that the packaged SQLite build enables FTS5. Keep personal entries separate from catalog updates. |
| Formula rendering | [CSharpMath.SkiaSharp](https://www.nuget.org/packages/CSharpMath.SkiaSharp), with [MathJax SVG](https://docs.mathjax.org/en/latest/web/convert.html) as an alternative | Test fractions, radicals, matrices, integrals, Cyrillic labels, invalid input and PDF output on both systems. Check compatibility with the chosen Skia version. Always retain editable LaTeX source. |
| Existing PDF files | A separate PDF reader behind an adapter | Compare rendering quality, native dependencies, redistribution terms and the ability to preserve source pages. Test rotated and mixed-size pages. PDF creation alone covers only export. |

## What remains open

- Which Huion Inspiroy 2 controls and Debian 13 sessions pass the [physical input tests](INPUT.md)?
- Which formula renderer and PDF reader pass the compatibility trials?
- Which project license and distribution packages fit the intended GitHub release?

These decisions belong to their corresponding milestones.
