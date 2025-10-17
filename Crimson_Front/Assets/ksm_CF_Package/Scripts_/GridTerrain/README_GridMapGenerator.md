# GridMapGenerator (격자 기반 무작위 맵 생성기)

## 개요
- 격자(타일) 기반으로 **최대 너비 / 최소·최대 높이 / 사전 설정 / 시드 무작위**를 지원하는 맵 생성기입니다.
- 에디터 확장 없이 **컴포넌트 1개**만으로 제어합니다.

## 설치
1. `GridMapGenerator.cs`를 프로젝트에 추가
2. 씬에 빈 오브젝트를 만들고 `GridMapGenerator` 컴포넌트 부착
3. `Tile Prefab`을 지정(큐브나 스프라이트 등)

## 주요 파라미터
- **Map Width**: 가로 타일 수
- **Min/Max Height**: 각 열의 세로 타일 수 범위
- **Tile Size**: 타일 간격(1이면 밀착)
- **Randomize Seed / Seed**: 시드 설정(재현성 보장)
- **Preset**: Flat / GentleHills / SteepHills / RandomWalk / Custom
- **Use Preset Params**: 체크 해제 시 파라미터 수동 조절
  - Hill Frequency / Amplitude / Smoothing Radius / Plateau Chance / Step Bias
- **Center Horizontally**: 중앙 정렬
- **Floor At Y Zero**: 바닥을 y=0에 맞춤
- **Clear On Generate**: 재생성 시 기존 타일 삭제
- **Auto Generate On Start**: 시작 시 자동 생성

## 사용법
- 인스펙터에서 값 설정 → 컴포넌트 컨텍스트 메뉴 **Generate** 실행
- 또는 런타임/플레이 모드 중 `Generate()` 호출

## 팁
- 대칭 맵: 생성된 높이 배열을 좌우 반사하여 구현
- 섹션형 맵: 구간마다 서로 다른 프리셋/파라미터 적용
- 최적화: 타일 수가 많다면 메시 컴바인/풀링 고려
