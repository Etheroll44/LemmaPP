# Working on Lemma++

Use the .NET 10 SDK from the repository root. Open `LemmaPlusPlus.slnx` in your editor. The project keeps the interface, code and documentation in English.

## Check a change

```sh
dotnet restore LemmaPlusPlus.slnx --locked-mode
dotnet build LemmaPlusPlus.slnx -c Release --no-restore
dotnet test LemmaPlusPlus.slnx -c Release --no-build
```

The desktop tests render through Avalonia Headless and Skia. They need no display or pen. To capture Home, Settings, Ink, Workspace or the geometry exercise, set `LEMMA_SCREENSHOT`, `LEMMA_PEN_SCREENSHOT`, `LEMMA_INK_SCREENSHOT`, `LEMMA_OPTIONS_SCREENSHOT` or `LEMMA_EDITOR_SCREENSHOT` to an absolute PNG path in an existing folder before running the tests. The test overwrites that file. Set `LEMMA_SAMPLE_DIRECTORY` to a separate existing output folder to generate an editable `right-triangle.lemma`. Keep local captures in `artifacts/`.

The [checked-in example](samples/right-triangle.lemma) is an interoperability fixture. A fresh window must be able to move the construction, save and reopen the file. Other .lemma documents, recovery copies and temporary writes are ignored by Git.

The [CI workflow](.github/workflows/ci.yml) uses [checkout](https://github.com/actions/checkout) and [setup-dotnet](https://github.com/actions/setup-dotnet) to repeat the checks on Windows and Ubuntu. Physical pen support requires [manual verification](docs/INPUT.md).

## Measure drawing cost

The eraser cases measure movement and release separately. Movement advances the tip ten pixels per frame and includes pointer processing in the editor and drawing the preview. Release measures the commit and the next frame after the preview has been drawn. Use the same build configuration and screen size when comparing runs.

The opt-in [benchmark](tests/LemmaPlusPlus.Rendering.Tests/InkBenchmark.cs) draws a deterministic scene with 2,000 pressure-sensitive strokes of 24 samples each on a 1280 × 720 CPU bitmap. Each case warms up for four frames and records 30 frames. Compare the median and 95th percentile on the same machine. The measurements exclude pointer delivery, GPU upload, composition and display latency.

Run this in PowerShell after a Release build. Use an absolute output path to an existing folder.

```powershell
New-Item -ItemType Directory -Force artifacts | Out-Null
$env:LEMMA_BENCHMARK = Join-Path (Get-Location) 'artifacts/ink-timings.txt'
dotnet test tests/LemmaPlusPlus.Rendering.Tests -c Release --no-build
Get-Content $env:LEMMA_BENCHMARK
Remove-Item Env:LEMMA_BENCHMARK
```

## Repository and builds

Keep the solution, source projects, tests, configuration, approved artwork, documentation and dependency lock files together in Git. Review `git status --short` before committing. Keep private notes, credentials and signing files outside version control.

The [ignore rules](.gitignore) exclude intermediate files in `obj/`, normal build output in `bin/` and local deliveries in `artifacts/`. The Windows publish command in the [README](README.md) creates a runnable folder. For a public build, review the project licence and third-party notices, then attach the complete zipped folder to a [GitHub Release](https://docs.github.com/en/repositories/releasing-projects-on-github/about-releases). Include the target architecture and .NET requirement.

## Keep changes independent

| Area | Responsibility |
| --- | --- |
| `Core` | Plain C# data and operations. Keep UI and graphics dependencies out. |
| `Rendering` | Draw snapshots with SkiaSharp. The caller owns the canvas. |
| `Desktop` | Avalonia controls, layout, input and view models. Keep visible strings in `Resources/Strings.resx`. |
| `tests` | Mirror each source project. Add a regression test when fixing a bug. |

When several people work in parallel, agree on the shared types first. Keep each change focused on one behaviour. Coordinate changes to the solution, package versions and shared input types. Review the combined build before merging.

Edit shared package versions in `Directory.Packages.props`. After an intentional version change, run `dotnet restore LemmaPlusPlus.slnx --force-evaluate` and review the lock files. Keep generated binaries and local settings out of version control.
