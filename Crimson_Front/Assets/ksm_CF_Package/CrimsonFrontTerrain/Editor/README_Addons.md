# CrimsonFront Addons: Symmetric & Platform Maps

This addon adds an Editor menu to generate **more symmetric maps** and **floating platform** variants.

## How to Use
1. Ensure the main package `CrimsonFrontTerrain` is imported under `Assets/`.
2. Drop this `CF_SymmetricMapsGenerator.cs` anywhere under `Assets/` (recommended: `Assets/CrimsonFrontTerrain/Editor`).
3. In Unity, open the menu: **CrimsonFront → Generate MORE Symmetric Maps (+Platforms)**.
4. New prefabs and metas are created under `Assets/CrimsonFrontSamples/Prefabs` and `Meta`.
5. A library asset `Assets/CrimsonFrontSamples/Library/MapLibrary_Extended.asset` is created/extended to include these maps.

## Maps Included
- `Map_SymmArena` — symmetric bowl with side floating bridges
- `Map_TwoTowers` — twin pillars with mirrored stepping platforms
- `Map_CentralBridge` — central pit + multi-tier bridges
- `Map_Islands` — two raised islands with floating connectors
- `Map_Terraced` — mirrored terraces and symmetric ledges
