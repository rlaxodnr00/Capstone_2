LINE TERRAIN KIT (Crimson Front)
================================

What this is
------------
A minimal, easy-to-trace set of scripts for 2D terrain made with LineRenderer (no grid, no editor tooling).
Two approaches included:
1) Procedural generator: builds a continuous line with sections like flat/gentle/steep via simple rules.
2) Prefab assembler: stitches pre-made segment prefabs (each with its own LineRenderer).

Folder
------
Assets/Scripts/LineTerrain/
- LineTerrainGenerator.cs
- LineCollider2DSync.cs
- LineTerrainFromPrefabs.cs

Quick Start (Procedural)
------------------------
1) Create an empty GameObject in your scene: "LineTerrain_Procedural".
2) Add a LineRenderer component to it.
3) Add "LineTerrainGenerator" and (optionally) "LineCollider2DSync".
4) Tune LineTerrainGenerator settings (xStep, segment counts, presets, etc.).
5) Press Play or call Generate() from context menu or your code.

Quick Start (Prefab Assembler)
------------------------------
1) Create a few segment prefabs:
   - Each prefab must contain a LineRenderer.
   - Author the LineRenderer's points in *local space* so the first point's X ~ 0 and the last point's X > 0 (to the right).
   - (Optional) Add LineCollider2DSync + EdgeCollider2D so the segment is solid.
2) Create an empty GameObject: "LineTerrain_FromPrefabs".
3) Add "LineTerrainFromPrefabs" component.
4) Assign your segment prefabs to "segmentPrefabs".
5) Set a range for segmentCountRange and a gap.
6) (Optional) Pick a seed. Hit Play or use the [Build] context menu.

Notes
-----
- The procedural generator *never* spawns grid-based platforms; it only draws a continuous ground line.
- Colliders are optional. If you want physics, keep EdgeCollider2D on the terrain object(s) and add LineCollider2DSync.
- No heavy editor/runtime dependencies. All pure MonoBehaviours.
- Everything uses world units; adjust xStep to compress/expand horizontally.
- To keep things fast, you can set hardPointLimit on the generator.

Have fun!
