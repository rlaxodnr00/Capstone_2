using UnityEngine;
using System;
using System.Collections;
using Photon.Pun;

/// <summary>
/// 캐릭터의 체력(HP)을 관리하는 컴포넌트입니다.
/// 데미지 적용, 회복, 사망 처리 및 관련 이벤트를 담당합니다.
/// </summary>

[RequireComponent(typeof(PhotonView))]
public class CharacterHealth : MonoBehaviour, IPunObservable, IBattleActor

{
    [Header("체력 설정")]
    public int maxHP = 100;
    [SerializeField] private int currentHP;

    [Header("상태")]
    [Tooltip("현재 적용 중인 피해 감소율 (0.0 = 0%, 1.0 = 100%)")]
    [SerializeField] private float damageReductionFactor = 0f;
    private Coroutine damageReductionCoroutine;

    // [추가] 턴 기반 피해 감소
    private int damageReductionEndTurn = -1;

    private PhotonView pv;

    [Header("사운드")]
    public AudioSource audioSource;
    public AudioClip hitSound; // 피격 시 재생할 사운드
    public AudioClip deathSound; // 사망 시 재생할 사운드

    // --- 이벤트 ---
    /// <summary>
    /// 체력이 변경될 때 호출되는 이벤트입니다. (입은 데미지, 현재 HP, 최대 HP)
    /// UI(HP바) 업데이트에 사용됩니다.
    /// </summary>
    public event Action<int, int, int> OnHealthChanged;

    /// <summary>
    /// 체력이 0 이하가 되어 사망했을 때 호출되는 이벤트입니다.
    /// </summary>
    public event Action OnDied;

    // --- 프로퍼티 ---
    /// <summary>
    /// 현재 체력을 반환합니다.
    /// </summary>
    public int CurrentHP => currentHP;

    public Vector2 Position => transform.position;

    /// <summary>
    /// 캐릭터가 사망했는지 여부를 반환합니다.
    /// </summary>
    public bool IsDead() => currentHP <= 0;

    private void Awake()
    {
        // 시작 시 체력을 최대로 설정합니다.
        pv = GetComponent<PhotonView>();
        currentHP = maxHP;

        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
    }

    private void Start()
    {
        // UI 등이 초기 체력 값을 알 수 있도록 이벤트를 한번 호출합니다.
        OnHealthChanged?.Invoke(0, currentHP, maxHP);

        // [추가] 턴 매니저 이벤트 구독
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnNumberChanged += OnTurnChanged;
        }

        // 사망 시 TurnManager에서 캐릭터를 제거하도록 이벤트 구독
        // BattleManager에서 SubscribeToCharacterDeathEvents() 로 구독하고 있으므로
        // 중복 구독하지 않도록 주석 처리함
        // OnDied += HandleCharacterDeath;
    }

    private void OnDestroy()
    {
        // [추가] 이벤트 구독 해제
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnNumberChanged -= OnTurnChanged;
        }
        OnDied -= HandleCharacterDeath;
    }

    private void HandleCharacterDeath()
    {
        TurnManager.Instance?.RemoveCharacterFromBattle(gameObject);
    }

    /// <summary>
    /// 캐릭터에게 데미지를 적용합니다. 피해량 감소 효과가 반영됩니다.
    /// </summary>
    /// <param name="damage">적용할 기본 데미지 양</param>
    public void ApplyDamage(int damage)
    {
        if (IsDead()) return;

        // 최종 데미지 = 기본 데미지 * (1 - 피해 감소율)
        int finalDamage = Mathf.RoundToInt(Mathf.Abs(damage) * (1 - damageReductionFactor));
        if (finalDamage > 0 && audioSource != null && hitSound != null)
        {
            audioSource.PlayOneShot(hitSound);
        }

        // 체력 변경은 마스터 클라이언트가 계산하고 RPC로 동기화하는 것이 안전합니다.
        // 하지만 이 프로젝트에서는 CharacterCombat의 RPC를 통해 이미 모든 클라이언트에서 호출되므로,
        // 각 클라이언트가 로컬에서 체력을 변경해도 동일한 결과가 나옵니다.
        int newHP = Mathf.Clamp(currentHP - finalDamage, 0, maxHP);
        // RPC를 통해 모든 클라이언트의 체력을 동기화합니다.
        // OnDied 이벤트는 SyncHealthRPC에서 처리하므로 여기서는 호출하지 않습니다.
        pv.RPC(nameof(SyncHealthRPC), RpcTarget.All, newHP, finalDamage);
    }

    public void ApplyDamage(DamageProfile damageProfile)
    {
        ApplyDamage(damageProfile.amount);
    }

    /// <summary>
    /// 캐릭터의 체력 회복을 네트워크에 요청합니다.
    /// </summary>
    /// <param name="amount">회복할 체력 양</param>
    public void RequestHeal(int amount)
    {
        if (IsDead()) return;
        // 회복은 내 캐릭터 또는 마스터 클라이언트만 요청할 수 있도록 제한하는 것이 좋습니다.
        if (pv.IsMine || PhotonNetwork.IsMasterClient)
        {
            int newHP = Mathf.Clamp(currentHP + Mathf.Abs(amount), 0, maxHP);
            pv.RPC(nameof(SyncHealthRPC), RpcTarget.All, newHP, 0); // 회복 시에는 damageTaken을 0으로 보냅니다.
        }
    }
    
    /// <summary>
    /// 지정된 시간 동안 피해 감소 효과 적용을 네트워크에 요청합니다.
    /// </summary>
    /// <param name="reductionFactor">피해 감소율 (0.5 = 50% 감소)</param>
    /// <param name="duration">지속 시간 (초)</param>
    public void RequestDamageReduction(float reductionFactor, float duration)
    {
        if (pv.IsMine || PhotonNetwork.IsMasterClient)
        {
            pv.RPC(nameof(ApplyDamageReductionRPC), RpcTarget.All, reductionFactor, duration);
        }
    }

    // [추가] 턴 기반 피해 감소 요청 (소유자 클라이언트에서 호출)
    public void RequestDamageReductionByTurn(float reduction, int turns)
    {
        if (!pv.IsMine) return;
        // [수정] 턴이 끝날 때 버프가 해제되도록 현재 턴 + 지속 턴으로 계산
        int endTurn = TurnManager.Instance.GetCurrentTurnNumber() + turns;
        pv.RPC(nameof(RPC_ApplyDamageReductionByTurn), RpcTarget.All, reduction, endTurn);
    }

    [PunRPC]
    private void SyncHealthRPC(int newHP, int damageTaken)
    {
        bool wasAlive = currentHP > 0;
        currentHP = newHP;
        OnHealthChanged?.Invoke(damageTaken, currentHP, maxHP);

        // Enemy.cs가 없는 경우에만 DamageTextHandler를 직접 호출
        if (GetComponent<Enemy>() == null)
        {
            var damageTextHandler = GetComponent<DamageTextHandler>();
            if (damageTextHandler != null && damageTaken > 0)
                damageTextHandler.ShowDamageText(damageTaken);
        }
        
        // 체력이 0 이하가 되어 사망했을 때 OnDied 이벤트 호출 및 사망 모션 재생
        if (wasAlive && currentHP <= 0)
        {
            // 사망 모션 재생
            CharacterAnimation charAnim = GetComponent<CharacterAnimation>();
            if (charAnim != null)
            {
                charAnim.SetDie();
            }
            
            OnDied?.Invoke();
            if (audioSource != null && deathSound != null)
            {
                audioSource.PlayOneShot(deathSound);
            }
        }
    }

    /// <summary>
    /// [RPC] BattleManager로부터 호출되어 캐릭터를 비활성화합니다.
    /// </summary>
    [PunRPC]
    private void RPC_DisableCharacter()
    {
        // 이 RPC는 캐릭터 사망 시 모든 클라이언트에서 확실하게 비활성화하기 위해 호출됩니다.
        // gameObject.SetActive(false);
    }

    [PunRPC]
    private void ApplyDamageReductionRPC(float reductionFactor, float duration)
    {
        if (damageReductionCoroutine != null) StopCoroutine(damageReductionCoroutine);
        damageReductionCoroutine = StartCoroutine(DamageReductionRoutine(reductionFactor, duration));
    }

    [PunRPC]
    private void RPC_ApplyDamageReductionByTurn(float reduction, int endTurn)
    {
        damageReductionFactor = reduction;
        damageReductionEndTurn = endTurn;
        Debug.Log($"{gameObject.name}: {reduction * 100}% 피해 감소 효과를 {endTurn}턴까지 받습니다.");
    }

    // 턴 변경 시 호출될 메서드
    private void OnTurnChanged(int newTurnNumber)
    {
        // 턴 기반 버프 만료 체크 (newTurnNumber가 endTurn보다 커지면 만료)
        if (damageReductionEndTurn > 0 && newTurnNumber > damageReductionEndTurn)
        {
            damageReductionFactor = 0f;
            damageReductionEndTurn = -1;
            Debug.Log($"{gameObject.name}: 턴 기반 피해 감소 효과가 만료되었습니다.");
        }
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        // IPunObservable 인터페이스를 위해 필요하지만, RPC를 사용하므로 내용은 비워둡니다.
        // 만약 실시간으로 계속 동기화해야 하는 값이 있다면 여기에 작성합니다.
        // 예: stream.SendNext(currentHP); / currentHP = (int)stream.ReceiveNext();
    }

    private IEnumerator DamageReductionRoutine(float factor, float duration)
    {
        damageReductionFactor = Mathf.Clamp01(factor);
        Debug.Log($"피해 감소 {factor * 100}% 효과가 {duration}초 동안 활성화됩니다.");
        yield return new WaitForSeconds(duration);
        damageReductionFactor = 0f;
        Debug.Log("피해 감소 효과가 종료되었습니다.");
    }
}
