# Ranged Collision TROUBLESHOOTING

### 증상 A) 궤도 프리뷰가 Ground를 관통
- **원인 1**: 이전 점이 콜라이더 내부에서 시작 → `Linecast`가 false
- **해결**: `CF_TrajectoryPreview`가 시작점 `OverlapPoint`를 먼저 검사하고, 구간은 `Raycast(prev→p)`로 판정하도록 수정됨. `skin`(기본 0.005m)으로 표면 스킵 방지.

### 증상 B) 투사체가 바닥과 부딪히지 않음
체크리스트(위에서 아래 순서로):
1. **레이어 충돌 행렬**: *Project Settings → Physics 2D → Layer Collision Matrix*에서
   - **Projectile 레이어 ↔ Ground 레이어** 교차점이 체크되어 있어야 함.
2. **콜라이더 설정**:
   - 바닥: `Collider2D`(TilemapCollider2D/Box 등), **Is Trigger = false** 권장.
   - 투사체: `Rigidbody2D`(Dynamic), `Collider2D` **필수**.
3. **연속 충돌**: 투사체 `Rigidbody2D.collisionDetectionMode = Continuous` 권장.
4. **Z축**: 2D 게임오브젝트 **Z가 너무 멀어** 물리/렌더가 안 만나는 경우 조정(Z=0 근처).
5. **스크립트 이벤트**:
   - 투사체 콜라이더가 **Trigger면** `OnTriggerEnter2D`가 호출됨. 이 패치에서 두 경우 모두 처리.

### 추가 팁
- 타일맵 + CompositeCollider2D 사용 시, 콜라이더가 동적으로 켜질 때 첫 프레임엔 Raycast가 비는 일시현상이 있을 수 있습니다. 필요한 경우 프리뷰 계산을 1 프레임 지연(`Start`→`LateUpdate`)하거나, `timeStep`/`steps`를 늘려 해상도를 올리세요.
- 프리뷰의 `collisionMask`에 Ground 레이어가 **포함**되어 있는지 반드시 확인하세요.
- 터널링이 여전하면 투사체에 작은 **CircleCollider2D**(반경 0.05~0.1) 사용 및 속도 조정 권장.
