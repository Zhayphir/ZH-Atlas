# Changelog

## 0.5.12-preview.1

- Added Gilded cabinet and Paper interface themes with local settings and swatch previews.
- Preserved zoom and pan when applying preferences. Added theme switching to the WPF workspace checks.

## 0.5.11-preview.2 · 2026-12-18

- Added a French and English quick start next to ZHAtlas.exe.
- Excluded native debugging symbols from the portable and installer. Release assemblies omit debug paths.
- Checked the staging folder and final portable for private maps, packs, user preferences and local build paths. The editor and project format are unchanged.

## 0.5.11-preview.1 · 2026-12-18

- Preview road, railway, river and path colors, width, opacity and texture scale on the map. Compare with the original and apply as a single undo step. Recover fully transparent paths from the active layer.
- Reuse the same spectrum and personal RGB palette in all color fields, including labels, solid paint, lighting, map grids and historical territories.
- Tint the drawing guide and tool sample. Fixed previously unresponsive tints on legacy rail bridges and simplified decks at small scales. Custom colors on these older crossings can now appear in exports. Default pigments are unchanged.
- Run the isolated installer check before producing the final installer and ZIP to reduce temporary disk use.

## 0.5.10-preview.1 · 2026-12-18

- Preview territory fills, borders, opacity, width and colors on the actual map. Pan, zoom or compare the original while editing. Apply a batch as one undo step or cancel it without changing the document.
- Added an HSV spectrum, keyboard control, synchronized hex entry and a persistent personal RGB palette shared between maps on the same Windows profile.
- Coalesced slider updates on the existing render worker. Validation checks viewport pixels during a drag, zoom, cancellation and commit.

## 0.5.9-preview.1 · 2026-12-18

- Added **Fill and border** for existing territories, shared edges, open strokes and polygons. Retain individual colors, fill, size and opacity after closing the border, switching sides or reopening. Preview on parchment and undo the edit in one step.
- Added an active-layer picker for transparent shapes. New drawing settings stay separate from edits.
- Integrated the Compass wordmark and square emblem into Home and the responsive workspace. Embedded twelve icon sizes in the app, installer and uninstaller. Packaging verifies the icon data in each executable.

## 0.5.8-preview.1 · 2026-12-18

- Paint biomes into the ground beneath all scenery. Consecutive strokes join. Paint and erasers can carve clearings, and Shift-click picks a biome or texture.
- Added natural edge blending for soft paint and erasers. Save it in a brush preset or apply the intensity to existing soft paint on one layer with a single undo.
- Legacy biome objects keep their original rendering until explicit conversion. Keep a separate copy before using older applications. They may reject new ground biomes or drop the new edge settings.
- Added coverage for mixing, erasure, biome definition changes, migration, projection, exports and local cache invalidation.

## 0.5.7-preview.2 · 2026-12-18

- Cached the last visible ground layer for repeated brush and eraser edits above existing textures. Added a multi-layer brush benchmark and regression checks for translucent layers.

## 0.5.7-preview.1 · 2026-12-18

- Ground painting now modifies the terrain beneath shore shading and scenery. Brush, bucket, solid fills and eraser no longer add selectable objects by default.
- Added independent per-layer ground editing, selection safeguards, layer indicators, explicit legacy conversion and undo support. New procedural climates use ground material.
- Updated project validation, player projection, resizing, SVG, layer exports and raster tiles. Older builds ignore new ground edits when resaving.

## 0.5.6-preview.1 · 2026-12-18

- Added continuous rail textures across bridges, adjustable deck widths, approaches and pier spacing. Improved rough coast landings for narrow inter-island tracks.
- Added map-relative suggested sizes and local base fade, depth and terrain tint for scenery. Edit selected stamps or configure future placement. Both dialogs include live samples.
- Biomes support soft edges, variable spacing and a neighbouring surface in the editor. Legacy definitions and objects retain the original renderer.
- Reworked the local Glass Islands validation scene and added archive, renderer, history and WPF regression checks. No additional third-party artwork.

## 0.5.5-preview.1 · 2026-12-18

- Reworked Home, recent projects and recovery. Added illustrated templates, an aspect preview, live input feedback and a cancellable dialog with background world previews.
- Added a command finder, contextual layer switching, adjustable tool labels, separate panel toggles and focus navigation. Resizing preserves the map point at the center of a zoomed or panned view.
- Added direct numeric brush input and mutually exclusive terrain modes. Stamp and material browsing now uses 12-item pages, category and pack filters, accent-insensitive search and prioritized artwork names.
- Added an isolated WPF workspace exercise in French and English. Existing projects keep the same file format.

## 0.5.4-preview.1 · 2026-12-18

- Redesigned the layer stack with artwork thumbnails, drag reordering, pinned blend and opacity controls, and a separate options view. Added Difference, Exclusion, Hue, Saturation, Color and Luminosity to the ten existing modes.
- Added eight starting biomes, connected land-clipped marks and project-local editable definitions with live previews. New variants have their own identities.
- Grouped linked territories, shore polygons and standalone borders in one tool. The two existing shortcuts remain available.
- Highlighted land and ocean operations during selection and dragging. Added stamp previews, release-to-place, placement reuse and persistent gallery search during resizing.
- Extended v2 validation for biome data. Earlier versions may reject a document with new objects or modes. Keep an older copy if needed.

## 0.5.3-preview.1 · 2026-12-18

- Click land on two distinct islands with Railway to build a track with automatic viaducts. The second click finishes it. Approaches remain on land and moving the track updates the spans.
- Split and reunite polygonal territories. Nested boundaries follow their parents on release. Project v2 retains the division history needed for later edits.
- Right-click a stamp in Select or Stamps to remove just that object. Undo restores it. Picking respects the layer's mask, terrain clipping and erasers.
- River crossings now account for erasers and layer masks. Fully hidden intersections no longer generate bridges.
- Added WPF validation for the island railway and territory workflows.

## 0.5.2-preview.1 · 2026-12-18

- Moving a closing border updates its linked regions on release. Shared endpoints, styling, locks, player visibility, undo and explicit detachment survive local saves.
- Region drawing can snap to the coast from either side, follow a bay or surround an island. Filled areas stay below paths and stamps in their layer.
- Road and rail crossings on vector rivers gain automatic wood, masonry and steel decks. Spans follow curves, widths, movement, visibility and confluences. The preview indexes crossings and tracks the old and new extents of a deck.
- The optional v2 fields BorderIds, Detached and AutoBridge do not require converting existing projects. Older editors may lose them on save.

## 0.5.1-preview.1 · 2026-12-18

- Render repeating original textures along road, rail, river and border curves. Adjust pattern scale independently of stroke width. Add paper grain to territory fills.
- Snap compatible paths, prevent new water crossings, end rivers at the first bank and adapt individual Bézier spans to dry ground. Preserve existing project clip settings.
- Form editable territories automatically from loops, joined borders or the coastline. Choose the smaller side, larger side or both. Undo a border and its new fills together.
- Validate coastal islands, small channels, placement history, stale results, secret terrain and material continuity. Update the illustrated guide.

## 0.5.0-preview.1 · 2026-12-18

- Add four road surfaces including a medieval cobblestone road and a railway with sleepers, three waterways, two territory styles and a marked border. Edit existing paths, reverse a river profile and clip to coasts.
- Add 640 original illustrations across 40 independently switchable packs. The bundled library now contains 982 stamps and 18 textures in 67 packs.
- Load plugin thumbnails on demand, skip off-screen object groups, reuse text runs and measure preview latency through WPF composition.
- Exercise the new paths, project compatibility, player projection, rendering caches, tiled output and catalog integrity. Add the Orval and Voies validation projects to the local test workflow.

## 0.4.2-preview.2 · 2026-12-18

- Reuse the current coastline for partial redraws and detailed tiles. Track erasers, mask strokes and dense stamp layers incrementally when objects change.
- Added pixel comparisons for edits involving private erasers, clipping, masks, visibility and terrain changes in both audience modes.

## 0.4.2-preview.1 · 2026-12-18

- Paint and erase below scenery by default, with explicit layer targeting, connected texture fill, interior sampling and reversible reordering of previous strokes.
- Added a multiscale zoom cache for visible tiles, local invalidation and a setting to keep only the overview. The viewport clears detailed images when the audience changes.
- Added 64 original stamps across Harbors and fleets, Highland strongholds, Cursed sites and Wild landscapes. Filter for **New packs** in Plugins.
- Added a reproducible zoom comparison, a new art round-trip scene and optional side-by-side packaging for users working in an older portable build.

## 0.4.1-preview.1 · 2026-12-18

- Added an offline Plugins browser with persistent individual and bulk activation, category, source, state and keyword filters, previews and direct selection in the editor.
- Organized the 283 existing assets into 21 packs. Added two more with 13 CC0 path and arrow drawings by Kenney. The 23 packs cover seven categories.
- Added private .zhpack installation, image-based packs, renaming, categories, duplicate detection and removal. Picking an image embeds it in the project. Projects still render when packs are disabled or removed.

## 0.4.0-preview.2 · 2026-12-18

- Moved the map preview off the UI thread, coalesced updates, guarded against stale player frames and reduced redraws for local edits. Added mixed-scene WPF benchmarks and full-frame comparisons.
- Added stamp alpha picking, spatial collision checks for scatter, progressive gallery loading, transparent composites and selective pack export.
- Added cubic handles, variable widths, stamp placement along paths, arc and path text with previews, and reusable project brushes with pen pressure.
- Added layer folders, object search, painted masks, clipping, tone controls, viewport indicator, uniform scaling and canvas resize.
- Added generated kingdom records, dated territories, relations, thematic maps and fog. Hardened player projection and private copies.
- Added named snapshots and project format v2 with v1 migration. Old binaries cannot read the new project format.

## 0.2.0-preview.1 · 2026-12-18

First local Windows 11 x64 preview for ZH Entertainment. No public release.

- Added a French and English WPF workspace with a recent map library, template sizes, recovery, focus mode, shortcuts and a miniature navigator.
- Added editable terrain, irregular coastlines, lakes, closed regions, connected fill, clipped painting, stamps, custom image imports, multi-placement, paths, labels and layers.
- Added a curated 283-entry library with 265 stamps and 18 procedural textures. Custom packs and versioned projects stay local.
- Added a seeded world generator, an editable Descordia sample, dated world records and player-safe export controls.
- Added PNG, JPEG, WebP, TIFF, PDF, hybrid SVG, PNG tile archives and individual layer exports over shared terrain.
- Fixed WPF canvas clipping at reduced zoom and reduced antialiasing differences at strip joins. Added automated checks for imports, archives, transforms, player exports, tiled output and heavy sprite layers.
- Added self-contained Windows publishing, a portable ZIP, a per-user NSIS installer and SHA-256 digests.

Advanced editing features, additional themes, more assets, performance work and release checks are tracked in the [roadmap](docs/ROADMAP.md).
