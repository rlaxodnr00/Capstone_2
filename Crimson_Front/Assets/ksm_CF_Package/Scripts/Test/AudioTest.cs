using System.Collections;
using UnityEngine;

public class AudioTest : MonoBehaviour
{
    [Header("Audio Sources")]
    [SerializeField] private AudioSource backgroundMusicSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Audio Clips")]
    [SerializeField] private AudioClip backgroundMusicClip;
    [SerializeField] private AudioClip sfxClip;

    [Header("SFX Rapid Fire")]
    [SerializeField] private bool enableRapidSfxTest = false;
    [SerializeField] private int rapidSfxRepeatCount = 5;
    [SerializeField] private float rapidSfxInterval = 0.1f;

    private Coroutine rapidSfxRoutine;

    private void Awake()
    {
        // Ensure the serialized sources exist so we can play test audio safely.
        if (backgroundMusicSource == null)
        {
            backgroundMusicSource = gameObject.AddComponent<AudioSource>();
            backgroundMusicSource.loop = true;
        }

        if (sfxSource == null)
        {
            sfxSource = gameObject.AddComponent<AudioSource>();
        }
    }

    public void OnButtonClick()
    {
        ToggleBackgroundMusic();
        TestSfxPlayback();
    }

    public void ToggleBGM() => ToggleBackgroundMusic();
    public void TestSFX() => TestSfxPlayback();

    private void ToggleBackgroundMusic()
    {
        if (backgroundMusicClip != null)
        {
            if (!backgroundMusicSource.isPlaying)
            {
                backgroundMusicSource.clip = backgroundMusicClip;
                backgroundMusicSource.loop = true;
                backgroundMusicSource.Play();
            }
            else
            {
                backgroundMusicSource.Stop();
            }
        }
    }

    private void TestSfxPlayback()
    {
        if (sfxClip == null)
        {
            return;
        }

        if (enableRapidSfxTest)
        {
            if (rapidSfxRoutine != null)
            {
                StopCoroutine(rapidSfxRoutine);
            }

            rapidSfxRoutine = StartCoroutine(PlayRapidSfx());
        }
        else
        {
            sfxSource.PlayOneShot(sfxClip);
        }
    }

    private IEnumerator PlayRapidSfx()
    {
        int playCount = Mathf.Max(1, rapidSfxRepeatCount);

        for (int i = 0; i < playCount; i++)
        {
            sfxSource.PlayOneShot(sfxClip);

            if (i < playCount - 1)
            {
                yield return new WaitForSeconds(Mathf.Max(0.01f, rapidSfxInterval));
            }
        }

        rapidSfxRoutine = null;
    }
}
