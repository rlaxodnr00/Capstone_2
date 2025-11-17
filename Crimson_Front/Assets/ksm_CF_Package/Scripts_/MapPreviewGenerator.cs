using System.Collections;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UI;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// 절차적 맵 또는 라이브러리에서 선택한 맵을 미리 생성하고 썸네일로 표시합니다.
/// </summary>
public class MapPreviewGenerator : MonoBehaviour
{
    [Header("생성기 설정")]
    [Tooltip("TilemapHillsGenerator를 이용해 미리보기를 만들 때 사용하는 절차적 생성기입니다.")]
    public TilemapHillsGenerator mapGenerator;

    [Tooltip("MapLibrary에서 프리팹을 선택해 미리보기를 만드는 대체 생성기입니다.")]
    public MapSelector mapSelector;

    [Tooltip("생성된 미리보기 오브젝트들을 자식으로 두는 부모 트랜스폼입니다.")]
    public Transform mapParent;

    [Tooltip("캡처된 썸네일을 표시할 UI RawImage 컴포넌트입니다.")]
    public RawImage thumbnailDisplay;

    [Header("썸네일 설정")]
    public Vector2Int thumbnailSize = new Vector2Int(256, 256);
    public float padding = 5f;
    public Color backgroundColor = Color.gray;

    private const string PropMapSeed = "MapSeed";

    private Texture2D currentThumbnail;
    private int currentSeed;
    private Coroutine seedAwaitRoutine;

    private void Start()
    {
        if (mapGenerator != null || mapSelector != null)
        {
            GenerateNewPreview();
        }
        else
        {
            Debug.LogWarning("[MapPreviewGenerator] 사용할 생성기가 없습니다.");
        }
    }

    /// <summary>
    /// 설정된 생성기를 사용해 새로운 미리보기를 만듭니다.
    /// </summary>
    public void GenerateNewPreview()
    {
        if (mapGenerator == null && mapSelector == null)
        {
            Debug.LogWarning("[MapPreviewGenerator] 생성기가 없어서 미리보기를 만들 수 없습니다.");
            return;
        }

        if (mapSelector != null)
        {
            StartCoroutine(GeneratePreviewRoutine(null));
            return;
        }

        if (mapGenerator == null)
        {
            return;
        }

        ResolveSeedAndGenerate();
    }

    private void ResolveSeedAndGenerate()
    {
        if (seedAwaitRoutine != null)
        {
            StopCoroutine(seedAwaitRoutine);
            seedAwaitRoutine = null;
        }

        if (PhotonNetwork.InRoom)
        {
            if (TryGetRoomSeed(out int sharedSeed))
            {
                currentSeed = sharedSeed;
                StartCoroutine(GeneratePreviewRoutine(currentSeed));
                return;
            }

            if (PhotonNetwork.IsMasterClient)
            {
                currentSeed = Random.Range(int.MinValue, int.MaxValue);
                Hashtable props = new Hashtable { { PropMapSeed, currentSeed } };
                PhotonNetwork.CurrentRoom.SetCustomProperties(props);
                StartCoroutine(GeneratePreviewRoutine(currentSeed));
                return;
            }

            seedAwaitRoutine = StartCoroutine(WaitForRoomSeed());
            return;
        }

        currentSeed = Random.Range(int.MinValue, int.MaxValue);
        StartCoroutine(GeneratePreviewRoutine(currentSeed));
    }

    private IEnumerator WaitForRoomSeed()
    {
        while (PhotonNetwork.InRoom)
        {
            if (TryGetRoomSeed(out int sharedSeed))
            {
                currentSeed = sharedSeed;
                seedAwaitRoutine = null;
                StartCoroutine(GeneratePreviewRoutine(currentSeed));
                yield break;
            }

            yield return null;
        }

        seedAwaitRoutine = null;
    }

    private static bool TryGetRoomSeed(out int seed)
    {
        seed = 0;
        if (!PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
        {
            return false;
        }

        if (!PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(PropMapSeed, out var raw) || raw == null)
        {
            return false;
        }

        seed = (int)raw;
        return true;
    }

    private IEnumerator GeneratePreviewRoutine(int? seed)
    {
        if (mapParent != null)
        {
            foreach (Transform child in mapParent)
            {
                Destroy(child.gameObject);
            }
        }

        if (currentThumbnail != null)
        {
            Destroy(currentThumbnail);
            currentThumbnail = null;
        }

        thumbnailDisplay.texture = null;
        thumbnailDisplay.color = new Color(0, 0, 0, 0.5f);

        if (mapSelector != null)
        {
            if (mapParent != null && mapSelector.gridParent != mapParent)
            {
                mapSelector.gridParent = mapParent;
            }

            mapSelector.SelectAndLoad();
        }
        else if (mapGenerator != null)
        {
            int generatorSeed = seed ?? Random.Range(0, int.MaxValue);
            currentSeed = generatorSeed;
            mapGenerator.randomizeSeed = false;
            mapGenerator.seed = generatorSeed;
            mapGenerator.Generate();
        }
        else
        {
            yield break;
        }

        yield return null;

        currentThumbnail = TerrainThumbnailer.Capture(mapParent, thumbnailSize, padding, backgroundColor);

        if (currentThumbnail != null)
        {
            thumbnailDisplay.texture = currentThumbnail;
            thumbnailDisplay.color = Color.white;
        }
        else
        {
            Debug.LogError("[MapPreviewGenerator] 썸네일 캡처에 실패했습니다.");
            thumbnailDisplay.color = Color.red;
        }

        if (mapSelector != null)
        {
            Debug.Log("[MapPreviewGenerator] MapSelector를 통해 미리보기를 생성했습니다.");
        }
        else
        {
            Debug.Log($"[MapPreviewGenerator] 미리보기 생성 완료. 시드: {currentSeed}");
        }
    }
}
