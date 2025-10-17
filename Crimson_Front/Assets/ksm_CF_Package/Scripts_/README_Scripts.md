# 스크립트 사용 가이드

이 문서는 `Assets/Scripts`에 포함된 모든 스크립트를 어떻게 준비하고 사용하는지 단계별로 설명합니다. 각 절차를 순서대로 따라 하면 코드를 직접 파악하지 않아도 동일한 구성을 재현할 수 있습니다.

## 전투 및 원거리 시스템

### CF_RangedSkillDriver
1. 원거리/근접 스킬 선택 흐름을 담당하는 UI 컨트롤러 GameObject에 컴포넌트를 추가합니다.
2. 각도·데미지 패널, 확인·시작 버튼, `CF_AngleGaugeUI`, `CF_DamageGaugeUI`, 공유 `CF_RangedAttackController`, 참여할 모든 `CF_SkillButton`을 연결합니다.
3. `defaultAngleDeg`, `minAngleDeg`, `maxAngleDeg`, `stepDeg` 값을 조정해 각도 게이지가 노출하려는 스킬과 맞도록 설정합니다.
4. 각 스킬 버튼에서 `SelectSkill`을 호출해 (기본 제공 `CF_SkillButton`은 자동 호출) 원거리 또는 근접 흐름을 시작합니다.
5. 공격 애니메이션이나 판정이 끝나면 `ExitSkillFlow()`를 호출해 UI를 초기화하고 버튼 상호작용을 다시 활성화합니다.

### CF_SkillButton
1. 스킬을 발동해야 하는 `UnityEngine.UI.Button`마다 스크립트를 붙입니다.
2. `driver` 슬롯에 공유 `CF_RangedSkillDriver`를 드래그하면 버튼이 `Awake`, `OnEnable`, `OnDisable`, `OnDestroy`에서 자동으로 등록/해제됩니다.
3. 각도 단계 없이 바로 데미지 게이지로 넘어가야 하는 스킬은 `isRanged` 값을 끕니다.
4. 스킬 처리 중 버튼을 잠가야 하면 `SetInteractable(false)`를 호출합니다. 드라이버가 스킬 진행 동안 자동으로 호출하기도 합니다.

### CF_RangedAttackUI
1. `CF_RangedSkillDriver` 없이 자체 흐름으로 각도·데미지 UI를 돌리고 싶다면 두 패널을 담는 UI 컨테이너에 스크립트를 붙입니다.
2. `angleUI`, `damageUI`, `btnAngleConfirm`, `btnDamageStart`, `controller`를 연결합니다. 같은 GameObject에 `CF_RangedSkillDriver`가 있으면 `disableIfSkillDriverExists` 설정에 따라 자동으로 비활성화됩니다.
3. 각도 슬라이더 → 각도 확정 → 데미지 게이지 순서를 스크립트가 자동 처리하며, `damageUI.onLocked` 이벤트를 통해 `CF_RangedAttackController.Fire`에 최종 배율을 전달합니다.
4. 기본 흐름 외에 궤적 프리뷰를 직접 켜고 끄고 싶다면 `controller.SetPreviewEnabled(true/false)`를 수동으로 호출할 수 있습니다.

### CF_RangedAttackController
1. 투사체 발사 위치를 가진 캐릭터 GameObject에 컴포넌트를 부착합니다.
2. `preview`(= `CF_TrajectoryPreview`), 총구 `Transform`, 투사체 프리팹을 지정합니다. 프리팹에는 반드시 `Rigidbody2D`가 있어야 초기 속도를 적용할 수 있습니다.
3. `speed`, `gravityScale`, `minDeg`, `maxDeg`를 원하는 투사체 움직임에 맞춰 조정합니다.
4. 플레이어가 각도를 선택하는 동안 `SetPreviewEnabled(true)`와 `SetAngleDeg(angle)`을 호출하면 `LateUpdate`에서 `preview.Draw`가 실행됩니다.
5. 데미지 게이지가 확정되면 `Fire(multiplier)`를 호출해 투사체를 생성하고 배율이 반영된 발사 속도를 적용합니다.

### CF_AngleGaugeUI
1. 0~1 범위로 각도를 표현하는 슬라이더와, 필요하면 좌/우 단계 이동 버튼을 연결합니다.
2. 플레이어가 슬라이더나 버튼을 조작할 때 반응하려면 `onAngleChanged`에 콜백을 등록합니다. 각도값(도 단위)을 인자로 받습니다.
3. `minDeg`, `maxDeg`, `stepDeg`를 조정해 유효 각도 범위와 증분을 제한합니다.
4. 버튼에는 `CF_HoldRepeat`가 자동 부착돼 있어 길게 눌러도 반복됩니다. 각도 고정 시 `SetControlsEnabled`로 슬라이더와 반복 로직을 함께 잠글 수 있습니다.

### CF_DamageGaugeUI
1. 0~1 사이를 왕복하는 슬라이더와 `Lock`을 호출할 확인 버튼(선택 사항)을 지정합니다.
2. `speed`로 바늘 이동 속도를 조절하고, `poor`, `good`, `perfect` 구간을 원하는 배율과 라벨로 맞춥니다.
3. 데미지 타이밍을 잡아야 할 때 `StartGauge()`를 호출하면 패널이 노출되고 버튼이 활성화되며 슬라이더가 왕복을 시작합니다.
4. `onLocked += (multiplier, label) => { ... }` 처럼 리스너를 구현해 선택 구간을 처리하고, 흐름이 끝나면 `Hide()`로 패널을 숨깁니다.

### CF_HoldRepeat
1. 길게 눌렀을 때 반복 동작이 필요한 UI 요소에 컴포넌트를 추가합니다.
2. `onStep` 델리게이트에 실행할 동작을 연결하면 포인터 다운과 반복마다 호출됩니다.
3. `initialDelay`, `repeatInterval`, `accelerate`, `accelFactor`, `minInterval`로 반복 간격을 제어합니다. 포인터 업/이탈 또는 GameObject 비활성화 시 루프가 자동 종료됩니다.

### CF_TrajectoryPreview
1. `LineRenderer`가 있는 GameObject에 스크립트를 유지합니다. `Awake`에서 렌더러를 초기화합니다.
2. `steps`와 `timeStep`으로 예측 포인트 수와 간격을 정하고, 충돌 판정을 위해 `LayerMask`와 `skin`(미세 오프셋)을 설정합니다.
3. 궤적이 정상인지 막혔는지 보여줄 `normalColor`, `blockedColor` 그라디언트를 제공합니다.
4. 궤적을 표시하고 싶은 프레임마다 `Draw(startPos, startVelocity, gravityScale)`를 호출하고, 숨길 때는 `Hide()`로 라인을 비웁니다.

### CF_ProjectileDamage
1. 투사체 프리팹에 스크립트를 붙이고 `Collider2D`, `Rigidbody2D`를 함께 배치합니다. `Reset`이 권장 물리 설정을 자동 반영합니다.
2. 데미지를 받아야 하는 레이어를 `hitMask`에 지정하고, 트리거 충돌도 판정하려면 `hitTriggers`를 켭니다.
3. 피격 대상에 `CF_IDamageable` 인터페이스를 구현해 `ApplyDamage(float amount)`에서 실제 피해 처리 로직을 작성합니다.
4. 스킬에 맞는 `baseDamage`(필요 시 `team`) 값을 지정하고, 피격 후에는 투사체가 스스로 파괴되도록 둡니다.

## 지형 생성 및 배치

### GridMapGenerator
1. 격자 기반 지형을 배치할 빈 GameObject에 제너레이터를 붙입니다.
2. 복제할 블록 프리팹을 `tilePrefab`에, 결과물을 담을 부모가 있다면 `gridParent`에 지정합니다. 비워두면 자동 생성됩니다.
3. `mapWidth`, `minHeight`, `maxHeight`, `tileSize`를 조정해 플레이 구역 크기에 맞춥니다.
4. `usePresetParams`를 켠 상태에서 `TerrainPreset`을 바꾸거나, 끄고 나서 `hillFrequency`, `hillAmplitude`, `smoothingRadius`, `plateauChance`, `stepBias`를 직접 미세 조정합니다.
5. 매번 다른 지형이 필요하다면 `randomizeSeed`를 켜고, 아니면 고정 `seed`로 반복 생성합니다. 중앙 정렬이 필요하면 `centerHorizontally`, 최하단을 월드 0에 맞추려면 `floorAtYZero`를 켭니다.
6. 컨텍스트 메뉴나 런타임에서 `Generate()`를 호출하면 ( `clearOnGenerate` 가 켜진 경우) 기존 타일을 지우고 새 지형을 생성합니다.

### TilemapHillsGenerator (TilemapTerrain/TilemapMapGenerator.cs)
1. 이미 `Grid`가 있는 GameObject에 컴포넌트를 배치합니다. `Reset`을 호출하면 몸통/상단/측면 Tilemap 자식이 자동 생성됩니다.
2. `bodyTile`, `topTile`, `sideTile`을 지정하고 필요하다면 커스텀 Tilemap을 수동으로 연결합니다.
3. `mapWidth`, `minHeight`, `maxHeight` 등 기본 크기를 정하고, `fillSolid`, `surfaceOnly`, 좌우 대칭(`mirrorHorizontally`) 여부를 선택합니다.
4. 노이즈 계열을 조합해 언덕 모양을 만듭니다: `targetWavelength`, `octaves`, `baseFrequency`, `lacunarity`, `persistence`, `baseAmplitude`, `ridgeNoise`, 그리고 영역 왜곡용 `warpStrength`, `warpFrequency`를 조정합니다.
5. `maxStepPerColumn`, `minPlateauLen`, `minValleyLen`으로 급격한 변화를 제한하고, `smoothingPasses`, `smoothingRadius`를 늘려 지형을 부드럽게 할 수 있습니다.
6. `Generate()`를 호출하면 필요 시 한 프레임 지연(`deferOneFrame`) 후 지형이 타일맵에 그려집니다. `autoGenerateOnStart`를 켜면 런타임에서도 자동 갱신됩니다.

### TilemapObstacleSpawner2D
1. 단단한 지면을 표현하는 Tilemap 근처에 스크립트를 붙이고, 해당 Tilemap을 `solidTilemap`에 할당합니다. `obstacleParent`를 지정하거나 비워 두면 스크립트 아래에 생성됩니다.
2. `obstacles` 리스트에 프리팹 엔트리를 추가하고, 각 엔트리에 배치 가중치, 대략적 크기(미지정 시 Renderer/Collider로 추정), Y 오프셋, 클러스터 설정, 경사/충돌 체크 옵션을 입력합니다.
3. `density` 기반 확률 배치를 사용할지, `fixedCount >= 0`로 고정 개수를 둘지 결정하고 `minSpacing`으로 간격을 강제합니다. `blockLayers`, `overlapPadding`으로 Physics2D 겹침 검사를 제어합니다.
4. `useTopExposedCells`, `placeYOffset`, `maxSlopeStep`를 조정해 어떤 타일 좌표가 후보가 되는지 결정하고, `mirrorSymmetry`, `mirrorCenterX`, `forbidAreas`로 좌우 대칭이나 금지 영역을 설정합니다.
5. `randomSeed`, `randomizeSeedEachRun`으로 난수를 제어하고, `waitForTerrainBeforeSpawning`, `terrainReadyTimeout`으로 타일맵 준비 상태를 확인합니다. `SpawnNow()`를 수동으로 호출하거나 지형이 준비되면 자동 실행되도록 둘 수 있으며, 디버그용으로 `drawGizmos`를 켜면 후보/배치 지점을 시각화합니다.

### LineTerrainGenerator
1. `LineRenderer`가 달린 GameObject에 스크립트를 유지합니다. `ApplyStyling`에서 자동으로 선 두께, 색, 좌표계 설정을 적용합니다.
2. `stopMode`를 `BySegments`(세그먼트 수 기반) 또는 `ByWidth`(전체 길이 기반) 가운데 선택합니다. 전자를 쓰면 `totalSegments`와 세그먼트 프리셋을, 후자를 쓰면 `totalWidth`를 사용합니다.
3. `xStep`, `startY`, `minHeight`, `maxHeight`로 포인트 간격과 높이 제한을 맞춥니다. `randomizeSegments`를 끌 경우 평지→완만→급경사 순으로 반복하며, 켜두면 `segmentWeights`에 따라 무작위 선택합니다.
4. 필요하다면 `hardPointLimit`로 포인트 수를 제한하고, `smoothing`, `smoothingIterations`, `movingAverageRadius`, `smoothingPreserveEnds`를 조정해 후처리로 라인을 다듬습니다.
5. `Generate()`를 호출하거나 `generateOnStart`를 켜 두면 `LineRenderer`가 재구성됩니다. 물리 충돌이 필요하면 `LineCollider2DSync`와 함께 사용하세요.

### LineTerrainFromPrefabs
1. 각기 다른 선형 지형 조각 프리팹을 준비합니다. 각 프리팹의 `LineRenderer`가 로컬 X=0에서 시작해 양의 값으로 끝나야 합니다.
2. `segmentPrefabs`에 프리팹을 등록하고, `segmentCountRange`, `gap`, `seed`(-1이면 매번 무작위)를 설정합니다.
3. 결과물을 배치할 부모를 `segmentsParent`에 지정합니다. 스크립트가 빌드 전에 자식들을 정리합니다.
4. `Build()`를 호출하거나 `buildOnStart`를 켜 두면 프리팹이 순차적으로 생성되고 앞선 세그먼트 끝점에 맞춰 오프셋됩니다. 프리팹에 `LineCollider2DSync`가 있다면 즉시 콜라이더를 동기화합니다.

### LineCollider2DSync
1. `LineRenderer`와 같은 GameObject에 붙이고, `createIfMissing`을 켜면 `EdgeCollider2D`가 없을 때 자동 생성합니다.
2. 렌더러보다 살짝 아래에 콜라이더가 위치해야 한다면 `colliderYOffset`을 설정합니다.
3. 에디터에서 라인을 수정했다면 `SyncNow()`를 직접 호출하고, 플레이 중에는 `LateUpdate`에서 자동으로 동기화됩니다.
4. `LineTerrainGenerator`, `LineTerrainFromPrefabs`와 함께 사용하면 시각적 곡선과 물리 콜라이더를 항상 일치시킬 수 있습니다.

## 맵 프리뷰 및 썸네일

### MapPreviewGenerator
1. 미리보기 UI를 제어하는 GameObject에 스크립트를 붙이고, `mapGenerator`(`TilemapHillsGenerator`) 또는 맵 라이브러리에서 선택·로드를 담당하는 `mapSelector` 중 하나를 연결합니다.
2. 생성된 타일이나 프리팹을 담을 부모를 `mapParent`에, 썸네일을 표시할 `RawImage`를 `thumbnailDisplay`에 지정합니다.
3. `thumbnailSize`, `padding`, `backgroundColor`로 캡처 결과를 조정합니다. 프리뷰 생성 시 `mapParent`의 기존 자식과 썸네일 텍스처를 초기화합니다.
4. 새 미리보기가 필요할 때 `GenerateNewPreview()`를 호출합니다. `mapSelector`가 없으면 내부에서 시드를 무작위로 뽑습니다(외부에서 값 주입 가능).
5. 런타임 환경에 `TerrainThumbnailer.Capture`가 존재해야 합니다. 생성된 `Texture2D`를 `RawImage`에 대입하고 이전 썸네일을 정리합니다.

### TerrainThumbnailer
1. 에디터 유틸리티용 GameObject에 스크립트를 붙이고, 캡처할 메쉬나 타일맵을 포함하는 부모 Transform을 `targetParent`에 설정합니다.
2. `outputSize`, `outputPath`, `outputFilename`, `padding`, `cameraBackgroundColor`를 정하고, 필요하면 직접 만든 카메라를 `thumbnailCamera`에 연결합니다. 비우면 임시 직교 카메라를 생성해 경계에 맞춥니다.
3. 에디터 컨텍스트 메뉴 **Generate Terrain Thumbnail**(또는 `CaptureThumbnail()`)을 실행하면 PNG가 `Assets/outputPath` 아래에 저장되고 `AssetDatabase.Refresh()`로 즉시 반영됩니다.
4. 런타임에서는 정적 메서드 `Capture(target, size, padding, bgColor, camera)`를 호출해 `Texture2D`를 얻을 수 있습니다. 반환된 텍스처 수명 관리는 호출자가 직접 해야 합니다.
5. `targetParent` 하위에 렌더러가 없으면 경계가 0으로 계산되어 썸네일이 생성되지 않으니 주의하세요.
