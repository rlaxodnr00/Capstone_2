## Seed Relay Overview

`SeedRelay`는 캐릭터 선택 씬에서 생성된 고정 시드를 보관하고 씬을 넘어가면서 동일한 값을 전투 씬에 전달하는 목적으로 사용합니다. 게임 세션 동안 하나만 존재하며 `DontDestroyOnLoad`로 유지되다가 전투 종료 시 `DisposeRelay()`를 호출해 정리할 수 있습니다. 지형 생성기는 `useSeedRelay` 옵션을 통해 이 싱글톤이 제공하는 시드를 우선 사용합니다.

## 설정 절차

1. **프리팹 배치 (공통)**  
   캐릭터 선택 씬과 전투 씬 모두에 다음 프리팹을 배치합니다.  
   `Terrain`, `MapPreviewGenerator`, `MapThumbnail`, `MapThumbnailer`

2. **시드 전달자 배치 (캐릭터 선택 씬)**  
   캐릭터 선택 씬에 `SeedRelay` 프리팹을 추가합니다. 이 씬에서 최초로 시드를 생성해 두면, 전투 씬에서 동일 값을 재사용합니다.

3. **지형 생성기 설정 확인 (선택 사항)**  
   두 씬의 `Terrain` 오브젝트가 보유한 `TilemapHillsGenerator` 설정이 일치하는지 확인합니다. 값이 다르면 동일 시드를 사용하더라도 결과가 달라질 수 있습니다. 확실히 하려면 한쪽 컴포넌트에서 `Copy Component`, 반대쪽에서 `Paste Component As Value`를 수행합니다.

4. **MapPreviewGenerator 구성 (양쪽 씬)**  
   - **생성기 설정**  
     - `MapGenerator` 필드에 `Terrain` 드래그  
     - `MapParent` 필드에 `Terrain` 자식 오브젝트인 `Tilemap_Body` 드래그  
     - `ThumbnailDisplay` 필드에 `MapThumbnail` 자식 오브젝트 `Display` 드래그  
   - **썸네일 설정**  
     썸네일 크기, 여백, 배경색을 요구 사항에 맞게 조정합니다.

5. **MapThumbnailer 구성 (양쪽 씬)**  
   - **대상 설정**  
     - `TargetParent` 필드에 `Terrain` 드래그  
   - **출력 설정**  
     - `OutputSize`는 `MapPreviewGenerator`와 동일하게 맞춥니다.  
   - **카메라 설정**  
     - `ThumbnailCamera`를 비워 두면 썸네일용 카메라를 자동 생성하고 삭제합니다.  
     - 여백은 씬에 어울리도록 적절히 조정합니다.

6. **시드 공유 검증**  
   `SeedRelay`가 배치된 캐릭터 선택 씬에서 전투 씬으로 전환했을 때, 지형이 동일하게 생성되는지 확인합니다. 문제가 있으면 `SeedRelay` 존재 여부, `TilemapHillsGenerator.useSeedRelay` 설정, 각 씬의 생성기 파라미터 일치를 점검합니다.
