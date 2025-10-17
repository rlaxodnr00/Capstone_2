# CrimsonFront Map Pool Package

This package provides:
- **Map Pool System** (prefab-based) with metadata and random selection
- **Runtime**: `MapMeta`, `MapLibrary`, `MapSelector` (+ optional terrain scripts)
- **Editor**: one-click **Sample Generator** that creates 3 sample maps, metas, and a default library
- **Sprites**: a small 16x16 tileset for the samples

## Quick Start
1. **Import** this folder under `Assets/` (drag-drop the zip content or copy).
2. In Unity, click **`CrimsonFront → Generate Samples (Maps, Meta, Library)`**.
   - Creates: `Assets/CrimsonFrontSamples/Prefabs` (Flat/Hills/Steps), `Meta` (MapMeta assets), and `Library/MapLibrary_Default.asset`.
3. Add an empty GameObject (e.g., `MapSystem`) and attach **`MapSelector`**.
   - Assign `library` to `Assets/CrimsonFrontSamples/Library/MapLibrary_Default.asset`.
   - Set `useTimeAsSeed=false` and a fixed `seed` to get deterministic selection for PvP.
   - Optionally set `gridParent` to an existing `Grid` (or it will be created automatically).
4. At runtime, call:
   ```csharp
   FindObjectOfType<MapSelector>().SelectAndLoad();
   ```

## Notes
- The samples use a simple **Tilemap** with baked **CompositeCollider2D** for solid ground.
- You can open the generated prefabs and modify the tile layout visually.
- Add more maps to the library and assign **tags**/**difficulty** to control selection filters.
- If you already have your own Tile assets/RuleTiles, feel free to replace the generated ones in the sample prefabs.
