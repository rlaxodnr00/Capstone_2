﻿using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// 바닥에 설치되는 폭탄:
/// - 설치(PhotonNetwork.Instantiate) 시 소유자(owner)가 설정됩니다.
/// - 일정 시간 후 자동 소멸 또는 누군가 밟으면 폭발.
/// - 비소유자는 폭탄을 보지 못하지만 밟으면 소유자에게 폭발 요청을 보냅니다.
/// - 소유자만 실제 데미지 계산/적용을 수행하고 모든 클라이언트에 폭발 이펙트를 RPC로 알립니다.
/// </summary>
[RequireComponent(typeof(PhotonView), typeof(Collider2D))]
public class GroundBomb : MonoBehaviourPun
{
    [Header("폭발 설정")]
    public int damage = 50;                     // 밟았을 때 주는 기본 데미지
    public int durationTurns = 2;               // 기본 지속 턴 수
    public float explosionRadius = 1.0f;        // 폭발 반경
    public float armDelay = 0.1f;               // 설치 후 잠깐 딜레이(무의식 밟기 방지)
    [Header("비주얼")]
    public string explosionPrefabName;          // (선택) Resources에 있는 폭발 이펙트 프리팹 이름

    [Header("설치 판정")]
    [Tooltip("어떤 레이어를 '바닥(설치 가능)'로 볼지 설정하세요. 예: 'Ground' 레이어를 지정.")]
    public LayerMask installLayers;

    [Header("스냅 설정")]
    [Tooltip("생성 직후 아래로 레이캐스트 해서 바닥을 찾아 스냅할 최대 거리")]
    public float groundSnapMaxDistance = 5f;

    private bool isArmed = false;
    private bool exploded = false;
    private bool installed = false;             // 설치(바닥에 안착) 플래그
    private Collider2D col2d;

    // 렌더/이펙트 제어용
    private Renderer[] renderers;
    private ParticleSystem[] particleSystems;

    // 팀 판정을 위한 TeamManager 캐시
    private TeamManager teamManager;

    // 턴 기반 파괴를 위한 변수
    private int startTurn;

    private void Awake()
    {
        col2d = GetComponent<Collider2D>();
        if (col2d == null) Debug.LogWarning("GroundBomb: Collider2D 필요");
        else col2d.isTrigger = true; // 트리거로 사용

        // Rigidbody2D가 없으면 추가(트리거 이벤트가 발생하려면 적어도 하나의 Rigidbody2D 필요)
        var rb = GetComponent<Rigidbody2D>();
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }
        else
        {
            // 안전하게 트리거 이벤트용 설정
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        }

        // 렌더와 파티클 캐시
        renderers = GetComponentsInChildren<Renderer>(true);
        particleSystems = GetComponentsInChildren<ParticleSystem>(true);

        // TeamManager 캐시 (씬에 하나가 있어야 함)
        teamManager = FindFirstObjectByType<TeamManager>();

        // 필드에 설치 레이어가 지정되지 않았으면 "Ground" 레이어가 있으면 자동으로 설정
        if (installLayers.value == 0)
        {
            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer >= 0)
                installLayers = 1 << groundLayer;
        }

        // [추가] 생성 시 전달된 데이터(데미지, 지속 턴)를 받아옵니다.
        if (photonView.InstantiationData != null && photonView.InstantiationData.Length > 0)
        {
            // 데미지 설정
            if (photonView.InstantiationData[0] is int instantiatedDamage)
            {
                damage = instantiatedDamage;
            }
            // 지속 턴 설정
            if (photonView.InstantiationData.Length > 1 && photonView.InstantiationData[1] is int turns)
            {
                durationTurns = turns;
            }
            Debug.Log($"폭탄 생성: 데미지 {damage}, 지속 {durationTurns}턴");
        }
    }

    private void OnEnable()
    {
        // 생성 직후 가능한 경우 바닥에 스냅하여 설치 상태로 만든다
        bool snapped = SnapToGroundIfPossible();
        StartCoroutine(Co_Arm());

        // 만약 스냅에 실패했다면, 강제로 아래로 이동시켜 설치를 유도합니다.
        if (!snapped && photonView.IsMine)
            StartCoroutine(Co_FallAndInstall());
    
        // [추가] 턴 매니저 이벤트 구독
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnNumberChanged += OnTurnChanged;
            // 현재 턴 번호를 시작 턴으로 기록 (설치된 다음 턴부터 카운트)
            startTurn = TurnManager.Instance.GetCurrentTurnNumber();
        }
    
        // [수정] 모든 클라이언트에서 일단 렌더러를 끈 다음, 적에게만 보이도록 설정
        ToggleRenderers(false);

        // [추가] 설치한 플레이어(소유자)에게는 항상 보이도록 설정합니다.
        if (photonView.IsMine)
        {
            ToggleRenderers(true);
        }
    }

    private void OnDestroy()
    {
        // [추가] 오브젝트 파괴 시 이벤트 구독 해제
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnTurnNumberChanged -= OnTurnChanged;
    }

    private bool SnapToGroundIfPossible()
    {
        // 이미 설치되어 있으면 무시
        if (installed) return true;

        // 설치 레이어가 유효해야 동작
        if (installLayers.value == 0) return false;

        // Raycast 아래 방향으로 바닥 탐지
        Vector2 origin = transform.position;
        RaycastHit2D hit = Physics2D.Raycast(origin, Vector2.down, groundSnapMaxDistance, installLayers);
        if (hit.collider != null)
        {
            // 콜라이더 높이(반높이)만큼 올려서 겹치지 않게 위치 보정
            float yOffset = 0f;
            if (col2d != null)
            {
                // bounds가 초기화되어 있지 않으면 0 나올 수 있으므로 안전 처리
                try
                {
                    yOffset = col2d.bounds.extents.y;
                }
                catch { yOffset = 0f; }
            }

            Vector3 newPos = new Vector3(transform.position.x, hit.point.y + yOffset, transform.position.z);
            transform.position = newPos;
            installed = true;
            return true;
        }
        else
        {
            // 바닥이 가까이 없으면 설치 스냅 실패 — 그대로 두면 기존 설치 판정(충돌 기반)이 작동
            // 필요하면 여기서 Rigidbody를 Dynamic으로 바꿔 자연 낙하하도록 할 수 있음.
            return false;
        }
    }

    /// <summary>
    /// 스냅 설치에 실패했을 경우, 짧은 시간 동안 아래로 이동하여 설치를 유도하는 코루틴입니다.
    /// </summary>
    private IEnumerator Co_FallAndInstall()
    {
        float fallDuration = 1.5f; // 최대 1.5초 동안 시도
        float elapsedTime = 0f;
        float fallSpeed = 2f;

        while (!installed && elapsedTime < fallDuration)
        {
            transform.Translate(Vector3.down * fallSpeed * Time.deltaTime);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator Co_Arm()
    {
        yield return new WaitForSeconds(armDelay);
        isArmed = true;
    }

    // [추가] 턴 변경 시 호출될 메서드
    private void OnTurnChanged(int newTurnNumber)
    {
        // 소유자 클라이언트만 처리하며, 이미 폭발했으면 무시
        if (!photonView.IsMine || exploded) return;

        // 현재 턴이 (시작 턴 + 지속 턴) 이상이 되면 폭발
        if (newTurnNumber >= startTurn + durationTurns)
        {
            DetonateByOwner();
        }
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isArmed) return;
        if (other == null) return;
        if (exploded) return;
    
        var otherGo = other.gameObject;
        if (otherGo == null) return;

        // 충돌 대상에 PhotonView가 있는지 확인 (플레이어/네트워크 오브젝트)
        var otherPv = otherGo.GetComponent<PhotonView>();

        if (otherPv == null)
        {
            // PhotonView가 없으면 레이어 기반으로 '바닥(설치)' 판정
            int otherLayer = otherGo.layer;
            if (((1 << otherLayer) & installLayers.value) != 0)
            {
                installed = true;
            }
            return;
        }

        // [추가] 적 플레이어가 근처에 오면 보이도록 설정
        // [수정] 레이어 기반으로 적을 판별하고, 밟은 적 클라이언트에서만 보이도록 처리
        GameObject ownerGo = PhotonView.Find(photonView.OwnerActorNr)?.gameObject;
        if (ownerGo != null && otherPv.IsMine && ownerGo.layer != otherGo.layer)
        {
            ToggleRenderers(true);
        }

        // 여기부터는 네트워크 오브젝트(플레이어 등)가 밟은 경우
        // 밟은 대상이 설치자 본인인 경우 무시 (PhotonView 비교)
        if (otherPv.OwnerActorNr == photonView.OwnerActorNr)
        {
            return;
        }

        // 설치되지 않았으면 밟혀도 폭발하지 않음
        if (!installed) return;

        // 팀 판정(설치자와 대상 팀이 같으면 무시)
        // [수정] 레이어 기반으로 팀 판정
        ownerGo = PhotonView.Find(photonView.OwnerActorNr)?.gameObject;
        if (ownerGo != null && ownerGo.layer == otherGo.layer)
        {
            return;
        }

        // 비소유자(밟는 쪽)에서는 소유자에게 폭발 요청 RPC 전송
        if (!photonView.IsMine)
        {
            // [수정] 요청자(otherPv)와 폭탄 소유자(photonView.Owner)가 모두 유효할 때만 RPC를 호출합니다.
            if (otherPv != null && otherPv.Owner != null && photonView.Owner != null)
            {
                // otherPv.Owner.ActorNumber는 밟은 플레이어의 고유 번호입니다.
                photonView.RPC(nameof(RPC_RequestDetonate), photonView.Owner, otherPv.Owner.ActorNumber);
            }
            return;
        }

        // 소유자(설치자) 로직: 즉시 폭발 처리
        DetonateByOwner();
    }

    // 소유자에게 전달되는 요청: 요청자가 밟았음을 알림
    [PunRPC]
    private void RPC_RequestDetonate(int requesterActorNumber)
    {
        if (!photonView.IsMine) return; // 소유자만 처리
        if (exploded) return;

        // [수정] 레이어 기반으로 요청자 팀 검증
        GameObject ownerGo = PhotonView.Find(photonView.OwnerActorNr)?.gameObject;
        GameObject requesterGo = PhotonView.Find(requesterActorNumber)?.gameObject;
        if (ownerGo != null && requesterGo != null && ownerGo.layer == requesterGo.layer)
        {
            return; // 아군의 요청이면 무시
        }
        DetonateByOwner();
    }

    /// <summary>
    /// 이 오브젝트의 모든 렌더러를 켜거나 끕니다.
    /// </summary>
    private void ToggleRenderers(bool isVisible)
    {
        if (renderers == null) return;
        foreach (var r in renderers)
        {
            if (r != null) r.enabled = isVisible;
        }
    }

    private void DetonateByOwner()
    {
        if (exploded) return;
        exploded = true;

        // 소유자 로컬에서 피해 계산 및 적용
        ApplyExplosionDamage();

        // 모든 클라이언트에서 폭발 비주얼 및 제거 처리
        photonView.RPC(nameof(RPC_PlayExplodeAndDestroy), RpcTarget.All);

        // [추가] 소유자 클라이언트에서 네트워크 오브젝트를 파괴합니다.
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(photonView);
        }

    }

    private void ApplyExplosionDamage()
    {
        // [수정] 소유자 오브젝트를 찾아 레이어를 기준으로 사용
        GameObject ownerGo = PhotonView.Find(photonView.OwnerActorNr)?.gameObject;
        // 반경 내 모든 콜라이더에 데미지 적용
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
        var damaged = new HashSet<GameObject>();
        foreach (var col in hits)
        {
            if (col == null) continue;
            var go = col.gameObject;
            if (go == null || damaged.Contains(go)) continue;
            if (go == gameObject) continue;

            // 자기 자신은 피해 입지 않음
            var targetPv = go.GetComponent<PhotonView>();
            if (targetPv != null && targetPv.OwnerActorNr == photonView.OwnerActorNr)
                continue;

            // [수정] 레이어 기반으로 아군 제외
            if (ownerGo != null && go.layer == ownerGo.layer) continue;
            damaged.Add(go);

            float adjusted = damage;
            try
            {
                adjusted = SmokeArea.ModifyIncomingDamage(go, adjusted);
            }
            catch { }

            // [수정] CharacterCombat을 통해 데미지 요청
            var enemyCombat = go.GetComponent<CharacterCombat>();
            if (enemyCombat != null)
            {
                enemyCombat.RequestTakeDamage(Mathf.Max(0, Mathf.RoundToInt(adjusted)), photonView);
            }
        }
    }
    [PunRPC]
    private void RPC_PlayExplodeAndDestroy()
    {
        // 폭발 이펙트 재생(선택)
        if (!string.IsNullOrEmpty(explosionPrefabName))
        {
            var prefab = Resources.Load<GameObject>(explosionPrefabName);
            if (prefab != null)
            {
                Instantiate(prefab, transform.position, Quaternion.identity);
            }
        }

        // 비소유자는 로컬 인스턴스만 제거 (소유자는 DetonateByOwner에서 PhotonNetwork.Destroy로 삭제)
        if (!photonView.IsMine)
        {
            Destroy(gameObject);
        }
    }

    // 디버깅: 씬 뷰에서 반경 표시
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, explosionRadius);
    }
}