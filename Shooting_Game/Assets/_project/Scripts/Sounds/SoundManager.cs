using UnityEngine;

public class SoundManager : MonoBehaviour
{
    [Header("Audio Sources")]
    [SerializeField] private AudioSource bgmAudioSource;
    [SerializeField] private AudioSource seAudioSource;

    [Header("Audio Clips")]
    [SerializeField] private AudioClip bgm;
    [SerializeField] private AudioClip shotSE;
    [SerializeField] private AudioClip enemyDestroyedSE;

    private void Awake()
    {
        if (bgmAudioSource != null)
        {
            bgmAudioSource.playOnAwake = false;
            bgmAudioSource.loop = true;
        }

        if (seAudioSource != null)
        {
            seAudioSource.playOnAwake = false;
            seAudioSource.loop = false;
        }
    }

    public void PlayBGM()
    {
        if (bgmAudioSource == null || bgm == null)
        {
            Debug.LogWarning("BGM用のAudioSourceまたはAudioClipが設定されていません。");
            return;
        }

        if (bgmAudioSource.isPlaying)
        {
            return;
        }

        bgmAudioSource.clip = bgm;
        bgmAudioSource.Play();
    }

    public void StopBGM()
    {
        if (bgmAudioSource == null)
        {
            return;
        }

        bgmAudioSource.Stop();
    }

    public void PauseBGM()
    {
        if (bgmAudioSource == null)
        {
            return;
        }

        bgmAudioSource.Pause();
    }

    public void ResumeBGM()
    {
        if (bgmAudioSource == null)
        {
            return;
        }

        bgmAudioSource.UnPause();
    }

    public void PlayShotSE()
    {
        PlaySE(shotSE);
    }

    public void PlayEnemyDestroyedSE()
    {
        PlaySE(enemyDestroyedSE);
    }

    private void PlaySE(AudioClip audioClip)
    {
        if (seAudioSource == null || audioClip == null)
        {
            Debug.LogWarning("SE用のAudioSourceまたはAudioClipが設定されていません。");
            return;
        }

        seAudioSource.PlayOneShot(audioClip);
    }

    public void SetBGMVolume(float volume)
    {
        if (bgmAudioSource == null)
        {
            return;
        }

        bgmAudioSource.volume = Mathf.Clamp01(volume);
    }

    public void SetSEVolume(float volume)
    {
        if (seAudioSource == null)
        {
            return;
        }

        seAudioSource.volume = Mathf.Clamp01(volume);
    }
}