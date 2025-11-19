using UnityEngine;
using UnityEngine.UI; // UI.Text 또는 TMPro.TextMeshProUGUI 사용을 위해 추가
using System.Collections;

[RequireComponent(typeof(CharacterHealth))] // CharacterHealth 컴포넌트가 반드시 필요함을 명시
public class Enemy : MonoBehaviour
{
    [Header("체력 및 UI")]
    [Tooltip("적의 최대 체력입니다. CharacterHealth 컴포넌트의 maxHP를 시작 시 이 값으로 설정합니다.")]
    public int maxHP = 150;
    [Tooltip("체력 바 UI의 Image 컴포넌트입니다. Image Type이 Filled로 설정되어 있어야 합니다.")]
    public Image hpBarImage; // 체력 바 이미지

    [Header("데미지 텍스트")]
    [Tooltip("데미지를 입었을 때 생성될 텍스트 프리팹입니다.")]
    public GameObject damageTextPrefab; // 데미지 텍스트 프리팹
    [Tooltip("데미지 텍스트가 생성될 위치입니다. 지정하지 않으면 적의 위치에 생성됩니다.")]
    public Transform damageTextSpawnPoint; // 데미지 텍스트 생성 위치

    [Header("자동 체력 회복")]
    [Tooltip("체력 자동 회복 기능을 사용할지 여부를 설정합니다.")]
    public bool enableRegeneration = false;
    [Tooltip("마지막 피격 후 몇 초 뒤에 회복을 시작할지 설정합니다.")]
    public float regenerationDelay = 5.0f;
    [Tooltip("회복 주기(초)입니다. 이 시간마다 체력이 회복됩니다.")]
    public float regenerationInterval = 1.0f;
    [Tooltip("매 주기마다 회복될 체력의 양입니다.")]
    public int regenerationAmount = 5;

    private CharacterHealth characterHealth;

    private void Awake()
    {
        // CharacterHealth 컴포넌트를 가져옵니다.
        characterHealth = GetComponent<CharacterHealth>();

        // 이 스크립트에서 설정한 maxHP 값을 CharacterHealth 컴포넌트에 적용합니다.
        characterHealth.maxHP = maxHP;
    }

    private void OnEnable()
    {
        // 데미지를 받을 때마다 OnDamageTaken 함수를 호출하도록 이벤트에 등록합니다.
        characterHealth.OnHealthChanged += OnDamageTaken;
        // 체력이 0이 되었을 때 OnDeath 함수를 호출하도록 이벤트에 등록합니다.
        characterHealth.OnDied += OnDeath;
    }

    private void OnDisable()
    {
        // 오브젝트가 비활성화될 때 이벤트에서 해제하여 오류를 방지합니다.
        characterHealth.OnHealthChanged -= OnDamageTaken;
        characterHealth.OnDied -= OnDeath;
    }

    /// <summary>
    /// 데미지를 입었을 때 호출되는 함수입니다.
    /// </summary>
    /// <param name="damageTaken">입은 데미지</param>
    /// <param name="currentHP">현재 체력</param>
    /// <param name="maxHP">최대 체력</param>
    private void OnDamageTaken(int damageTaken, int currentHP, int maxHP)
    {
        // 체력 바 UI 업데이트
        if (hpBarImage != null)
        {
            hpBarImage.fillAmount = (float)currentHP / maxHP;
        }
        
        // 데미지를 입었을 경우에만 데미지 텍스트 표시 (회복 시에는 표시 안 함)
        if (damageTaken > 0)
        {
            ShowDamageText(damageTaken);
        }

        // 자동 회복 로직 (기능이 활성화되어 있고, 데미지를 입었을 때만)
        if (enableRegeneration && damageTaken > 0 && gameObject.activeInHierarchy)
        {
            // 기존에 실행 중인 회복 코루틴이 있다면 중지시킵니다.
            StopAllCoroutines();
            // 새로운 회복 코루틴을 시작합니다.
            StartCoroutine(RegenerateHealth());
        }
    }

    private void OnDeath()
    {
        Debug.Log($"{gameObject.name}이(가) 사망했습니다.");
        // 사망 시 모든 코루틴을 중지하여 더 이상 회복하지 않도록 합니다.
        StopAllCoroutines();
        // 여기에 사망 시 처리할 로직을 추가하세요 (예: 아이템 드랍, 오브젝트 파괴 등)
        Destroy(gameObject, 1.0f); // 1초 후 오브젝트 파괴
    }

    /// <summary>
    /// 데미지를 표시하는 텍스트를 생성합니다.
    /// </summary>
    /// <param name="damageAmount">표시할 데미지 양</param>
    public void ShowDamageText(int damageAmount)
    {
        if (damageTextPrefab == null) return;

        // 데미지 텍스트 생성 위치 결정
        Vector3 spawnPosition = (damageTextSpawnPoint != null) ? damageTextSpawnPoint.position : transform.position;

        // 프리팹 인스턴스화
        GameObject textInstance = Instantiate(damageTextPrefab, spawnPosition, Quaternion.identity);

        // 2초 후에 생성된 데미지 텍스트 오브젝트를 자동으로 파괴합니다.
        Destroy(textInstance, 2.0f);

        // 텍스트 컴포넌트 찾기 (TextMeshPro 또는 기본 Text)
        var textMesh = textInstance.GetComponentInChildren<TMPro.TextMeshPro>();
        if (textMesh != null)
        {
            textMesh.text = damageAmount.ToString();
        }
        else
        {
            var regularText = textInstance.GetComponentInChildren<Text>();
            if (regularText != null)
            {
                regularText.text = damageAmount.ToString();
            }
        }
    }

    /// <summary>
    /// 지정된 딜레이 이후 체력을 자동으로 회복하기 시작하는 코루틴입니다.
    /// </summary>
    private IEnumerator RegenerateHealth()
    {
        // 마지막 피격 후 지정된 시간만큼 기다립니다.
        yield return new WaitForSeconds(regenerationDelay);

        // 체력이 가득 찰 때까지 주기적으로 회복을 시도합니다.
        while (characterHealth.CurrentHP < characterHealth.maxHP)
        {
            // 체력을 회복시킵니다. ApplyDamage에 음수 값을 주어 회복을 구현합니다.
            // 임시로 주석처리
            //characterHealth.Heal(regenerationAmount);

            // 다음 회복까지 지정된 시간만큼 기다립니다.
            yield return new WaitForSeconds(regenerationInterval);
        }
    }
}
