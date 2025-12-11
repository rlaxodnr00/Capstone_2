using UnityEngine;
using Photon.Pun;
using System.Collections.Generic;

/// <summary>
/// 솔저의 '파괴의 망치' 투사체 스크립트입니다.
/// - 생성 시 데미지와 폭발 범위를 전달받습니다.
/// - 충돌 시 폭발하여 주변에 범위 피해를 줍니다.
/// </summary>
[RequireComponent(typeof(PhotonView), typeof(Rigidbody2D), typeof(Collider2D))]
public class SoldierHammerProjectile : MonoBehaviour, IPunInstantiateMagicCallback
{
    [Header("설정")]
    public float lifeTime = 4f; // 자동 폭발까지의 시간

    [Header("이펙트/사운드 (선택)")]
    public GameObject explosionEffectPrefab;
    public AudioClip explosionSound;

    // 네트워크를 통해 전달받는 값
    private int explosionDamage;
    private float explosionRadius;
    private int ownerActorNr;
    private int ownerLayer;

    private PhotonView pv;
    private Rigidbody2D rb;
    private bool hasExploded = false;

    private void Awake()
    {
        pv = GetComponent<PhotonView>();
        rb = GetComponent<Rigidbody2D>();
    }

    /// <summary>
    /// PhotonNetwork.Instantiate를 통해 생성될 때 호출됩니다.
    /// 데미지, 폭발 범위, 소유자 정보를 받습니다.
    /// </summary>
    public void OnPhotonInstantiate(PhotonMessageInfo info)
    {
        object[] data = info.photonView.InstantiationData;
        if (data != null && data.Length >= 3)
        {
            this.explosionDamage = (int)data[0];
            this.explosionRadius = (float)data[1];
            this.ownerActorNr = (int)data[2];

            PhotonView ownerView = PhotonView.Find(this.ownerActorNr);
            if (ownerView != null)
            {
                this.ownerLayer = ownerView.gameObject.layer;
            }
        }

        // 소유자 클라이언트만 자동 파괴 코루틴을 실행합니다.
        if (pv.IsMine)
        {
            StartCoroutine(DestroyAfterTime(lifeTime));
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // 소유자 클라이언트에서만 충돌 판정을 처리합니다.
        if (!pv.IsMine || hasExploded) return;

        // 자기 자신 또는 아군과 충돌 무시
        if (other.gameObject.layer == ownerLayer) return;

        // 폭발 실행
        Explode();
    }

    private void Explode()
    {
        if (hasExploded) return;
        hasExploded = true;

        // 모든 클라이언트에게 폭발 이펙트와 사운드를 동기화합니다.
        pv.RPC(nameof(ExplodeRPC), RpcTarget.All);

        // 소유자 클라이언트에서만 데미지 판정을 수행합니다.
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, explosionRadius);
        foreach (var hit in hits)
        {
            // 아군 제외
            if (hit.gameObject.layer == ownerLayer) continue;

            var combat = hit.GetComponent<CharacterCombat>();
            if (combat != null)
            {
                combat.RequestTakeDamage(explosionDamage, pv);
            }
        }

        // 네트워크를 통해 오브젝트를 파괴합니다.
        if (pv.IsMine)
        {
            PhotonNetwork.Destroy(gameObject);
        }
    }

    [PunRPC]
    private void ExplodeRPC()
    {
        if (explosionEffectPrefab) Instantiate(explosionEffectPrefab, transform.position, Quaternion.identity);
        if (explosionSound) AudioSource.PlayClipAtPoint(explosionSound, transform.position);
    }

    private System.Collections.IEnumerator DestroyAfterTime(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (this != null && !hasExploded)
        {
            Explode();
        }
    }
}