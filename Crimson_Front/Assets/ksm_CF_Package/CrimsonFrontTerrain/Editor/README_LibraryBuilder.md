# CrimsonFront — Library Builder (Editor Tool)

Quickly create a **new MapLibrary** asset with exactly the maps you want.

## Install
- Drop `CF_LibraryBuilder.cs` anywhere under `Assets/` (recommended: `Assets/CrimsonFrontTerrain/Editor`).

## Use
1. Open **CrimsonFront → Library Builder**.
2. Choose how to add entries:
   - **Add Selected**: select prefabs and/or MapMeta assets in Project view and click this button.
   - **Import From Existing Library**: start from an existing library and prune.
   - **Scan Folders by Filter**: point to your Meta/Prefab folders and filter by tags & difficulty to auto-fill.
3. Set **save folder & file name**, then click **Save MapLibrary**.

### Tips
- Weight = 0 acts like "disabled" (you can keep it in the library but excluded from random choice if you update MapSelector to ignore 0-weight).
- For exact control, combine with `MapSelector.requiredTags` or write a small playlist loader.
