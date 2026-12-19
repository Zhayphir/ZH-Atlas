# Development on Windows 11 x64

Use .NET SDK 10 and PowerShell x64. The first restore and self-contained build download dependencies. The app itself does not need network access.

```powershell
./scripts/build.ps1 -Configuration Release
./scripts/test.ps1 -Configuration Release -NoBuild
./scripts/run.ps1
./scripts/publish.ps1
./scripts/package.ps1 -SkipPublish -TestInstaller
```

The first packaging run downloads NSIS 3.13 to .tools and verifies the SHA-256 before extraction. The optional test builds a second copy of the installer using a fresh private folder. It bypasses shortcuts and registry writes. The payload, uninstaller file list and preservation of a sample user project are exercised. The distribution installer is built without this switch.

## Reproducible UI checks

Use an existing output folder. The following commands run the actual WPF executable in a separate process. Prefer a fresh artifact directory for each run.

```powershell
New-Item -ItemType Directory -Force artifacts
$app = (Resolve-Path 'dist/0.5.12-preview.1/portable/ZHAtlas.exe').Path
$run = Start-Process -FilePath $app -ArgumentList '--validate-workspace artifacts --16k' -WindowStyle Hidden -Wait -PassThru
if ($run.ExitCode) { throw 'Validation failed' }
$folder = Get-ChildItem artifacts -Directory -Filter 'check-*' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$run = Start-Process -FilePath $app -ArgumentList "--validate-workspace artifacts artifacts/$($folder.Name)/journey.zhatlas" -WindowStyle Hidden -Wait -PassThru
if ($run.ExitCode) { throw 'Reopen failed' }
```

The validation also captures named snapshots, cubic handles, repeated stamps, a real composite dialog, masks, folders, brush presets, campaign overlays, player protection and a generated political map. It asserts WPF image equality against an independent full render after rapid updates and mode changes.

Run the same executable with `--validate-workspace artifacts --profile` for a mixed 10,000-item map or add `--stress` for 100,000 items. The profile uses the actual move and release handlers with a prepared selection, three warmups, 24 releases and four samples per drag. It times the handlers and the next WPF composition event after the relevant update. It excludes physical device latency, selection preparation, monitor scan-out and frame pacing. Compare only equivalent scenes on the same machine.

The first run exercises project creation, tool settings, representative gestures at the command level, modal dialogs, import, edits, save, load, focus mode and the optional large PNG export. It writes WPF captures and status files. The second run loads the saved map after the first process exits, edits it and saves a distinct copy. These are in-process view checks, not a physical mouse or tablet test. See [architecture](ARCHITECTURE.md) and [progress](STATUS.md).

Run `--validate-workspace artifacts --workspace` for the Home filters, generated and blank preview, input errors, numeric controls, command search, toolbar, layer selector, zoom retention, F6 and responsive layout. It mounts the two bundled maps as recent entries in memory. Look at workspace.txt and screenshots 01 through 13. The workflow routes WPF events directly and does not test a physical mouse, a screen reader or different monitors.

Run `--validate-workspace artifacts --layers` to check blend previews and history, opacity, stacking, locks, player projection and the compact English layout. Run `--validate-workspace artifacts --placement` for a stamp with an offset pivot, mirrored placement, player isolation and land dragging. Inspect placement-stamp.png and placement-terrain.png.

Run `--validate-workspace artifacts --biomes` for the project palette, variant dialog, shared definition editing, history, territory modes, player view and the Sylve export. Inspect biomes.png, biome-editor.png, territories.png and Sylve.png. Reopen Sylve.zhatlas in a fresh validation process. Variant IDs are newly generated. Compare exact pixels within a project, since changing the ID also changes the scatter seed.

Use `dotnet run --project scripts/GroundBench -c Release -- 10000 2` for the ground benchmark. Append a third argument such as `0.78` to enable natural blending. Run with 1000 or 10000 previous strokes and 1 or 2 layers, in separate processes. A 1200 × 750 island is saved and loaded in a new artifacts folder. After a warm-up pair, 12 brush and 12 eraser edits on the highest painted layer are timed separately. The medians include history and CPU rendering. They exclude WPF presentation. The last incremental frame must match a full redraw byte for byte. The peak working set is sampled before the final comparison.

Run `--validate-workspace artifacts --ground` to reproduce a legacy overlay and convert it, test the ground brush, bucket, eraser, undo, selection and PNG round trip. Inspect sol.png, initial.png and Ambre.png. Compare uniform.png to Ambre.png for the same geometry with uniform and natural edges. Lisiere.zhatlas combines six biome gestures, paint and erasers with ten original objects. Compare Lisiere.png and Lisiere-reopened.png and pass --compare-ground for a fresh process. Test old Sylve projects with --compare-sylve at 1500 × 1020. Run `--validate-workspace artifacts <path-to-Ambre.zhatlas> --compare-ground` in a second process and compare reopened.png. The `--layers` journey covers independent copies, thumbnails, merge and clearing after confirmation.

Run `--validate-workspace artifacts --transitions` to exercise the actual railway, ground blending and biome controls, live previews, cancel, batch edits, locks, undo, redo and reload. Inspect rail.png, ground.png and forest.png. Supply `--compare-verre` with the relative path of a previous generated Verre.zhatlas to render reopened.png at 1536 × 960 in the new process. Check its SHA-256 against the original export.

Run `--validate-workspace artifacts --islands` for two-click railway spans, multiple islands, water and road rejections, history, a saved track, and deletion of one station through the stamp context menu, locked targets, mask coverage, layer clipping and erasers. Check islands.txt, islands.png and Verre.png. Reopen Verre.zhatlas in a separate process. The handler check invokes the actual menu command programmatically.

Run `--validate-workspace artifacts --divide` for a two-level split, moving a child and its parent and reuniting the parts after loading the project. Inspect cutting.png, four-cantons.png, Valbrune.png and divide.txt. Reopen Valbrune.zhatlas in another validation process. Keep these test projects under artifacts.

Run `--validate-workspace artifacts --path-colors` to exercise road, rail and river editing with a river crossing and an island bridge. Check paths.png, road.png, river.png, rail.png, picker.png, path-compact.png and path-colors.txt. The test compares viewport pixels after each slider, original comparison, apply, undo and redo. It checks palette reuse in drawing tools and nested windows. Reopen Traces.zhatlas in a separate validation process with `--compare-ground` and compare reopened.png to Traces.png.

Run `--validate-workspace artifacts --appearance` for live territory edits. Inspect created.png, live-region.png, live-border.png, live-zoom.png, compare.png, style.png and live-compact.png. The test compares pixels in the actual viewport before, during and after a stroke edit, applies both sides, checks shared locks, cancellation with a frame pending and edits across two layers. It drives the HSV spectrum with the keyboard. Palette writes go to the isolated validation directory and are checked after cancellation and changing maps. sweep.txt counts distinct bitmap updates observed during 80 slider changes. This does not measure monitor frame rate. Reopen Palette.zhatlas in a second validation process with `--compare-ground` and compare the SHA-256 of reopened.png to Palette.png.

Brand originals live in branding/ZH-Atlas-Compass. Run `./scripts/build-icon.ps1` on Windows to recreate the two working copies and the multiresolution ICO. Review any new icon checksum in validate-assets.ps1 after a deliberate brand change. The build uses the committed files. Packaging verifies each icon image inside the app and installer with `./scripts/verify-icon.ps1 -Executable <path>`. The isolated installer test verifies the uninstaller too.

Run `--validate-workspace artifacts --links` for linked border edits, atomic history across layers, legacy recognition and detachment, shoreline capture and three moving river crossings. Reopen Ponts.zhatlas in a second validation process. Inspect linked.png, island.png, crossings.png and Ponts.png. Only the latter is an export. Keep this test map outside the packages.

Run `--validate-workspace artifacts --coasts` to exercise snapping to the first bank, a coastal cut, closed and joined borders, rejected water crossings, atomic undo and redo, cancellation, and reloading Provinces.zhatlas. The test checks the actual WPF frame against an independent render.

Run `--validate-workspace artifacts --routes` to draw paths through the editor, reopen the result and render Orval and Voies. Inspect the WPF screenshots and compare Voies.png with [the reference plate](voies.png) after style changes. Keep generated projects in the local validation directory. The distribution only ships the two approved samples.

For drag comparisons alternate the previous and current portable executables, using separate processes for each size. Inspect snapshotMs, queueMs, renderMs, dispatchMs, transferMs and nextCompositionMs to locate costs. Compare the end-to-end releaseToCompositionMs separately. Component medians do not add up to a median.

## Graphics regression and isolation

Use `--validate-workspace artifacts --plugins` for the isolated manager check. The ordinary journey also checks private stamps, player transitions at high magnification, texture placement, history and bucket fills. For detail performance, run the same build with `--validate-workspace artifacts --zoom --overview-only` and then `--validate-workspace artifacts --zoom`. Pass the two output folders to `./scripts/compare-zoom.ps1 -Before <first> -After <second>`. The comparison verifies the reference hashes before comparing timings and error. Inspect cold timings in zoom.json separately.

The Nereval fixture exercises four packs on an editable eight-layer map. Set `$env:ZHATLAS_DEMO='1'` for an isolated `dotnet test tests/ZHAtlas.Tests -c Release --filter FullyQualifiedName~NerevalTests` invocation to retain the local sample, preview and PNG under artifacts. No generated project is included in a distribution.

If another portable build is open, use `./scripts/package.ps1 -SideBySide -TestInstaller` and `./scripts/verify-distribution.ps1 -SideBySide`. This puts the new output under dist in its own version folder. Keep previous builds and user projects in place.

## Project rules

Keep the core independent from WPF. Replace items instead of mutating shared point arrays. Route changes through Session.Edit. Avoid serializing native handles. Register format changes with a migration test before bumping versions. Prove player safety through rendered output checks. Never copy private art or project data into distributable directories. Only Descordia and Auriane are included in distributions. Keep SVG support fail-closed. Run the Windows workflow before a release. CI configuration alone does not establish a successful remote run.\n
## Interface colors

Use semantic roles in InterfacePalette.cs and matching dynamic resources in App.xaml. Keep literal colors for the document, art and color picker. The workspace check switches palettes through Settings.
