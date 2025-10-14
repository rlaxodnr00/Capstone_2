using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class LoadingAndCharSelectManager : MonoBehaviour
{
    [Header("Panels")]
    public GameObject loadingPanel;     // 로딩 연출용
    public GameObject charSelectPanel;  // 캐릭터 선택 UI

    [Header("Loading UI")]
    public TextMeshProUGUI loadingText; // "로딩중..." 같은 표시
    public float minLoadingTime = 5f;   // 최소 로딩 시간

    [Header("Char Select UI")]
    public Button[] charButtons;        // 캐릭터 선택 버튼들 (5개 가정)
    public Button confirmButton;        // 확정 버튼
    public TextMeshProUGUI timerText;   // 제한 시간 표시
    public float selectTimeLimit = 15f; // 캐릭터 선택 제한 시간
    private float selectTimer;
    private bool isConfirmed = false;

    private int[] selectedChars = new int[2]; // 선택한 캐릭터 ID 저장
    private int selectedCount = 0;

    void Start()
    {
        // 처음엔 로딩 패널만 켜짐
        loadingPanel.SetActive(true);
        charSelectPanel.SetActive(false);

        StartCoroutine(LoadingSequence());
    }

    private IEnumerator LoadingSequence()
    {
        // 고정된 최소 로딩 시간
        float elapsed = 0f;
        while (elapsed < minLoadingTime)
        {
            elapsed += Time.deltaTime;
            loadingText.text = $"로딩중... {elapsed:0.0}s";
            yield return null;
        }

        // TODO: 여기서 Photon에서 "모두 로딩 완료" 신호 체크 로직 넣을 수 있음
        // 지금은 단순히 바로 넘어감
        ShowCharSelect();
    }

    private void ShowCharSelect()
    {
        loadingPanel.SetActive(false);
        charSelectPanel.SetActive(true);

        // 초기화
        selectedCount = 0;
        isConfirmed = false;
        selectTimer = selectTimeLimit;

        // 버튼 이벤트 등록
        foreach (var btn in charButtons)
        {
            int id = btn.transform.GetSiblingIndex(); // 버튼 순서 = 캐릭터 ID
            btn.onClick.AddListener(() => OnCharSelect(id));
        }

        confirmButton.onClick.AddListener(OnConfirmSelect);
    }

    void Update()
    {
        if (charSelectPanel.activeSelf && !isConfirmed)
        {
            selectTimer -= Time.deltaTime;
            timerText.text = $"남은 시간: {Mathf.CeilToInt(selectTimer)}초";

            if (selectTimer <= 0f)
            {
                FinalizeSelection();
            }
        }
    }

    private void OnCharSelect(int charId)
    {
        if (isConfirmed) return;
        if (selectedCount >= 2) return; // 2개까지만 선택 가능

        selectedChars[selectedCount] = charId;
        selectedCount++;

        Debug.Log($"캐릭터 선택됨: {charId}");
    }

    private void OnConfirmSelect()
    {
        if (selectedCount > 0) // 최소 1개 이상 선택해야 확정 가능
        {
            isConfirmed = true;
            FinalizeSelection();
        }
    }

    private void FinalizeSelection()
    {
        // 부족한 캐릭터는 랜덤으로 채움
        while (selectedCount < 2)
        {
            selectedChars[selectedCount] = Random.Range(0, charButtons.Length);
            selectedCount++;
        }

        Debug.Log($"최종 선택 캐릭터: {selectedChars[0]}, {selectedChars[1]}");

        // TODO: Photon으로 내 선택 정보 보내기
        // TODO: 두 명 모두 확정되면 전투 씬으로 전환
    }
}
