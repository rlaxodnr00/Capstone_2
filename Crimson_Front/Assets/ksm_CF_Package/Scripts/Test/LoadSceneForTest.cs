using UnityEngine;
using UnityEngine.SceneManagement;

public class LoadSceneForTest : MonoBehaviour
{
    public void LoadBattleScene()
    {
        SceneManager.LoadScene("SeedGetScene");
    }
}
