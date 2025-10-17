## 스크립트 의존 관계 개요

- 본 문서는 `Assets` 하위의 주요 스크립트 묶음 간 상호 작용을 요약합니다.
- 영역별로 핵심 흐름을 정리하고, 서로 호출하거나 데이터를 공유하는 지점을 한국어로 설명합니다.

## 1. 지형 · 맵 생성 파이프라인

- `CrimsonFrontTerrain/Runtime/Scripts/MapConfig.cs`
  - 타일맵의 가로·세로 크기, 노이즈 파라미터, 스폰 존 등 지형 생성에 필요한 설정을 보관하는 `ScriptableObject`.
  - `TerrainGenerator`, `CrimsonFrontTerrain/Runtime/Scripts/ObstacleSpawner`, `TilemapObstacleSpawner2D`가 동일 인스턴스를 참조해 지형 크기와 스폰 금지 영역을 공유합니다.
- `CrimsonFrontTerrain/Runtime/Scripts/TerrainGenerator.cs`
  - `MapConfig`와 `Tilemap`/`TileBase`를 입력 받아 지면 타일을 채우고 스폰 존을 비우는 지형 생성기.
  - `Awake`에서 시드를 결정한 뒤 `Generate()`로 타일맵을 채우며, 이후 장애물 배치기가 동일 타일맵을 읽습니다.
- `CrimsonFrontTerrain/Runtime/Scripts/ObstacleSpawner.cs`
  - 앞서 생성한 `TerrainGenerator`의 출력 타일맵과 동일한 `MapConfig`를 사용해 지면 최고점을 찾고 장애물을 Instantiate 합니다.
  - 스폰 존 좌표(`MapConfig.leftSpawn/rightSpawn`)와 최소 간격 설정을 그대로 재활용하여 지형과 충돌 없이 배치합니다.
- `CrimsonFrontTerrain/Runtime/Scripts/MapMeta.cs`, `MapLibrary.cs`
  - `MapMeta`는 맵 ID, 미리보기 이미지, 매치메이킹 태그·난이도·스폰 존을 정의.
  - `MapLibrary.Entry`는 `mapPrefab`(실제 씬에 올릴 프리팹)과 `MapMeta`를 묶어 저장하며, 선택 로직과 에디터 도구의 공통 입력으로 사용됩니다.
- `CrimsonFrontTerrain/Runtime/Scripts/MapSelector.cs`
  - `MapLibrary`를 받아 난이도/태그로 필터링 후 `SelectAndLoad()`에서 프리팹을 씬에 Instantiate.
  - `gridParent`가 없으면 직접 `Grid`를 생성하므로, `MapPreviewGenerator`나 게임 씬 모두 동일 로직으로 맵을 불러옵니다.
- `Scripts/MapPreviewGenerator.cs`
  - 두 가지 생성 경로를 지원:
    1. `TilemapHillsGenerator`를 직접 호출해 임시 지형을 만들고,
    2. `MapSelector`를 호출해 `MapLibrary` 기반 프리팹을 배치.
  - 생성 후 `TerrainThumbnailer.Capture(...)`를 통해 RenderTexture를 캡처하고 UI `RawImage`에 표시합니다.
- `Scripts/TerrainThumbnailer.cs`
  - `Capture(Transform target, ...)` 정적 메서드로 주어진 부모 오브젝트의 렌더러 경계를 계산하고, 임시 카메라를 만들어 지형 썸네일을 생성.
  - `MapPreviewGenerator`에서 런타임 캡처를 호출하고, 에디터에서는 `ContextMenu`로 PNG 저장과 `AssetDatabase.Refresh()`까지 수행합니다.
- `Scripts/TilemapTerrain/TilemapMapGenerator.cs (TilemapHillsGenerator)`
  - 여러 타일맵 계층(body/top/side)을 관리하며 노이즈 기반 고도 배열을 만든 뒤 타일을 채웁니다.
  - `MapPreviewGenerator`가 `Generate()`를 호출할 수 있으며, `TilemapObstacleSpawner2D`가 최종 타일 상태를 읽어 장애물 후보 지점을 계산합니다.
- `Scripts/TilemapObstacleSpawner2D.cs`
  - `Tilemap`을 스캔하여 지면 상단을 후보로 수집하고(필요 시 대칭), `ObstacleEntry` 정의에 따라 거리·충돌 필터링 후 장애물을 배치합니다.
  - `MapConfig` 대신 자체 설정을 사용하지만, 타일이 채워질 때까지 대기하는 코루틴 등으로 `TilemapHillsGenerator`, `TerrainGenerator`가 만든 결과를 소비합니다.
- `Scripts/GridTerrain/GridMapGenerator.cs`
  - `tilePrefab`을 사용해 격자 지형을 Instantiate. `Grid` 자식 타일들을 만들고 필요 시 `CrimsonFront.Obstacles.ObstacleSpawner`와 연계 가능합니다.
- `Scripts/LineTerrain/*`
  - `LineTerrainGenerator`가 `LineRenderer`에 지형 곡선을 생성 → 같은 오브젝트에 붙은 `LineCollider2DSync`가 `LateUpdate`에서 `EdgeCollider2D`를 동기화.
  - `LineTerrainFromPrefabs`는 여러 세그먼트 프리팹을 순차 배치하며, 세그먼트 내 `LineCollider2DSync`가 있을 경우 즉시 `SyncNow()`를 호출해 충돌 영역을 맞춥니다.

## 2. 장애물 배치 시스템

- `Scripts/TilemapObstacleSpawner2D.cs`
  - 위에서 언급한 대로 타일맵 기반의 정밀 배치기. `ObstacleEntry`마다 허용 경사, 중복 배치 거리, 금지 박스(`BoxArea`) 등을 지정하여 필터링합니다.
- `CrimsonFront.Obstacles/Runtime/ObstacleSpawner.cs`
  - 그리드 부모(`gridParent`) 아래 자식 셀을 순회하면서 확률적으로 장애물을 배치.
  - `NoSpawnZone2D`(콜라이더 태그) 레이어를 통해 금지 구역을 확인하며, `ObstacleSpawnerEditor`(CustomEditor)가 인스펙터에서 Spawn/ Clear 버튼을 제공합니다.
- `CrimsonFrontTerrain/Runtime/Scripts/ObstacleSpawner.cs`
  - `TerrainGenerator`와 동일한 타일맵을 대상으로 하는 간단 버전. `MapConfig` 정보를 그대로 사용해 좌우 스폰 존을 피하고 `obstacleMinSpacing`을 적용합니다.

## 3. 원거리 전투 UI · 투사체 흐름

- `Scripts/Combat/Ranged/Scripts/CF_RangedSkillDriver.cs`
  - 여러 `CF_SkillButton`을 등록 받아 선택된 스킬이 원거리인지 여부에 따라 UI 흐름을 제어.
  - 원거리 스킬: `CF_AngleGaugeUI` → 앵글 확정 버튼 → `CF_DamageGaugeUI` → `onLocked` 이벤트 → `CF_RangedAttackController.Fire(multiplier)`.
  - 근접 스킬: 각도 단계를 생략하고 바로 피해 게이지를 시작하도록 UI를 토글.
- `CF_SkillButton.cs`
  - `Button` 클릭 시 드라이버의 `SelectSkill`을 호출하고, 드라이버가 비활성화할 때는 `SetInteractable(false)`로 입력을 막습니다.
- `CF_AngleGaugeUI.cs`
  - 슬라이더와 좌/우 버튼을 제어하며 `onAngleChanged` 이벤트를 발행.
  - 버튼에는 `CF_HoldRepeat`를 자동 등록하여 꾹 눌렀을 때 반복 입력을 제공합니다.
- `CF_HoldRepeat.cs`
  - `IPointerDown`/`Up` 이벤트를 받아 지정된 콜백을 일정 간격으로 반복 호출하는 공용 컴포넌트. 각도 조절 버튼 외 다른 UI에도 재사용 가능합니다.
- `CF_RangedAttackController.cs`
  - `SetAngleDeg` 호출 시 `CF_TrajectoryPreview`의 `Draw`를 통해 포물선 궤적을 갱신.
  - `Fire(multiplier)`에서 발사체 프리팹을 Instantiate하고 `Rigidbody2D.linearVelocity`를 설정. 발사체에는 `CF_ProjectileDamage`를 붙여 타격 처리를 위임합니다.
- `CF_TrajectoryPreview.cs`
  - `LineRenderer`를 이용해 궤적을 그리며, `Physics2D.Raycast`로 충돌을 감지하면 `blockedColor`로 전환.
  - `Hide()` 호출 시 `positionCount`를 0으로 만들어 UI에서 궤적을 즉시 숨깁니다. 드라이버와 컨트롤러가 상태 전환 시점마다 호출합니다.
- `CF_DamageGaugeUI.cs`
  - 버튼 클릭으로 게이지를 정지하고 `onLocked(multiplier, tag)` 이벤트를 발행.
  - 드라이버 및 `CF_RangedAttackUI` 둘 다 콜백을 구독해 공격 실행 후 UI를 초기화합니다.
- `CF_RangedAttackUI.cs`
  - 드라이버 없이 단일 캐릭터 UI만 구성할 때 사용하는 경량 버전. 구조는 동일하지만 스킬 선택 대신 단일 흐름을 직접 제어합니다.
- `CF_ProjectileDamage.cs` / `CF_IDamageable`
  - 충돌 레이어를 확인한 뒤 대상이 `CF_IDamageable`을 구현하면 `ApplyDamage(baseDamage)` 호출.
  - `CF_RangedAttackController`가 생성한 발사체가 이를 통해 피해를 입힙니다.

## 4. 에디터 보조 도구

- `CrimsonFrontTerrain/Editor/CF_LibraryBuilder.cs`
  - `MapLibrary` 에셋 구성 전용 `EditorWindow`. 프로젝트 내 `MapMeta`, 프리팹 폴더를 스캔해 엔트리를 구성하고, 저장 시 `MapLibrary.Entry` 배열을 직렬화합니다.
- `CrimsonFrontTerrain/Editor/CF_SampleGenerator.cs`, `CF_LowSymmetricMapsGenerator.cs`, `CF_SymmetricMapsGenerator.cs`
  - 공통적으로 패키지에 포함된 타일셋을 Import 설정 후 일괄 슬라이싱하고, 지형 `Prefab`, `MapMeta`, `MapLibrary`를 자동 생성합니다.
  - 런타임 스크립트(`MapSelector`, `TerrainGenerator`, `ObstacleSpawner`)가 기대하는 데이터 구조를 그대로 맞춰주므로, 샘플 데이터를 빠르게 구축할 때 사용합니다.
- `CrimsonFront.Obstacles/Editor/ObstacleSpawnerEditor.cs`
  - `ObstacleSpawner` 인스펙터에 “Spawn Now / Clear Obstacles” 버튼을 추가해 씬 편집 중 즉시 배치 결과를 확인할 수 있게 합니다.

## 5. 기타 공유 유틸

- `Scripts/MapPreviewGenerator.cs`와 `CF_RangedAttackController.cs` 모두 `StartCoroutine`/`LateUpdate`에서 상태를 갱신하므로, 다른 시스템이 동일 객체를 제어할 때는 중복 호출 여부를 염두에 둡니다.
- `TerrainThumbnailer.Capture`는 임시 카메라/렌더 텍스처를 사용하므로, 호출 후 `Texture2D` 수명 및 `DestroyImmediate` 처리 순서를 지켜야 메모리 누수를 방지할 수 있습니다.
- 두 종류의 `ObstacleSpawner`(`CrimsonFrontTerrain` vs `CrimsonFront.Obstacles`)는 이름은 같지만 입력 구조가 다릅니다. 하나는 타일맵, 다른 하나는 그리드 셀을 전제로 하므로 함께 사용할 때 혼동을 피해야 합니다.
