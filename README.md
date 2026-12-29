# Lemma++

**Lemma++ 0.5.0 Beta** · [Download for Windows or Linux](https://github.com/Etheroll44/LemmaPP/releases/tag/v0.5.0-beta) · [Release notes](CHANGELOG.md) · **Made with AI**

A desktop sketchbook for handwritten notes and geometry. Built with C# 14, .NET 10, Avalonia and SkiaSharp.

You can work across tabs, mix handwriting with formulas and pictures, keep notes and export selected regions as PDF pages or images. Recent files, favourites and settings stay on this device. No account is needed.

![Right triangle, circumcircle and handwritten equation in Lemma++](docs/images/editor.png)

## Download and run

Open [**Assets** on the beta release page](https://github.com/Etheroll44/LemmaPP/releases/tag/v0.5.0-beta) and choose the **standalone** archive for your system. Both include .NET 10, so you can run Lemma++ without installing .NET or the SDK. The **Source code** archives are for developers.

| Platform | Archive | How to start |
| --- | --- | --- |
| Windows x64 | `Lemma-0.5.0-beta-win-x64-standalone.zip` | Choose **Extract All**, open the extracted folder and double-click `Lemma++.exe`. |
| Linux x64 (experimental) | `Lemma-0.5.0-beta-linux-x64-standalone.tar.gz` | Extract the archive and run `./Lemma++` in the extracted folder on a Linux desktop. |

Each archive contains the executable and a `licenses/` folder. If you have an earlier beta package, extract the new one into a fresh folder.

On Linux, open a terminal in the folder containing the download and run the following commands. The archive preserves the executable permission.

```sh
mkdir -p LemmaPP-0.5.0
tar -xzf Lemma-0.5.0-beta-linux-x64-standalone.tar.gz -C LemmaPP-0.5.0
cd LemmaPP-0.5.0
./Lemma++
```

If your extraction tool dropped the executable permission, run `chmod +x ./Lemma++` and try again. Windows launch was verified. The Linux package has been checked for format and permissions, but still needs a native desktop test.

**Opening an older drawing?** Use **Save as** to keep the original. This build reads [formats 1–3](docs/FILES.md). Saving a drawing with embedded notes uses format 3. Older builds may be unable to open the result.

**Try the [right triangle sample](samples/right-triangle.lemma).** Choose **Open file** on [Home](docs/images/home.png), select the example and press **F** to fit the drawing. Use **V** to draw a loop around the triangle and circle. Drag them away from the equation and use **Save as** to keep your own copy.

## Run from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Run the following commands in the repository root. The first restore needs access to NuGet.

```sh
dotnet restore LemmaPlusPlus.slnx --locked-mode
dotnet run --project src/LemmaPlusPlus.Desktop --no-restore
```

### Build a standalone executable

Run the command for your target platform from the repository root. The SDK downloads the runtime packs from NuGet on the first build. The platform-specific lock files go under `obj/` to keep the repository lock files intact.

```sh
dotnet publish src/LemmaPlusPlus.Desktop -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=none -p:NuGetLockFilePath=obj/standalone.lock.json -o artifacts/standalone/win-x64
dotnet publish src/LemmaPlusPlus.Desktop -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:PublishTrimmed=false -p:DebugType=none -p:NuGetLockFilePath=obj/standalone.lock.json -o artifacts/standalone/linux-x64
```

For distribution, rename `LemmaPlusPlus.Desktop.exe` to `Lemma++.exe` on Windows or `LemmaPlusPlus.Desktop` to `Lemma++` on Linux. Package the executable alongside `licenses/LICENSE.txt` and `licenses/THIRD-PARTY-NOTICES.txt`. Exclude debug symbols. Preserve mode `755` for the Linux executable in the tarball.

## Watch for changes

On Windows, double-click `watch.cmd` or run `.\watch.cmd` from the repository root in PowerShell. The script requests the .NET CLI and Avalonia build telemetry opt-outs for this session only. It does not need the Avalonia extension.

| Editing | Windows | Any platform |
| --- | --- | --- |
| UI or C# | `.\watch.cmd` | `dotnet watch --project src/LemmaPlusPlus.Desktop --no-hot-reload` |
| C# with Hot Reload | `.\watch.cmd hot` | `dotnet watch --project src/LemmaPlusPlus.Desktop` |

The default script rebuilds and restarts the app when you save a watched file, including `.axaml`. **Save your work before editing code.** A forced restart may bypass the exit prompt and discards test strokes. In Hot Reload mode, supported C# edits apply in place. After editing `.axaml` in that mode, press **Ctrl+R** in the watch terminal while the app is running. Stop either watcher with **Ctrl+C** in its terminal.

## Try it

1. Pick a template on [Home](docs/images/home.png) or press **Ctrl+N**. All four backgrounds support infinite navigation. Click the title to rename your sketch.
2. Switch on **Grid** and **Snap**. Choose the segment tool (**L**) and draw a triangle. Choose the circle tool (**C**) and drag from the centre to a vertex. Choose the pen (**P**) to label the diagram. Handwriting always stays free.
3. Use the lasso (**V**) to surround your diagram, then drag the selection. Tap a single stroke to select it. Press **Esc** to deselect.
4. Save with **Ctrl+S** and star the sketch. Use **Esc** or the back arrow to return Home. Close the app and reopen the saved drawing from **Recent** or **Favorites**.

## Tools, notes and formulas

The rightmost toolbar button opens the side panel. Wide windows show it automatically. Drag its left edge or use **Settings → App → Tool panel** to set a width of 224–600 px. Double-click the edge to restore 256 px. The panel takes at most half the window. Narrowing the window keeps your preferred width for later. **Tool** follows the selected tool. Select ink with the lasso and use the panel to copy, rotate, resize, recolour or save the selection as transparent PNG or JPEG with the paper background.

Press **∑** or **Ctrl+M** to search 100 formulas offline. Try **Heron** or **герон**, filter by category and read the conditions beside the preview. Use **↑** and **↓** to browse, **Enter** to insert, or **Edit first** to change the expression. The star saves a favorite on this device. **Recent** keeps the last 12 choices.

![Offline formula library](docs/images/catalog.png)

Use **T** on the toolbar or **Ctrl+T** to add text. Wrap inline math in dollar signs, for example `Area $S=\pi r^2$`. Open **Library** to insert at the caret or replace selected text. **Esc** returns to the draft. The built-in renderer supports a subset of LaTeX including fractions, roots, scripts, Greek letters and common operators. Unsupported commands stay visible as source. Select a label and press **Enter** to revise it.

![Inline formula editor](docs/images/math.png)

Drop a PNG, JPEG, BMP, WebP or GIF onto the canvas or paste it with **Ctrl+V**. A drop uses the first file. Animated GIFs use the first frame. Each image must fit within 16 megapixels and 12 MiB before and after conversion to PNG.

## Notes

Click the note icon beside the image button, open **Notes** on Home or use **Ctrl+Shift+N**. The first time you open Notes, you can start typing immediately.

- **My notes** autosaves personal notes locally across drawings and sessions. Choose **+ New** or press **Ctrl+N**. The title is optional. Pin a note, change its colour or move it to Trash. Open Trash to restore a note or confirm permanent deletion.
- **This drawing** opens the annotation stored in the current `.lemma` file, including notes written in earlier versions. Press **Ctrl+S** to save the drawing. Anyone who receives the drawing can read this annotation. Both types of notes stay outside PDF and image exports.
- Use the checklist button or **Ctrl+Enter** to add or tick a task. Click a checkbox to toggle it. **Enter** continues a list and a second **Enter** on an empty item ends it.
- Press **Ctrl+F** to search titles and text. **Enter** opens the first result. Press **Esc** or click outside the popup to return to the canvas.

![Personal notes and search above a drawing](docs/images/note-list.png)

## Draw to scale

Choose **L** for a segment or **C** for a circle. While dragging, the readout uses the original grid spacing even at a zoom level where some grid lines are hidden. One unit equals one original grid square. Hold **Shift** or turn on **15° steps** in the Tool panel to constrain a segment's direction. The start still snaps. The angle takes priority at the far end.

With the lasso, tap a segment or circle. Open **Tool** at the right to set length and angle or radius. A positive angle turns counterclockwise, so 0° points right and 90° points up. Both `7.5` and `7,5` work. Press **Enter** to apply or **Esc** to discard the input. The first point or circle center stays fixed.

![Adjust a radius segment in grid units](docs/images/geometry.png)

### Construct from a selection

Choose the lasso, tap an object, then **Shift**-click another one. With a pen you can enable **Multi-select** in the Tool panel and tap each object. Tap again to remove an item. Switch Multi-select off to drag the group.

Hover over a construction button in **Tool** to preview it, then click to draw in the current ink. These actions also appear in **Commands**. Each result is a separate object. Moving the original figure later leaves the result in place.

| Selected objects | Available constructions |
| --- | --- |
| One segment | Midpoint or perpendicular bisector |
| One circle | Center or radius |
| Two points | Connecting segment or midpoint |
| Point and segment | Perpendicular to the line or a parallel through the point |
| Two crossing segments | Intersection point |
| Two segments sharing an endpoint | Angle readout and internal angle bisector up to the opposite side |
| Three non-collinear points | Circumcircle |

For an altitude, select a side and a point at the opposite vertex, then click **Drop perpendicular**. The foot can land beyond the end of the side in an obtuse triangle.

![Preview an altitude before drawing it](docs/images/construction.png)

## Prepare a solution for print

Choose **+ A4 sheet** on Home for a squared sheet or open [**Pages**](docs/images/pages.png) in any drawing. Choose A4, A5 or Letter, optionally select **Landscape**, then choose **Add sheet**. **Resize current frame** changes the print boundary and leaves all ink in place. Enlarging a frame can include ink from another sheet. Sheets are print frames on one continuous canvas with a shared background. Use the arrows or **Page Up / Page Down** to move between sheets and click the page count to fit a sheet. The surrounding space remains editable.

1. Press **Ctrl+P** or choose **Export PDF**. With no frames the entire drawing fits on one page.
2. Drag a rectangle around the diagram. Choose **Add frame** and drag around the solution. Drag a corner to resize a page, then use **Earlier** or **Later** to reorder it. Frame edits have their own undo and redo while this view is open.
3. Check [**Preview**](docs/images/print.png) and click a thumbnail to visit that page. **Match sheet sizes** keeps each standard sheet’s size and orientation. Choose a fallback size for custom frames or turn matching off to use a single size throughout. Light strokes darken on white by default. **Keep original colors** preserves the paper and ink. The grid is optional.
4. Under **Export pages**, choose **All pages**, **Current page** or **Custom range**. For example, `3, 1-2, 2` prints pages 3, 1, 2 and a second copy of 2. Descending ranges work too. Each PDF can have up to 100 pages. The drawing keeps its original order.
5. Choose **Export PDF…** to write the PDF. Return to the drawing and save the editable file to keep the frame positions.

To print only selected objects, use the selection tool and choose **PDF** under **Export selection** in the tool panel. This opens a separate preview. Any frames drawn here expire when you leave it.

![Choose pages in PDF preview](docs/images/range.png)

## Files and recovery

Use **Ctrl+O** to open a drawing and **Ctrl+Shift+S** to save a copy. Lemma++ checks the new archive before replacing the previous file. A file that has changed on disk needs a separate save location.

Changed drawings get a local recovery copy every 15 seconds by default and when returning Home. After an interruption, look for **Recovered drawing** under **Recent**. Open it and choose **Save as**. The latest few strokes may be missing. **Discard** on exit removes recovery copies for those unsaved changes. Save important work explicitly.

## Controls

| Action | Controls |
| --- | --- |
| Sketch tabs | **Ctrl+N** creates a canvas. **Ctrl+Tab** and **Ctrl+Shift+Tab** cycle through tabs. **Ctrl+W** closes one. |
| Focus | **F11** toggles the floating toolbar. Move it by its dotted handle. |
| Search | **Ctrl+K** searches commands, tools and open tabs. Use the arrow keys and Enter, or click a result. |
| Colour | **Ctrl+Shift+C** or the multicolour ring opens [RGB and HEX](docs/images/rgb.png). **Apply** changes the next stroke. To change existing ink, select it and use **Edit → Apply current color**. |
| Text and pictures | **Ctrl+T** adds text. **Ctrl+Enter** applies it. **Ctrl+I** inserts a local image. |
| Clipboard | **Ctrl+C / X** copy or cut the selection. **Ctrl+V** pastes editable objects or imports a newly copied image, file or text. **Ctrl+Shift+V** requests the system representation. |
| Transform | **Edit** scales and rotates a selection. **Ctrl+R** rotates clockwise by 15°, **Ctrl+Shift+R** counterclockwise. |
| Pan | Hand (**H**), middle drag or hold **Space** and drag |
| Zoom | Wheel at pointer or footer **−** and **+** at the centre |
| Fit or reset | **F** fits the drawing. **Ctrl+0** or the zoom percentage returns to the origin at 100%. |
| Write and erase | **P** for pen, **M** for highlighter, **E** for whole-stroke eraser. Press `[` or `]` to adjust stroke width (0.5–12 px) or eraser diameter (2–96 px). The eraser ring stays the same size on screen when zooming. |
| Construct | **D** for point, **L** for segment, **C** for circle |
| Select and edit | **V**, **Ctrl+A**, **Ctrl+D** to duplicate, **Delete** to remove |
| Undo and redo | **Ctrl+Z**, **Ctrl+Y** or **Ctrl+Shift+Z**. The last 128 edits include clearing the sketch. |

## Settings

Open [**Settings**](docs/images/drawer.png) from Home, the sliders button beside **Export PDF** or **Ctrl+,**. Settings slide over the right 40% of the window. Press **Esc**, click the arrow or click outside the drawer to return. Under **App**, choose the new tab background, recovery interval (5–60 seconds), wide-screen panel, page edges and status bar.

**Tool shortcuts** remaps the eight tool letters. Pressing a letter assigned to another tool swaps the two. **F** always fits the drawing. **Ink** also has two optional switches. **Partial eraser** cuts pen and marker strokes while geometry and labels erase as whole objects. **Hold for a line** straightens a near-straight pen stroke after a 600 ms pause.

Choose **Pen test** to check your tablet. The test pad is separate from all sketches. Pick a starting ink colour and toggle **Canvas grid** here to set defaults for new graphite canvases. Blank paper and the two grid templates retain their own backgrounds. **Pen pressure** varies width with pressure. **Pen only** prevents mouse drawing.

Under [**Ink**](docs/images/ink.png), select a width preset, soften jitter with smoothing, tune the pressure curve or enable the pen barrel button as a temporary eraser. Smoothing starts at zero. Highlighter strokes are translucent and four times the chosen pen width.

Under **Canvas**, adjust grid spacing for new drawings, reverse wheel zoom or choose snapping targets. Geometry points within ten screen units take priority over visible grid intersections. Turn **Snap** off in the editor for free placement.

![The isolated pen test in Settings, with pressure and pen-only controls](docs/images/settings.png)

Closing Settings, returning Home or closing the window saves changed preferences in `%LOCALAPPDATA%\Lemma++\settings.json` on Windows or the user configuration directory under `Lemma++/settings.json` on Linux. Use **Canvas → Restore defaults** to reset them. The recent file list and recovery files are stored separately.

The monitor reads standard pointer events. Platform defaults may appear as constant pressure or zero tilt. A Windows user confirmed accurate pen positioning. The automated tests simulate input. Verification of physical pressure, tilt and Linux desktop behaviour remains open.

## Follow one stroke through the code

| Step | File | What to look for |
| --- | --- | --- |
| Start | [Program.cs](src/LemmaPlusPlus.Desktop/Program.cs) and [App.axaml.cs](src/LemmaPlusPlus.Desktop/App.axaml.cs) | Start Avalonia and create the main window. |
| Home | [MainWindow.axaml](src/LemmaPlusPlus.Desktop/Views/MainWindow.axaml) and [HomeViewModel.cs](src/LemmaPlusPlus.Desktop/ViewModels/HomeViewModel.cs) | Open a sketch, return to the menu or visit the isolated pen test. |
| Layout | [DrawingView.axaml](src/LemmaPlusPlus.Desktop/Views/DrawingView.axaml) | Place the drawing surface, buttons and live values. |
| Input | [InkPad.cs](src/LemmaPlusPlus.Desktop/Controls/InkPad.cs) | Turn press, move and release into samples. |
| Gestures | [InkEditor.cs](src/LemmaPlusPlus.Core/Ink/InkEditor.cs) | Preview and commit one action per gesture. |
| State | [InkDocument.cs](src/LemmaPlusPlus.Core/Ink/InkDocument.cs) | Keep immutable strokes and an undo history. |
| Drawing | [InkLayer.cs](src/LemmaPlusPlus.Rendering/InkLayer.cs) and [InkRenderer.cs](src/LemmaPlusPlus.Rendering/InkRenderer.cs) | Reuse cached pixels and draw the latest samples. |
| Live values | [DrawingViewModel.cs](src/LemmaPlusPlus.Desktop/ViewModels/DrawingViewModel.cs) | Store the sketch state and update the input monitor. |
| Preferences | [SettingsStore.cs](src/LemmaPlusPlus.Desktop/SettingsStore.cs) | Read and replace local settings. |
| Save and open | [LemmaFile.cs](src/LemmaPlusPlus.Core/Files/LemmaFile.cs) and [MainWindow.Files.cs](src/LemmaPlusPlus.Desktop/Views/MainWindow.Files.cs) | Validate documents, present file dialogs and handle closing. |
| Recovery | [SketchLibrary.cs](src/LemmaPlusPlus.Desktop/SketchLibrary.cs) | Keep local recovery copies and recent paths. |

The test and benchmark commands are in [Contributing](CONTRIBUTING.md).

[Roadmap](ROADMAP.md) · [Features](docs/PRODUCT.md) · [Architecture](docs/TECHNOLOGY.md) · [Input checks](docs/INPUT.md) · [Changes](CHANGELOG.md)
