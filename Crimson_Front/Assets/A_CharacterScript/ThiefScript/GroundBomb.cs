using System.Collections;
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
    public float explosionRadius = 1.0f;        // 폭발 반경
    public float armDelay = 0.1f;               // 설치 후 잠깐 딜레이(무의식 밟기 방지)
    public float lifeTime = 30f;                // 자동 파괴 시간 (0 이하면 비활성)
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
    }

    private void OnEnable()
    {
        // 생성 직후 가능한 경우 바닥에 스냅하여 설치 상태로 만든다
        SnapToGroundIfPossible();

        StartCoroutine(Co_Arm());
        if (lifeTime > 0f) StartCoroutine(Co_DestroyAfter(lifeTime));

        // 소유자만 보이도록 설정
        UpdateVisibilityForOwner();
    }

    private void SnapToGroundIfPossible()
    {
        // 이미 설치되어 있으면 무시
        if (installed) return;

        // 설치 레이어가 유효해야 동작
        if (installLayers.value == 0) return;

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
        }
        else
        {
            // 바닥이 가까이 없으면 설치 스냅 실패 — 그대로 두면 기존 설치 판정(충돌 기반)이 작동
            // 필요하면 여기서 Rigidbody를 Dynamic으로 바꿔 자연 낙하하도록 할 수 있음.
        }
    }

    private void UpdateVisibilityForOwner()
    {
        bool ownerSees = photonView != null && photonView.IsMine;
        // 렌더러 켜기/끄기
        if (renderers != null)
        {
            foreach (var r in renderers)
            {
                if (r != null) r.enabled = ownerSees;
            }
        }
        // 파티클은 Stop/Play 로 제어 (비소유자는 재생 안함)
        if (particleSystems != null)
        {
            foreach (var ps in particleSystems)
            {
                if (ps == null) continue;
                if (ownerSees)
                {
                    // 설치 순간 재생하지 않고 폭발 시 재생하려면 여기서 Play를 호출하지 않음
                }
                else
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
            }
        }
    }

    private IEnumerator Co_Arm()
    {
        yield return new WaitForSeconds(armDelay);
        isArmed = true;
    }

    private IEnumerator Co_DestroyAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        // 소유자만 네트워크 오브젝트 삭제
        if (photonView.IsMine)
            PhotonNetwork.Destroy(photonView);
        else
            Destroy(gameObject);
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

        // 여기부터는 네트워크 오브젝트(플레이어 등)가 밟은 경우
        // 밟은 대상이 설치자 본인인 경우 무시 (PhotonView 비교)
        if (photonView.Owner != null && otherPv.Owner != null &&
            otherPv.Owner.ActorNumber == photonView.Owner.ActorNumber)
        {
            return;
        }

        // 설치되지 않았으면 밟혀도 폭발하지 않음
        if (!installed) return;

        // 팀 판정(설치자와 대상 팀이 같으면 무시)
        TeamManager.TeamSide? ownerTeam = null;
        TeamManager.TeamSide? targetTeam = null;

        if (teamManager != null && photonView != null && photonView.Owner != null)
        {
            if (teamManager.PlayerTeams != null && teamManager.PlayerTeams.TryGetValue(photonView.Owner.ActorNumber, out var ot))
            {
                ownerTeam = ot;
            }
        }

        if (teamManager != null && otherPv != null && otherPv.Owner != null)
        {
            if (teamManager.PlayerTeams != null && teamManager.PlayerTeams.TryGetValue(otherPv.Owner.ActorNumber, out var tt))
            {
                targetTeam = tt;
            }
        }

        if (ownerTeam.HasValue && targetTeam.HasValue && ownerTeam.Value == targetTeam.Value)
        {
            // 아군이 밟았으므로 무시
            return;
        }

        // 비소유자(밟는 쪽)에서는 소유자에게 폭발 요청 RPC 전송
        if (!photonView.IsMine)
        {
            int requester = -1;
            if (otherPv != null && otherPv.Owner != null) requester = otherPv.Owner.ActorNumber;
            if (photonView.Owner != null)
            {
                photonView.RPC(nameof(RPC_RequestDetonate), photonView.Owner, requester);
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
        // 추가 검증: 요청자가 같은 팀이면 무시
        if (teamManager != null && requesterActorNumber > 0 && photonView.Owner != null)
        {
            if (teamManager.PlayerTeams.TryGetValue(photonView.Owner.ActorNumber, out var ownerTeam)
                && teamManager.PlayerTeams.TryGetValue(requesterActorNumber, out var reqTeam))
            {
                if (ownerTeam == reqTeam) return; // 아군의 요청이면 무시
            }
        }
        DetonateByOwner();
    }

    private void DetonateByOwner()
    {
        if (exploded) return;
        exploded = true;

        // 소유자 로컬에서 피해 계산 및 적용
        ApplyExplosionDamage();

        // 모든 클라이언트에서 폭발 비주얼 및 제거 처리
        photonView.RPC(nameof(RPC_PlayExplodeAndDestroy), RpcTarget.All);

        // 소유자만 네트워크 오브젝트 삭제 요청
        if (photonView.IsMine)
        {
            PhotonNetwork.Destroy(photonView);
        }
    }

    private void ApplyExplosionDamage()
    {
        // 소유자 팀 조회 (있으면 사용)
        TeamManager.TeamSide? ownerTeam = null;
        if (photonView != null && photonView.Owner != null && teamManager != null)
        {
            if (teamManager.PlayerTeams != null && teamManager.PlayerTeams.TryGetValue(photonView.Owner.ActorNumber, out var ot))
            {
                ownerTeam = ot;
            }
        }

        // 반경 내 모든 콜라이더에 데미지 적용
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
        var damaged = new HashSet<GameObject>();
        foreach (var col in hits)
        {
            if (col == null) continue;
            var go = col.gameObject;
            if (go == null || damaged.Contains(go)) continue;
            if (go == gameObject) continue;

            var pv = go.GetComponent<PhotonView>();
            if (pv != null && photonView.Owner != null && pv.Owner != null && pv.Owner.ActorNumber == photonView.Owner.ActorNumber)
                continue;

            if (ownerTeam.HasValue && pv != null && pv.Owner != null && teamManager != null)
            {
                if (teamManager.PlayerTeams.TryGetValue(pv.Owner.ActorNumber, out var targetTeam))
                {
                    if (targetTeam == ownerTeam.Value)
                    {
                        continue;
                    }
                }
            }

            damaged.Add(go);

            float adjusted = damage;
            try
            {
                adjusted = SmokeArea.ModifyIncomingDamage(go, adjusted);
            }
            catch { }

            int finalDamage = Mathf.Max(0, Mathf.RoundToInt(adjusted));
            go.SendMessage("TakeDamage", finalDamage, SendMessageOptions.DontRequireReceiver);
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

        // 비소유자는 로컬 인스턴스만 제거(소유자는 PhotonNetwork.Destroy로 이미 삭제됨/될 것)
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