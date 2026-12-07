# N-slicing verification

Date: 2026-10-23.

Target: Unity 6000.6.5f1 with uGUI 2.6.0.

Approved scope: embedded uGUI package, arbitrary cuts, fixed/stretch/tile modes, draggable editor, reusable definitions, resize preview, and N-Slicer V3 as workflow inspiration.

## Compilation

Passed in the connected Unity 6000.6.5f1 Editor. Runtime, Editor, and test assemblies all loaded. A first import exposed the Unity 6.4+ EntityId callback requirement; the asset-open callback now uses the version-appropriate API. Subsequent compilation reported no errors.

Unity generated the package's metadata. Package JSON and assembly definitions parse successfully.

## Focused tests

Coverage includes fixed corners and interior ornaments, collapse below minimum size, all-fixed axes, proportional flexible space, tile clipping, tile mesh limits, unequal axis counts, sprite subrect UVs, invalid input, immutable axes, definition notifications, inverse pointer mapping, and warm allocation measurements.

SeptoForce approved one package-only test run. That run discovered 26 cases, but all 26 failed in SetUp before any assertions ran. The root error was `SupportsTextureFormatNative can only be called from the main thread`; TearDown then encountered the uninitialized helper. This is a runner setup failure and provides no package correctness or performance verdict. Initial report: [test-results-initial-runner-failure.xml](test-results-initial-runner-failure.xml).

The installed NUnit 3.5 dispatcher creates a runner thread even with zero test workers. Verified this against installed API metadata and the [NUnit 3.5 dispatcher source](https://github.com/nunit/nunit/blob/3.5/src/NUnitFramework/framework/Internal/Execution/SimpleWorkItemDispatcher.cs). The prepared `.scratch/n-slicing/run-tests.cs` now creates the NUnit work item directly, initializes the dispatcher with that top-level item, and executes it on the current Editor thread. It restores NUnit context and thread culture afterward. This avoids Unity Test Runner's SaveModifiedSceneTask. The corrected runner passed a compile-only check with an early return, so no fixtures were executed in that check.

SeptoForce then explicitly approved the corrected run and focused package-only retries. The first corrected run passed **26/26 cases**, with zero failures, skips, or inconclusive cases, in **0.727598 seconds**. It executed 329146 assertions. No further test run was needed. Final report: [test-results.xml](test-results.xml).

The pre-run and final post-run scene state snapshots match exactly after the passing corrected run: one loaded scene, the same active scene path, dirty flag true, three root objects, no Play Mode, and no compilation in progress. The original scene's on-disk file still matches its byte-for-byte backup.

## Editor and sample

Created `Assets/NSlicingSample` with an original test-pattern sprite, separate Stretch and Tiled definitions, and `NSlicingSample.unity`. The sample generator saved only its own new scene and restored the previously active scene.

Inspected actual Unity-rendered editor captures:

- [Stretch preview](editor-stretch.png): visible 5×5 source grid and resized panel; central and edge ornaments preserve their size; preview reports 25 quads and 36 vertices.
- [Tiled preview](editor-tiled.png): repeating checker pattern and preserved ornaments; preview reports 153 quads and 420 vertices.

The first visual pass exposed reversed triangle winding in the UI Toolkit preview bridge. Correcting the indices made both source and resized artwork visible; the runtime uGUI mesh winding was unchanged.

The CLI's element-capture command is only available on Unity 6.7+. The native desktop capture returned an unusable image. Captures above came from the existing Editor panel's Repaint/Render steps into a temporary RenderTexture, with render state restored afterward.

The original active scene remains `Assets/P26/Generated/FirstPlayable 1/FirstPlayable.unity`, with its dirty flag true and one loaded scene. Its on-disk SHA-256 remains `bb5989851743e7994f6d5d1f00bb394916604e6346d1ae63bd0e4190c2c82dcc`. A byte-for-byte backup is retained beside this record. No Play Mode, Hot Reload Recompile, project tests, or build was run.

Visual inspection does not establish automated interaction coverage, masking correctness, or target-device performance. Drag/undo behavior, atlas packing, full component lifecycle, and button integration still need approved functional validation.

## Performance

The corrected, approved run measured 1000 builds after 32 warmup builds. Both cases use a 100×100 source sprite, a 537×281 destination, source pixels per UI unit equal to 1, and a 5×5 definition with fixed outer and central bands.

- Stretch: 25 quads, 36 vertices, 10.930 ms total, mean 0.010930 ms per build, zero managed bytes allocated across 1000 measured builds.
- Tile: 273 generated quads, 960 vertices, 182.541 ms total, mean 0.182541 ms per build, zero managed bytes allocated across 1000 measured builds.

Raw values: [benchmark-results.json](benchmark-results.json). Allocation measurements cover warmed capacities. Growing buffers on first use or larger geometry may allocate.

Recorded host context: Apple M2 Pro, 10 logical processors, 16384 MB RAM, Mac OS X 27.0.1, Unity 6000.6.5f1 Editor. These are Editor CPU mesh-generation measurements, not GPU, Canvas-wide, build, or Steam Deck results.

The timings cover NSliceMeshBuilder.Build into VertexHelper only. They exclude Canvas layout/rebuilding, mesh upload, GPU rendering, and the Editor authoring UI. There was one measured loop per mode; the values are averages, not distributions or target-device guarantees. A static element has no package Update loop and uses uGUI's normal dirty events and rendering.

## Limits

- uGUI only.
- Row/column behavior keeps a connected rectangular grid.
- Rectangular, unrotated atlas packing required.
- Tile size increases when required to fit the configurable quad budget.
- Declared minimum Unity 6000.0 is not yet compatibility tested; target validation is 6000.6.5f1.

## User guide

Wrote a [standalone feature, usage, and performance guide](2026-10-23-package-guide.html), with embedded actual Unity screenshots and a stretch/tile comparison control. Native T3 HTML previews passed at widths 728 and 375: both screenshots loaded, the comparison control's state checks passed, no browser errors were reported, and neither layout overflowed horizontally. The package README also includes the measured benchmark values and their scope.

## Package rename

SeptoForce explicitly requested `com.septoforce.nslicing`. Renamed the embedded folder, manifest identifier, editor stylesheet path, README folder name, and saved guide paths. Unity resolved the new package ID and rewrote its lock entry to `file:com.septoforce.nslicing`; the old lock entry is gone.

Normal Unity compilation passed after the rename. The editor stylesheet loads at the new path, both existing sample definitions retain valid source sprites, all 20 metadata file hashes match the originals, and the pre/post rename scene state snapshots match. No existing scene was saved. Runtime slicing logic, public C# namespaces, and assembly identities were unchanged; the 26-test and benchmark results above are the preceding validation run.

## Namespace and assembly rename, 2026-12-07

Version 0.2.0 uses SeptoForce as the package author and `SeptoForce.NSlicing` for runtime, Editor, and test namespaces and assemblies. Public types include Unity type migration metadata for their former identities. Source changes are limited to namespace/import replacements and migration attributes; runtime logic is unchanged.

Static checks compared the renamed package and P26 files with byte-for-byte backups. All 23 package metadata files are unchanged, including renamed assembly-definition metadata. All 70 affected P26 files contain only the namespace/assembly replacement, preserving their 4688 script references. Package JSON and all three assembly definitions parse, assembly names match their filenames, and package/P26 assembly references use the new names. The former namespace remains only in migration attributes.

No Unity Editor with Pipeline was connected during this rename. No compilation, asset-load verification, tests, Play Mode, or Hot Reload Recompile was run. The earlier test and performance results above predate this namespace change.

## Standard Image modifier, 2026-12-07

Version 0.3.0 adds `NSliceModifier`, a `BaseMeshEffect` requiring Image. It uses Image's active source sprite, including sprite-swap overrides, without changing Image's serialized settings. Missing or invalid configuration leaves the ordinary Image mesh in place. The existing N-Slice Image implementation and its GUID are unchanged.

Compiler-only verification passed for the runtime, Editor, and test assemblies using Unity 6000.6.12f1's bundled Roslyn compiler and the existing P26 Unity/uGUI/NUnit reference assemblies. Compilation outputs were written to a temporary directory. No Unity Editor was launched, and no tests, Play Mode, or Hot Reload action was run. An existing `MeshWriteData.uvRegion` deprecation warning remains in the unchanged preview renderer. Source generators and Editor asset importing were not part of this check.

Added focused regression tests for existing Image/Button references, automatic Image requirements, fixed-corner geometry, ordinary Image rebuild/disable behavior, source and override sprites, definition change subscriptions, layout overrides, and unsupported Image alpha hit testing. The user explicitly declined the test run, so these tests were compiled but not executed. Rendering and lifecycle behavior remain unverified in a running Unity Editor.

Static checks confirmed unique metadata GUIDs, byte-identical pre-existing metadata, no Update polling, and no runtime writes to Image's sprite, override sprite, type, tint, material, or raycast settings. The sample and documentation now use standard Image plus N-Slicing. No existing P26 scenes or prefabs were migrated.
