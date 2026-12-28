# Lemma++ drawings

Lemma 0.5.0 - Beta reads formats **1–3**. The [example drawing](../samples/right-triangle.lemma) remains in format 1 for compatibility testing. Use **Save as** to preserve a copy for older versions.

Files with a **This drawing** annotation use format **3**, so an older reader cannot silently drop the notes when saving. The optional `notes` field holds up to 65,536 UTF-16 code units. Drawings without notes use format **2**. Formula source stays in the text asset. Sheets use the same ordered frames as PDF export. Standard A4, A5 and Letter frames use four canvas units per millimetre. Their dimensions determine the size and orientation on export when **Match sheet sizes** is on. Custom crops use the selected fallback size.

## From Ctrl+S to disk

1. [MainWindow.Files.cs](../src/LemmaPlusPlus.Desktop/Views/MainWindow.Files.cs) finishes the current stroke and takes a snapshot. The file picker asks for a destination on the first save or on **Save as**.
2. [DrawingViewModel.Files.cs](../src/LemmaPlusPlus.Desktop/ViewModels/DrawingViewModel.Files.cs) captures the view and a reference to the immutable stroke list. The UI can compare it with the saved revision after undo.
3. [LemmaFile.cs](../src/LemmaPlusPlus.Core/Files/LemmaFile.cs) writes a complete temporary sibling archive, flushes it, reads it back and checks the destination's size and modification time. A mismatch cancels the replacement. Save to a different name if the original was edited outside the app.
4. The app replaces the destination and clears the drawing's local crash copy. The timestamp and size check is a safeguard for ordinary external edits. It cannot detect every simultaneous write, so avoid editing one file in multiple processes.

## Archive contents

| Entry | Fields |
| --- | --- |
| `manifest.json` | `version`, `id`, `title`, `paper` |
| `surfaces/canvas.json` | `showGrid`, `gridSpacing`, `ink`, `view`, `strokes`, optional `customColor`, `printFrames`, `assets` and `notes` |

Version 2 adds an opaque ARGB override for the next stroke and up to 100 ordered PDF frames in document coordinates. A Stamp stroke references an asset by zero-based index. Its two points are the centre and the midpoint of the right edge. The asset holds its aspect ratio and either plain text (up to 4,096 characters) or an embedded PNG (up to 12 MiB and 16 megapixels). Copies share an asset. Total image area is limited to 48 megapixels. The JSON size limit still applies, including Base64 expansion. Fonts come from the system, so text may look different on another computer.

The paper is Canvas, Blank, GridPaper or DarkGrid. Grid spacing is measured in document units. At 100% one unit is one logical pixel. The viewport applies `screen = document × zoom + translation`. The current palette index applies to the next stroke.

Each stroke stores a kind, a packed 32-bit ARGB colour, a width and a sequence of points. Each point has X and Y coordinates and optional pressure. Ink and Highlighter store a polyline. Point stores one location. Segment stores its two ends. Circle stores its centre and a point on the circumference. Highlighter width is already expanded. The renderer applies transparency once per stroke.

The reader accepts two named entries and reads them in memory. It limits the manifest to 4 KiB, surface JSON to 48 MiB, the title to 48 characters, and the drawing to 100,000 strokes and 600,000 samples. Larger drawings need to be split before saving. Newer format versions and malformed files are rejected. Undo history and active selections are session state.

## Local data

Windows uses `%LOCALAPPDATA%\Lemma++`. Linux uses the .NET application data directory, normally `~/.config/Lemma++`. The app keeps this information outside shared files.

| Location | Purpose |
| --- | --- |
| `settings.json` | Input, grid and workspace defaults, favorite and recent formula IDs |
| `recent.json` | Up to 50 saved paths with title, paper, favourite flag and time of last use |
| `Notes/*.json` | One file for each personal note, including items in Trash |
| `Recovery/*.recovery` | Complete local copies of changed drawings, using the same archive format |

[SketchLibrary.cs](../src/LemmaPlusPlus.Desktop/SketchLibrary.cs) writes changed snapshots off the UI thread every 15 seconds by default and when returning Home. These copies contain actual drawing data. A crash can lose edits since the last completed snapshot. Opening a recovered entry makes a separate unsaved drawing. Save it to a new location. Saving or explicitly discarding the changes removes its recovery copy. The Settings test area never produces a recovery file.

[NoteStore.cs](../src/LemmaPlusPlus.Desktop/NoteStore.cs) stores **My notes** as unencrypted JSON in the user profile. Copy the Notes directory to back up personal notes. The editor saves after 450 ms of inactivity and when leaving a note. If another window has changed the same note, use **Save copy** to keep both versions. Trash keeps notes until restored or permanently deleted.
