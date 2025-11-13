using UnityEngine;
using UnityEngine.UI; // UI.Text 또는 TMPro.TextMeshProUGUI 사용을 위해 추가

public class DamageTextHandler : MonoBehaviour
{
    [Header("데미지 텍스트")]
    [Tooltip("데미지를 입었을 때 생성될 텍스트 프리팹입니다.")]
    public GameObject damageTextPrefab; // 데미지 텍스트 프리팹
    [Tooltip("데미지 텍스트가 생성될 위치입니다. 지정하지 않으면 적의 위치에 생성됩니다.")]
    public Transform damageTextSpawnPoint; // 데미지 텍스트 생성 위치

    /// <summary>
    /// 데미지를 표시하는 텍스트를 생성합니다.
    /// </summary>
    /// <param name="damageAmount">표시할 데미지 양</param>
    public void ShowDamageText(int damageAmount)
    {
        if (damageTextPrefab == null)
        {
            Debug.LogWarning("DamageTextPrefab이 설정되지 않았습니다.");
            return;
        }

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
}