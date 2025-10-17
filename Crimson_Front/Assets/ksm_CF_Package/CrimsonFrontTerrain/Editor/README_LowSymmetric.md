# CrimsonFront Addon — LOW Symmetric Maps (No Pits + Platforms)

Generates **low-height**, **symmetric**, **no-gap** ground maps with **floating platforms**.

## Use
1. Import the main `CrimsonFrontTerrain` package.
2. Drop `CF_LowSymmetricMapsGenerator.cs` anywhere under `Assets/` (e.g., `Assets/CrimsonFrontTerrain/Editor`).
3. In Unity, run **CrimsonFront → Generate LOW Symmetric Maps (No Pits + Platforms)**.
4. Prefabs appear under `Assets/CrimsonFrontSamples/Prefabs/Map_*` and a library at `Assets/CrimsonFrontSamples/Library/MapLibrary_LowSymmetric.asset`.
5. Assign the new library to your `MapSelector.library`.

## Variants
- `Map_LowFlat_SymmPlatforms` — flat low ground + symmetric mid/upper pads
- `Map_LowRidges_Symm` — continuous low ridges (mirror) + pads
- `Map_LowSteps_Mirrored` — gentle mirrored terraces + pads
- `Map_LowBridgePads` — flat low ground + central bridge-like pads

All meet: **low terrain**, **no falling holes/pits**, **symmetric**, **with aerial platforms**.
