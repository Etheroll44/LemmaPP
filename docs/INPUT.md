# Manual checks for pen input and drawing

[Roadmap](../ROADMAP.md) · [Feature plan](PRODUCT.md) · [Engineering choices](TECHNOLOGY.md)

**Question** · Can someone solve a geometry problem on a blank infinite canvas without fighting the pen?

**Checking input** · Open **Settings → Pen test** for a dedicated pen test with a dot grid. The input monitor shows the type of the incoming event, coordinates, contact, pressure, tilt and buttons. A dash means no reading. Pen events can include default pressure or zero tilt even if the hardware does not report those values. Pen positioning was reported accurate on Windows. Physical pressure and tilt checks remain open.

## A repeatable exercise

> Draw a right triangle with legs of 3 cm and 4 cm. Label its vertices, find its hypotenuse and draw its circumcircle.

1. Enable **Grid** and **Snap**. Place two perpendicular legs six and eight cells long. Treat each cell as half a centimetre for this exercise. Connect the endpoints. Draw the hypotenuse in violet.
2. Hide the grid. Write the labels and `c² = 3² + 4² = 25`, then `c = 5 cm`. Add a tiny decimal point, a fraction, an index and two quick equals signs.
3. Use the midpoint of the hypotenuse as the centre of a circle through a vertex. Select the hypotenuse and choose **Mark midpoint**. Check the circle passes through all three vertices.
4. Pan away for scratch work. Zoom in on the exponent, erase only its stroke, undo, redo and restore. Move the diagram with the lasso, then undo the move.
5. Press **Ctrl+Shift+S** and save a new .lemma file. Close the window, restart and reopen the saved file. Check placement, stroke weights, colour, editability and grid preference. Repeat the test on the other operating system when available.

The [sample](../samples/right-triangle.lemma) has 26 editable objects. The [desktop tests](../tests/LemmaPlusPlus.Desktop.Tests/FileWorkflowTests.cs) select 14 of them, move the construction, save on exit, then reopen the file in another window and verify that the equation stayed in place.

For repeatable rendering measurements see the [benchmark](../CONTRIBUTING.md#measure-drawing-cost).

## Hardware checks

Test any pen that sends standard pointer events. Lemma++ does not enumerate hardware, check vendor IDs or require a specific driver. Use a mouse to verify the fixed-width fallback. A Huion Inspiroy 2 with **OpenTabletDriver (OTD)** is one possible manual test setup. The notes below apply only to that setup.

- **Debian 13** · Use the built-in [Artist Mode](https://opentabletdriver.net/Wiki/FAQ/Linux) for pen pressure. Check pen bindings if buttons fail to register.
- **Windows** · For pressure with OTD, use [Windows Ink with the WindowsInk plugin and VMulti](https://opentabletdriver.net/Wiki/FAQ/Windows).

| Environment | First check | Status |
| --- | --- | --- |
| Windows with OTD and Windows Ink | Pen versus mouse events, pressure ramp, hover, side buttons, scroller, display scaling | Pending |
| Debian 13 under X11 with OTD Artist Mode | System tablet recognition, then application pressure, tilt and buttons | Pending |
| Debian 13 under Wayland with XWayland | Repeat the same test and record any channel lost at the compatibility layer | Pending |
| Debian 13 with native Wayland | Test independently with Avalonia's optional backend and record the compositor | Pending |
| macOS | Repeat the exercise when a Mac and tablet are available | Later |

[Avalonia's pointer API](https://docs.avaloniaui.net/docs/input-interaction/pointer) exposes pen information. Its [Linux guide](https://docs.avaloniaui.net/docs/platform-specific-guides/linux) distinguishes the default X11 path from native Wayland. A working cursor alone does not demonstrate pressure support.

If a Linux test fails, compare the pressure reported by OTD, the virtual pen's system events and the in-app inspector. Debian provides [libinput tools](https://packages.debian.org/trixie/libinput-tools). Record the OTD version, output mode and bindings with the results.

### Suggested bindings to try

| Control | Action | Alternative |
| --- | --- | --- |
| Tip | Write or set a construction point | Left mouse button |
| First pen button, held | Temporary eraser | Eraser tool |
| Second pen button, held | Pan | Space and drag |
| Scroller | Zoom around the pointer | Zoom buttons |
| Two accessible tablet keys | Undo and redo | Ctrl+Z and Ctrl+Shift+Z |

Map the actual events the driver sends. Allow reassignment. A driver may translate a physical button into a key or mouse click. A single physical action must produce one edit.

## What to record

- **Precision** · Make 20 taps and 20 quick short strokes. Count missing, duplicated or connected marks. Target zero of each. Repeat after changing zoom and display scale.
- **Pressure** · Draw five light-to-heavy ramps, then use fixed-width mode. Record the observed range and whether the line varies smoothly. If pressure is absent, offer a fixed-width pen and flag the limitation.
- **Responsiveness** · Record typical and 95th-percentile frame times during writing and panning on a blank canvas and a repeatable scene of 10,000 strokes. Record display refresh rate and visible stroke count. A 60 Hz frame budget is about 16.7 ms. Frame time alone does not measure pen-to-screen latency.
- **Stability** · Switch windows mid-stroke, move beyond the canvas edge, unplug and reconnect the tablet. Check for stray connecting lines, duplicated mouse input and stuck tools.
- **Outcome** · Record the build, OS, desktop session, tablet variant, driver, scale, results and any workaround. Mark each channel verified, limited or untested. Keep untested combinations visible in release notes.

The prototype can settle the input strategy before the full interface is built. If the driver supplies pressure but the editor loses it, investigate the input adapter. If input is intact and ink lags, profile rendering and allocations first.
