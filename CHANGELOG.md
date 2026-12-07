# Changelog

## 0.2.0

- Renamed runtime, Editor, and test namespaces and assemblies to `SeptoForce.NSlicing` and updated the package author to SeptoForce. Update consuming C# imports and assembly references.
- Preserved Unity asset GUIDs and added type migration metadata for existing assets.

- Integer pixel fields and whole-pixel snapping for cut edits, grids, presets, splits, and border import, with source-pixel capacity limits.
- Paired editable distances for every cut: Left / Right for X and Bottom / Top for Y, synchronized while scrubbing.
- Outer Left / Right / Top / Bottom borders, complete virtualized X/Y cut lists, and exact-line highlighting during field editing.
- Live preview-size and cut-position updates while scrubbing numeric field labels.
- Sprite-based definition browsing with cached variant choices and independent duplication.
- Explicit row/column dimensions with Apply, input validation, unchanged-axis preservation, and Undo.
- Full column/row selection highlights with matching text and axis colors.
- Focused editor workflow and UI recreation regression tests. Runtime rendering code is unchanged.

## 0.1.0

- Arbitrary fixed, stretched, and tiled slice bands for uGUI.
- Reusable sprite definitions, visual cut dragging, undo/redo, and runtime-mesh resize previews.
- Bounded, reusable mesh generation with shared vertices and partial-tile clipping.
- Standalone sample generator and focused EditMode tests.
