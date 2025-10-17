# CrimsonFront Terrain Package

A drop-in Unity package to generate **random 2D tilemap terrain** with **spawn-safe pads** and **obstacle placement** for turn-based tactical gameplay (mobile-friendly).

## Contents
- `Runtime/Scripts/MapConfig.cs` — ScriptableObject for map params (size, noise, spawns, obstacles, seed).
- `Runtime/Scripts/TerrainGenerator.cs` — Perlin-based heightmap terrain → fills Tilemap + clears spawn rects + flattens pads.
- `Runtime/Scripts/ObstacleSpawner.cs` — Places obstacle prefabs on surface with spacing and spawn-zone exclusion.
- `Samples~/BasicSetup/README_QuickStart.txt` — 2‑minute scene wiring guide.

> Works with Unity 2021.3+ (2D). Tilemap Extras (RuleTile) recommended.

## Quick Start
1. **Import** the folder anywhere under `Assets/` (or unzip and drag‑drop).
2. Create a scene structure:
   ```
   Grid
   ├─ Ground (Tilemap + TilemapRenderer + TilemapCollider2D + CompositeCollider2D + Rigidbody2D[Static])
   └─ Obstacles (empty)
   ```
   - In `Ground` → TilemapCollider2D: **Used By Composite = ON**.

3. Prepare a **Tile** (or **RuleTile**) sprite and assign it as `groundTile`.

4. Create **MapConfig**: Right-click in Project → `Create/CrimsonFront/MapConfig` and tweak values.

5. Add **TerrainGenerator** to an empty GameObject (e.g., `TerrainSystem`) and assign:
   - `groundTilemap` → the Ground tilemap
   - `groundTile` → your tile
   - `config` → the MapConfig asset

6. (Optional) Add **ObstacleSpawner** to the same object and assign:
   - `groundTilemap`, `config`
   - `obstaclePrefabs[]` → any prefabs with Collider2D (Static)

7. **Play**. A new terrain is built each run (use `useTimeAsSeed = false` to lock a seed).

## Notes
- Spawn zones are kept clear and one tile below them is flattened for reliable unit placement.
- TilemapCollider2D/CompositeCollider2D will auto-bake colliders for solid ground.
- For nicer edges, use **RuleTile** from 2D Tilemap Extras.
- For deterministic PVP maps: distribute the same `seed` to both clients.
