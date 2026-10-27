using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ImpactSoundPlayer : MonoBehaviour
{
    [Header("衝突音")]
    [Tooltip("生成直後に再生する音")]
    [SerializeField] private AudioClip impactSound;

    [SerializeField, Range(0f, 1f)]
    private float volume = 1f;

    [Header("3D音響")]
    [Tooltip("確認時は一度0にしてください。")]
    [SerializeField, Range(0f, 1f)]
    private float spatialBlend = 0f;

    [SerializeField, Min(0f)]
    private float minimumDistance = 1f;

    [SerializeField, Min(0.01f)]
    private float maximumDistance = 5000f;

    [Header("デバッグ")]
    [SerializeField]
    private bool outputDebugLog = true;

    private AudioSource audioSource;
    private bool isDestroying;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        SetupAudioSource();
    }

    private void Start()
    {
        if (audioSource == null)
        {
            Debug.LogError(
                $"{name}: AudioSourceがありません。",
                this);

            Destroy(gameObject);
            return;
        }

        AudioClip clip = impactSound;

        if (clip == null)
            clip = audioSource.clip;

        if (clip == null)
        {
            Debug.LogError(
                $"{name}: AudioClipが設定されていません。" +
                "Impact SoundまたはAudioSourceのClipを設定してください。",
                this);

            Destroy(gameObject);
            return;
        }

        AudioListener[] listeners =
            FindObjectsByType<AudioListener>(
                FindObjectsSortMode.None);

        int enabledListenerCount = 0;

        foreach (AudioListener listener in listeners)
        {
            if (listener != null &&
                listener.isActiveAndEnabled)
            {
                enabledListenerCount++;
            }
        }

        if (enabledListenerCount == 0)
        {
            Debug.LogError(
                $"{name}: 有効なAudioListenerがありません。",
                this);
        }

        if (AudioListener.pause)
        {
            Debug.LogWarning(
                $"{name}: AudioListener.pauseがtrueです。",
                this);
        }

        if (AudioListener.volume <= 0f)
        {
            Debug.LogWarning(
                $"{name}: AudioListener.volumeが0です。",
                this);
        }

        // AudioSource側のクリップ設定に依存せず、
        // 指定したクリップを明示的に再生する。
        audioSource.PlayOneShot(clip, volume);

        if (outputDebugLog)
        {
            Debug.Log(
                $"{name}: 衝突音を再生しました。\n" +
                $"Clip = {clip.name}\n" +
                $"Clip Length = {clip.length}\n" +
                $"AudioSource Enabled = {audioSource.enabled}\n" +
                $"GameObject Active = {gameObject.activeInHierarchy}\n" +
                $"Mute = {audioSource.mute}\n" +
                $"Volume = {audioSource.volume}\n" +
                $"Spatial Blend = {audioSource.spatialBlend}\n" +
                $"Listener Count = {enabledListenerCount}\n" +
                $"Listener Volume = {AudioListener.volume}\n" +
                $"Listener Pause = {AudioListener.pause}\n" +
                $"Output = {audioSource.outputAudioMixerGroup}\n" +
                $"Position = {transform.position}",
                this);
        }

        StartCoroutine(
            DestroyAfterPlayback(clip));
    }

    private IEnumerator DestroyAfterPlayback(
        AudioClip clip)
    {
        // PlayOneShotがオーディオシステムへ渡されるまで待機する。
        yield return null;

        float pitch = Mathf.Max(
            0.01f,
            Mathf.Abs(audioSource.pitch));

        float remainingTime =
            clip.length / pitch + 0.1f;

        // Time.timeScaleが0でも削除できるよう、
        // unscaledDeltaTimeを使用する。
        while (remainingTime > 0f)
        {
            remainingTime -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (isDestroying)
            yield break;

        isDestroying = true;
        Destroy(gameObject);
    }

    private void SetupAudioSource()
    {
        if (audioSource == null)
            return;

        audioSource.enabled = true;
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.mute = false;
        audioSource.volume = 1f;
        audioSource.pitch = 1f;

        // 一時停止状態でも衝突音を再生可能にする。
        audioSource.ignoreListenerPause = true;

        audioSource.spatialBlend =
            Mathf.Clamp01(spatialBlend);

        audioSource.rolloffMode =
            AudioRolloffMode.Logarithmic;

        audioSource.minDistance =
            Mathf.Max(0f, minimumDistance);

        audioSource.maxDistance = Mathf.Max(
            audioSource.minDistance + 0.01f,
            maximumDistance);
    }

    private void OnValidate()
    {
        volume = Mathf.Clamp01(volume);
        spatialBlend = Mathf.Clamp01(spatialBlend);
        minimumDistance =
            Mathf.Max(0f, minimumDistance);

        maximumDistance = Mathf.Max(
            minimumDistance + 0.01f,
            maximumDistance);

        AudioSource source =
            GetComponent<AudioSource>();

        if (source != null)
        {
            audioSource = source;
            SetupAudioSource();
        }
    }
}