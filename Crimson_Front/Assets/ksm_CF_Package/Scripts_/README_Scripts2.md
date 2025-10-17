# 스크립트별 용도와 사용법 (UTF-8)

아래 정리는 `Assets` 폴더 전반에 있는 모든 C# 스크립트를 한 번에 파악할 수 있도록 목적과 사용 절차를 단계별로 설명합니다. 전투 UI, 지형 생성, 맵 라이브러리, 장애물 배치, 에디터 도구까지 포함되어 있으니 필요 섹션만 골라 참고하세요.

## 전투 UI 및 스킬 흐름

### CF_RangedSkillDriver
1. 원거리/근접 스킬 선택 UI를 제어할 GameObject에 추가합니다.
2. 각도 패널·데미지 패널·확인/시작 버튼·`CF_AngleGaugeUI`·`CF_DamageGaugeUI`·`CF_RangedAttackController`·참여할 `CF_SkillButton` 목록을 모두 연결합니다.
3. `defaultAngleDeg`, `minAngleDeg`, `maxAngleDeg`, `stepDeg`를 조정해 각도 조절 범위를 정의하고 UI 초기 상태를 결정합니다.
4. 각 스킬 버튼에서 `SelectSkill(this)`를 호출하면 원거리일 경우 각도 → 데미지 게이지 순서로, 근접일 경우 각도 단계를 건너뛰고 바로 게이지로 진입합니다.
5. 공격 애니메이션이나 판정이 끝나면 외부에서 `ExitSkillFlow()`를 호출해 UI를 초기화하고 버튼 상호작용을 다시 허용합니다.

### CF_SkillButton
1. 스킬을 선택하는 `Button`에 부착하고 `driver` 슬롯에 공유 `CF_RangedSkillDriver`를 할당합니다.
2. `isRanged`를 켜면 원거리 흐름, 끄면 근접 흐름으로 분기합니다.
3. `SetInteractable(false)`로 버튼을 잠글 수 있으며 드라이버가 스킬 진행 중 자동으로 호출해 줍니다.

### CF_RangedAttackUI
1. `CF_RangedSkillDriver` 없이 단일 UI 흐름으로 각도/데미지 단계를 처리하고 싶을 때 해당 UI 컨테이너에 부착합니다.
2. `angleUI`, `damageUI`, `btnAngleConfirm`, `btnDamageStart`, `controller`를 연결하면 스크립트가 이벤트를 모두 배선합니다.
3. 각도 확정 후 `StartDamageGauge()`가 호출되고, `damageUI.onLocked`를 통해 최종 배율이 `controller.Fire`로 전달됩니다.
4. 별도 제어가 필요하면 `controller.SetPreviewEnabled(true/false)`를 수동 호출해 궤적 프리뷰 표시 여부를 조정합니다.

### CF_AngleGaugeUI
1. 0~1 범위를 사용하는 `Slider`와 좌우 버튼을 연결합니다.
2. `onAngleChanged` 콜백을 구독해 각도 변경 시 처리할 로직을 추가합니다.
3. `SetRange`, `SetStep`, `SetControlsEnabled` 등을 이용해 허용 범위, 증분, 인터랙션 가능 여부를 실시간으로 조정합니다.
4. 버튼에 자동 부착되는 `CF_HoldRepeat`로 길게 눌렀을 때 각도 변경이 반복되도록 할 수 있습니다.

### CF_DamageGaugeUI
1. 왕복 애니메이션을 보여줄 `Slider`와 확정 버튼(선택 사항)을 연결합니다.
2. `speed`로 왕복 속도를, `poor/good/perfect` 구간으로 배율과 라벨을 정의합니다.
3. `StartGauge()` 호출 시 패널이 켜지고 버튼이 활성화되며, `onLocked` 이벤트로 선택 결과를 통보합니다.
4. 공격 처리가 끝나면 `Hide()`를 호출해 UI를 닫고 재사용합니다.

### CF_HoldRepeat
1. 누르고 있는 동안 반복 입력이 필요한 UI 요소에 부착합니다.
2. `onStep` 델리게이트에 반복 실행할 동작을 연결합니다.
3. `initialDelay`, `repeatInterval`, `accelerate`, `accelFactor`, `minInterval` 등으로 반복 타이밍을 튜닝합니다.
4. 포인터 업/이탈/비활성화 시 자동으로 코루틴이 종료됩니다.

## 투사체 및 궤적 관련 스크립트

### CF_RangedAttackController
1. 투사체 발사체를 소유한 캐릭터에 부착하고 `preview`, `muzzle`, `projectilePrefab`을 지정합니다.
2. `minDeg`, `maxDeg`, `speed`, `gravityScale`를 설정해 허용 각도와 발사 물리 값을 정합니다.
3. 각도 변경 시 `SetAngleDeg`, 프리뷰 표시 시 `SetPreviewEnabled(true)`를 호출하면 `LateUpdate`에서 `CF_TrajectoryPreview.Draw`가 실행됩니다.
4. 실제 발사 시 `Fire(multiplier)`를 호출해 투사체를 생성하고 배율이 반영된 속도를 `Rigidbody2D.linearVelocity`에 적용합니다.

### CF_ProjectileDamage
1. 투사체 프리팹과 함께 사용하며 `Collider2D`, `Rigidbody2D`가 필수입니다.
2. `hitMask`, `hitTriggers`로 피격 대상 레이어를 설정하고, `CF_IDamageable.ApplyDamage`를 구현한 타겟이 피해를 받습니다.
3. 충돌 후 `Destroy(gameObject)`로 스스로 제거되므로 재사용 시 오브젝트 풀을 고려합니다.

### CF_TrajectoryPreview
1. `LineRenderer`가 있는 GameObject에 유지합니다.
2. `steps`, `timeStep`, `collisionMask`, `skin` 등으로 예측 포인트 계산과 충돌 감지를 세밀하게 조정합니다.
3. `Draw(startPos, startVelocity, gravityScale)`를 호출해 궤적을 갱신하고, 충돌 지점에서는 `blockedColor` 그라디언트를 사용합니다.
4. 필요 시 `Hide()`로 라인을 비웁니다.

## 지형 생성 (그리드/타일맵/라인)

### GridMapGenerator
1. 격자 기반 타일 지형을 만들 GameObject에 부착하고 `tilePrefab`과 (선택) `gridParent`를 지정합니다.
2. `mapWidth`, `minHeight`, `maxHeight`, `tileSize`를 조정해 기본 크기와 간격을 설정합니다.
3. `TerrainPreset`을 선택하거나 `usePresetParams`를 끄고 `hillFrequency`, `hillAmplitude`, `smoothingRadius`, `plateauChance`, `stepBias`를 수동 조절합니다.
4. `Generate()` 호출 시 기존 자식(옵션)을 삭제하고 새로운 타일 프리팹을 배치합니다.

### TilemapHillsGenerator (TilemapTerrain/TilemapMapGenerator.cs)
1. `Grid`가 있는 GameObject에 두고 `bodyMap`, `topMap`, `sideMap`과 타일 자산을 연결합니다. `Reset()`으로 자동 생성할 수 있습니다.
2. `mapWidth`, `minHeight`, `maxHeight`, `fillSolid`, `surfaceOnly`, `mirrorHorizontally` 등으로 지형 형태를 제어합니다.
3. 노이즈 파라미터(`targetWavelength`, `octaves`, `baseFrequency`, `lacunarity`, `persistence`, `baseAmplitude`, `ridgeNoise`, `warpStrength`, `warpFrequency`)를 조합해 언덕을 생성합니다.
4. `maxStepPerColumn`, `minPlateauLen`, `minValleyLen`, `smoothingPasses`로 급격한 높이 변화를 억제하고 생성 후 `Generate()`나 `autoGenerateOnStart`로 적용합니다.

### LineTerrainGenerator
1. `LineRenderer`가 달린 GameObject에 두고 `xStep`, `startY`, `minHeight`, `maxHeight` 등을 설정합니다.
2. `stopMode`를 `BySegments` 또는 `ByWidth`로 고르고, 세그먼트 프리셋(Flat/Gentle/Steep)을 조정하거나 가중치를 바꿔 변화를 줍니다.
3. `smoothing` 옵션(MovingAverage/Chaikin)과 반복 횟수를 조절해 곡선을 다듬고, `hardPointLimit`로 포인트 수를 제한합니다.
4. `Generate()` 호출 또는 `generateOnStart`를 통해 라인을 재생성합니다. 물리 충돌이 필요하면 `LineCollider2DSync`와 함께 사용합니다.

### LineTerrainFromPrefabs
1. `LineRenderer`를 포함한 지형 세그먼트 프리팹을 `segmentPrefabs`에 등록합니다.
2. `segmentCountRange`, `gap`, `seed`, `segmentsParent`를 설정하여 원하는 길이와 배치를 정의합니다.
3. `Build()`나 `buildOnStart`로 실행하면 세그먼트가 순차적으로 배치되고, 필요시 `LineCollider2DSync`가 자동 동기화됩니다.

### LineCollider2DSync
1. `LineRenderer`가 있는 객체에 부착해 라인 포인트와 `EdgeCollider2D`를 일치시킵니다.
2. `createIfMissing`을 켜면 `EdgeCollider2D`가 없을 때 자동으로 추가되며, `colliderYOffset`으로 살짝 아래로 내릴 수 있습니다.
3. `LateUpdate`에서 자동 동기화되지만, 에디터 즉시 반영이 필요하면 `SyncNow()`를 수동 호출합니다.

## 타일맵 기반 장애물 및 스폰

### TilemapObstacleSpawner2D
1. 타일맵 기반 지형 위에 장애물을 랜덤 배치할 때 사용합니다. `solidTilemap`, `obstacleParent`를 지정합니다.
2. `obstacles` 리스트에 프리팹, 가중치, 허용 경사, 겹침 검사 옵션, 클러스터 설정 등을 입력합니다.
3. `density` 또는 `fixedCount`로 장애물 수를 제어하고, `minSpacing`, `blockLayers`, `overlapPadding`으로 간격과 충돌을 관리합니다.
4. 지형이 준비될 때까지 대기하려면 `waitForTerrainBeforeSpawning`, `terrainReadyTimeout`을 활용하고, `SpawnNow()`로 수동 스폰을 실행합니다.

### CrimsonFrontTerrain/Runtime/ObstacleSpawner (MapConfig 전용)
1. `MapConfig`와 `Tilemap` 데이터를 기반으로 일정 간격으로 장애물을 배치하는 간단한 스포너입니다.
2. `groundTilemap`, `obstaclePrefabs`, `config`를 연결하고 `Spawn()`을 호출하면 스폰 존을 피해 장애물을 배치합니다.
3. `Start()`에서 자동 실행되므로 수동 제어 시에는 호출 타이밍을 조절하거나 컴포넌트를 비활성화합니다.

### CrimsonFront.Obstacles/Runtime/ObstacleSpawner
1. 그리드 형태의 자식 Transform을 순회하며 장애물을 배치하는 범용 스포너입니다.
2. `gridParent`, `obstaclePrefabs`, `spawnChance`, `maxObstacles`, `positionJitter`, `randomYRotation` 등을 조정합니다.
3. `excludePoints`와 `noSpawnLayers`로 특정 위치나 영역을 금지하고, `skipCellTag`로 특정 셀을 건너뜁니다.
4. `SpawnNow()`와 `ClearObstacles()`를 에디터 컨텍스트 메뉴나 런타임에서 호출할 수 있습니다.

### CrimsonFront.Obstacles/Runtime/NoSpawnZone2D
1. `Collider2D`를 가진 GameObject에 부착하면 그 영역이 `ObstacleSpawner`의 금지 구역으로 표시됩니다.
2. `OnDrawGizmos()`에서 시각화되므로 배치 작업 시 한눈에 범위를 확인할 수 있습니다.

### CrimsonFront.Obstacles/Editor/ObstacleSpawnerEditor
1. `ObstacleSpawner` 인스펙터에 “Spawn Now”, “Clear Obstacles” 버튼을 추가해 빠르게 배치/초기화할 수 있는 커스텀 에디터입니다.
2. 에디터에서 바로 스폰 결과를 확인하고 조정할 때 활용합니다.

## 맵 프리뷰 및 썸네일

### MapPreviewGenerator
1. 미리보기 캔버스에 부착하고 `mapGenerator`(예: `TilemapHillsGenerator`) 또는 `mapSelector` 중 하나를 연결합니다.
2. `mapParent`는 생성된 타일/프리팹의 부모, `thumbnailDisplay`는 썸네일을 표현할 `RawImage`입니다.
3. `thumbnailSize`, `padding`, `backgroundColor`를 조정하고 `GenerateNewPreview()`를 호출하면 `TerrainThumbnailer.Capture`로 텍스처를 생성해 UI에 배치합니다.

### TerrainThumbnailer
1. 주로 에디터에서 지도 썸네일을 PNG로 저장할 때 사용합니다. `targetParent`, `outputSize`, `outputPath`, `outputFilename`을 설정합니다.
2. `thumbnailCamera`를 지정하거나 비워 두면 임시 직교 카메라가 생성되어 지형을 화면에 맞춥니다.
3. 컨텍스트 메뉴 “Generate Terrain Thumbnail”을 실행하면 PNG를 생성하고 `AssetDatabase.Refresh()`로 에셋을 갱신합니다.
4. 런타임에서는 정적 메서드 `Capture`로 `Texture2D`만 받아서 직접 관리할 수 있습니다.

## 맵 메타데이터 및 선택 시스템

### MapConfig
1. `ScriptableObject` 자산으로 생성하며, 지도 크기·노이즈 파라미터·스폰 존·장애물 수·난수 시드 등을 정의합니다.
2. `TerrainGenerator`와 `CrimsonFrontTerrain/Runtime/ObstacleSpawner`가 해당 설정을 참조합니다.

### MapLibrary
1. 여러 맵 프리팹과 `MapMeta`를 묶는 `ScriptableObject`입니다.
2. `entries` 배열에 이름, 프리팹, 메타, 가중치를 등록하여 `MapSelector`가 사용할 수 있도록 합니다.

### MapMeta
1. 각 맵의 메타데이터(맵 ID, 미리보기 스프라이트, 스폰 구역, 난이도, 태그, 메모)를 담는 `ScriptableObject`입니다.
2. 매치메이킹이나 필터링 시 `MapSelector`가 참조합니다.

### MapSelector
1. 씬에서 `MapLibrary`를 기반으로 맵 프리팹을 선택·인스턴스화하는 컴포넌트입니다.
2. `gridParent`를 지정하지 않으면 씬에서 `Grid`를 찾아 사용하거나 새로 만듭니다.
3. 난이도와 태그 필터(`minDifficulty`, `maxDifficulty`, `requiredTags`)를 적용하고, 가중치 기반 무작위 선택을 위해 “가방 셔플”을 사용합니다.
4. `SelectAndLoad()`로 로드하며, 인스펙터 컨텍스트 메뉴로도 호출 가능합니다.

## 맵 및 장애물 생성 에디터 도구

### CF_LibraryBuilder (EditorWindow)
1. Unity 메뉴 `CrimsonFront/Library Builder`에서 창을 열어 MapLibrary 자산을 구성합니다.
2. 저장 위치, 기존 라이브러리, 메타/프리팹 폴더, 필터(난이도·태그)를 지정하고, 입력 목록을 편집합니다.
3. 선택 항목 추가, 기존 라이브러리 가져오기, 폴더 스캔 기능으로 빠르게 엔트리를 채운 후 “Save MapLibrary”로 자산을 생성합니다.

### CF_SampleGenerator
1. `CrimsonFront/Generate Samples (Maps, Meta, Library)` 메뉴에서 실행해 예제 맵·메타·라이브러리를 자동 생성합니다.
2. 타일셋을 임포트/슬라이스하고 세 가지 샘플 맵(Flat/Hills/Steps)을 프리팹으로 저장한 뒤 MapMeta 및 MapLibrary 자산을 만듭니다.
3. 샘플 자산은 `Assets/CrimsonFrontSamples` 아래에 생성됩니다.

### CF_LowSymmetricMapsGenerator
1. 저지대 대칭 맵(구멍 없음 + 플랫폼)을 일괄 생성하는 에디터 메뉴입니다.
2. 타일셋 슬라이스, 타일 자산 생성, 4가지 변형 맵 제작, MapMeta/Prefab 저장, MapLibrary 업데이트까지 자동으로 수행합니다.
3. 생성된 자산은 `Assets/CrimsonFrontSamples` 하위 폴더에서 확인할 수 있습니다.

### CF_SymmetricMapsGenerator
1. 추가적인 대칭 맵(플랫폼 포함)을 다수 생성하는 에디터 메뉴입니다.
2. 타일셋 슬라이스 후 여러 지형 변형을 생성하고, 각 변형에 대응하는 MapMeta/Prefab을 저장한 뒤 `MapLibrary_Extended.asset`에 등록합니다.
3. 생성 결과 역시 `Assets/CrimsonFrontSamples` 아래에서 확인할 수 있습니다.

## 기타 스크립트

### CF_RangedAttackController.Preview 속성
- `controller.Preview` 속성을 통해 외부에서 연결된 `CF_TrajectoryPreview`를 가져와 추가 조작이 가능합니다.

### CrimsonFront.Obstacles 에디터/런타임
- `ObstacleSpawnerEditor`는 커스텀 인스펙터를 제공하고, `ObstacleSpawner`·`NoSpawnZone2D`와 함께 사용할 때 에디터에서 즉각적인 결과 확인이 가능합니다.

이 문서를 통해 프로젝트 내 스크립트의 역할과 설정 방법을 빠르게 찾아볼 수 있습니다. 필요 시 각 섹션을 복사해 팀 문서나 위키에도 활용해 주세요.
