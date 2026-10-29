using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public enum GameScreen { Preparation, Game, Result }
    public enum GameState
    {
        None, BeforeStart, Wave1, TurningToWave2, Wave2,
        TurningToWave3, Wave3, TurningToWave4, Wave4,
        ReturningToResult, CameraDescending, Result
    }

    [Header("画面")]
    [SerializeField] private GameObject preparationScreen;
    [SerializeField] private GameObject gameScreen;
    [SerializeField] private GameObject resultScreen;

    [Header("Shuttle通信")]
    [SerializeField] private ShuttleSessionController shuttleSessionController;
    [Tooltip("Spaceキーによるデバッグ開始を許可します。")]
    [SerializeField] private bool allowKeyboardStart = true;

    [Header("WAVE時間")]
    [SerializeField, Min(0.01f)] private float routeSpeedMultiplier = 1.2f;
    [SerializeField] private float wave1Duration = 60f;
    [SerializeField] private float wave2Duration = 120f;
    [SerializeField] private float wave3Duration = 90f;
    [SerializeField] private float wave4Duration = 30f;

    [Header("WAVE間の右旋回")]
    [SerializeField, Min(0.01f)] private float turnRadius = 1600f;
    [SerializeField, Min(0f)] private float turnAccelerationAmount = 100f;
    [SerializeField, Min(0.0001f)] private float minimumTurnSpeed = 0.01f;

    [Header("開始時の上昇")]
    [SerializeField, Min(0.01f)] private float ascentDuration = 3f;

    [Header("BGM")]
    [SerializeField] private AudioClip preparationBackgroundMusic;
    [SerializeField] private AudioClip gameBackgroundMusic;
    [SerializeField] private AudioClip resultBackgroundMusic;
    [SerializeField] private AudioSource backgroundMusicSource;
    [SerializeField, Range(0f, 1f)] private float backgroundMusicVolume = 1f;
    [SerializeField] private bool loopPreparationBackgroundMusic = true;
    [SerializeField] private bool loopGameBackgroundMusic = true;
    [SerializeField] private bool loopResultBackgroundMusic = true;

    [Header("終了時の下降")]
    [SerializeField] private float resultY = -10f;
    [SerializeField, Min(0.01f)] private float returnDuration = 8f;

    [Header("カメラ")]
    [SerializeField] private Transform cameraParent;
    [SerializeField] private Transform cameraA;
    [SerializeField] private Transform cameraB;
    [SerializeField] private Transform cameraC;
    [SerializeField] private float cameraLocalHeight;

    [Header("3画面同時出力")]
    [Tooltip("起動時にDisplay 2以降を有効化します。")]
    [SerializeField] private bool activateAdditionalDisplays = true;

    [Tooltip("AudioListenerを有効にするカメラ。通常は中央のCamera Bを指定します。")]
    [SerializeField] private Transform audioListenerCamera;

    [Header("ゲーム中表示")]
    [SerializeField] private TMP_Text[] remainingTimeTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] scoreTexts = new TMP_Text[3];

    [Header("リザルト表示：A、B、Cの順")]
    [SerializeField] private TMP_Text[] resultNameTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] resultScoreTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] resultRankTexts = new TMP_Text[3];
    [SerializeField] private string[] playerNames = { "プレイヤーA", "プレイヤーB", "プレイヤーC" };

    [Header("現在の状態")]
    [SerializeField] private GameScreen currentScreen;
    [SerializeField] private GameState currentState;
    [SerializeField] private float totalRemainingTime;
    [SerializeField] private float waveRemainingTime;
    [SerializeField] private int[] scores = new int[3];
    [SerializeField] private bool sessionEndSent;

    public GameState CurrentState => currentState;
    public bool CanShoot => IsWave(currentState) || IsTurning(currentState);
    public float TotalRemainingTime => totalRemainingTime;
    public Transform CameraParent => cameraParent;
    public Vector3 RouteOrigin => routeOrigin;
    public float TurnRadius => turnRadius;
    public bool IsPlaying => currentScreen == GameScreen.Game;
    public float RemainingPlaySeconds => totalRemainingTime / Mathf.Max(0.01f, routeSpeedMultiplier);

    private float TotalDuration => wave1Duration + wave2Duration + wave3Duration + wave4Duration;
    private Vector3 routeOrigin;
    private float gameplayY;
    private Quaternion initialRotation;
    private Coroutine movementCoroutine;

    private void Awake()
    {
        if (cameraParent == null)
        {
            Debug.LogError("Camera Parentを設定してください。", this);
            enabled = false;
            return;
        }

        if (shuttleSessionController == null)
            shuttleSessionController = FindFirstObjectByType<ShuttleSessionController>();

        routeOrigin = cameraParent.position;
        gameplayY = routeOrigin.y;
        initialRotation = cameraParent.rotation;
        SetupBackgroundMusicSource();
        ApplyCameraLocalTransforms();
        ConfigureThreeDisplays();
        ConfigureAudioListeners();
        CreatePlayHuds();
    }

    private void CreatePlayHuds()
    {
        Transform[] cameraRoots = { cameraA, cameraB, cameraC };
        for (int i = 0; i < cameraRoots.Length; i++)
        {
            Camera camera = cameraRoots[i] != null ? cameraRoots[i].GetComponentInChildren<Camera>(true) : null;
            if (camera == null) continue;
            GameObject hud = new GameObject($"Main Play HUD {i + 1}", typeof(RectTransform));
            hud.transform.SetParent(transform, false);
            hud.AddComponent<MainPlayHud>().Initialize(this, i, camera.targetDisplay);
        }
    }

    private void OnValidate()
    {
        backgroundMusicVolume = Mathf.Clamp01(backgroundMusicVolume);
        returnDuration = Mathf.Max(0.01f, returnDuration);
    }

    private void Start() => ShowPreparation();

    private void Update()
    {
        CheckReset();
        if (currentScreen == GameScreen.Preparation) CheckStart();
        else if (currentScreen == GameScreen.Game) UpdateGame();
    }

    private void ConfigureThreeDisplays()
    {
        SetCameraOutput(cameraA, 0);
        SetCameraOutput(cameraB, 1);
        SetCameraOutput(cameraC, 2);

        if (!activateAdditionalDisplays)
            return;

        for (int i = 1; i < Display.displays.Length && i < 3; i++)
            Display.displays[i].Activate();

        if (Display.displays.Length < 3)
        {
            Debug.LogWarning(
                $"3画面出力には3台のディスプレイが必要です。現在の認識数: {Display.displays.Length}",
                this);
        }
        else
        {
            Debug.Log("Display 1、Display 2、Display 3を有効化しました。", this);
        }
    }

    private static void SetCameraOutput(Transform root, int targetDisplay)
    {
        if (root == null)
            return;

        foreach (Camera target in root.GetComponentsInChildren<Camera>(true))
        {
            target.targetDisplay = targetDisplay;
            target.enabled = true;
        }
    }

    private void ConfigureAudioListeners()
    {
        if (audioListenerCamera == null)
            audioListenerCamera = cameraB;

        SetAudioListenersEnabled(cameraA, cameraA == audioListenerCamera);
        SetAudioListenersEnabled(cameraB, cameraB == audioListenerCamera);
        SetAudioListenersEnabled(cameraC, cameraC == audioListenerCamera);
    }

    private static void SetAudioListenersEnabled(Transform root, bool value)
    {
        if (root == null)
            return;

        foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
            listener.enabled = value;
    }

    private void CheckStart()
    {
        if (!allowKeyboardStart || Keyboard.current == null ||
            !Keyboard.current.spaceKey.wasPressedThisFrame) return;
        StartPreparedSession();
    }

    public bool StartPreparedSession()
    {
        if (currentScreen != GameScreen.Preparation || currentState != GameState.None)
            return false;

        sessionEndSent = false;
        EnsureScoreArray();
        System.Array.Clear(scores, 0, scores.Length);
        currentState = GameState.BeforeStart;
        totalRemainingTime = TotalDuration;
        waveRemainingTime = 0f;
        ChangeScreen(GameScreen.Game);
        UpdateTimerText();
        UpdateScoreText();
        StopMovement();
        movementCoroutine = StartCoroutine(AscendToGameplayHeight());
        return true;
    }

    private IEnumerator AscendToGameplayHeight()
    {
        Vector3 start = cameraParent.position;
        Vector3 end = new Vector3(routeOrigin.x, gameplayY, routeOrigin.z);
        float elapsed = 0f;
        while (elapsed < ascentDuration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / ascentDuration);
            float d = p - Mathf.Sin(2f * Mathf.PI * p) / (2f * Mathf.PI);
            cameraParent.position = Vector3.LerpUnclamped(start, end, d);
            yield return null;
        }
        cameraParent.position = end;
        movementCoroutine = null;
        CompleteStartPerformance();
    }

    private void CheckReset()
    {
        if (Keyboard.current == null) return;
        bool shift = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
        if (shift && Keyboard.current.escapeKey.wasPressedThisFrame) ResetGame();
    }

    private void UpdateGame()
    {
        if (!IsWave(currentState)) return;
        float routeDeltaTime = Time.deltaTime * routeSpeedMultiplier;
        totalRemainingTime = Mathf.Max(0f, totalRemainingTime - routeDeltaTime);
        waveRemainingTime = Mathf.Max(0f, waveRemainingTime - routeDeltaTime);
        float duration = GetWaveDuration(currentState);
        SetWaveProgress(currentState, duration <= 0f ? 1f : 1f - waveRemainingTime / duration);
        UpdateTimerText();
        if (waveRemainingTime <= 0f) FinishCurrentWave();
    }

    private void StartWave(GameState state)
    {
        currentState = state;
        waveRemainingTime = GetWaveDuration(state);
        SetWaveProgress(state, 0f);
    }

    private float GetWaveDuration(GameState state)
    {
        switch (state)
        {
            case GameState.Wave1: return wave1Duration;
            case GameState.Wave2: return wave2Duration;
            case GameState.Wave3: return wave3Duration;
            case GameState.Wave4: return wave4Duration;
            default: return 0f;
        }
    }

    private float GetWaveMoveSpeed(GameState state)
    {
        float duration = GetWaveDuration(state);
        if (duration <= 0f) return 0f;
        return state == GameState.Wave1 || state == GameState.Wave3 ? 50f / duration : 30f / duration;
    }

    private void SetWaveProgress(GameState wave, float progress)
    {
        progress = Mathf.Clamp01(progress);
        float r = turnRadius;
        switch (wave)
        {
            case GameState.Wave1: SetParentPose(Vector2.Lerp(Vector2.zero, new Vector2(0f, 50f), progress), 0f); break;
            case GameState.Wave2: SetParentPose(Vector2.Lerp(new Vector2(r, 50f + r), new Vector2(r + 30f, 50f + r), progress), 90f); break;
            case GameState.Wave3: SetParentPose(Vector2.Lerp(new Vector2(2f * r + 30f, 50f), new Vector2(2f * r + 30f, 0f), progress), 180f); break;
            case GameState.Wave4: SetParentPose(Vector2.Lerp(new Vector2(r + 30f, -r), new Vector2(r, -r), progress), 270f); break;
        }
    }

    private void FinishCurrentWave()
    {
        GameState finished = currentState;
        SetWaveProgress(finished, 1f);
        float r = turnRadius;
        switch (finished)
        {
            case GameState.Wave1:
                currentState = GameState.TurningToWave2;
                StartArc(new Vector2(r, 50f), 180f, 90f, GetWaveMoveSpeed(GameState.Wave1), GetWaveMoveSpeed(GameState.Wave2), () => StartWave(GameState.Wave2)); break;
            case GameState.Wave2:
                currentState = GameState.TurningToWave3;
                StartArc(new Vector2(r + 30f, 50f), 90f, 0f, GetWaveMoveSpeed(GameState.Wave2), GetWaveMoveSpeed(GameState.Wave3), () => StartWave(GameState.Wave3)); break;
            case GameState.Wave3:
                currentState = GameState.TurningToWave4;
                StartArc(new Vector2(r + 30f, 0f), 0f, -90f, GetWaveMoveSpeed(GameState.Wave3), GetWaveMoveSpeed(GameState.Wave4), () => StartWave(GameState.Wave4)); break;
            case GameState.Wave4:
                currentState = GameState.ReturningToResult;
                totalRemainingTime = 0f;
                UpdateTimerText();
                StopMovement();
                movementCoroutine = StartCoroutine(MoveReturnArcWithDescent(new Vector2(r, 0f), -90f, -180f)); break;
        }
    }

    private void StartArc(Vector2 center, float startAngle, float endAngle, float startSpeed, float endSpeed, System.Action onComplete)
    {
        StopMovement();
        movementCoroutine = StartCoroutine(MoveAlongArc(center, startAngle, endAngle, startSpeed, endSpeed, onComplete));
    }

    private IEnumerator MoveAlongArc(Vector2 center, float startAngle, float endAngle, float startSpeed, float endSpeed, System.Action onComplete)
    {
        float theta = 0f;
        float totalAngle = Mathf.PI * 0.5f;
        float sign = endAngle < startAngle ? -1f : 1f;
        while (theta < totalAngle)
        {
            theta = Mathf.Min(totalAngle, theta + CalculateTurnSpeed(theta, startSpeed, endSpeed) / turnRadius * Time.deltaTime);
            SetArcPose(center, startAngle + sign * theta * Mathf.Rad2Deg, gameplayY);
            yield return null;
        }
        SetArcPose(center, endAngle, gameplayY);
        movementCoroutine = null;
        onComplete?.Invoke();
    }

    private IEnumerator MoveReturnArcWithDescent(Vector2 center, float startAngle, float endAngle)
    {
        float startY = cameraParent.position.y;
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, returnDuration);

        // A shared, bounded timeline avoids crawling at the arc endpoint and
        // waiting there for a separate descent animation to finish.
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float p = Mathf.Clamp01(elapsed / duration);
            float d = p - Mathf.Sin(2f * Mathf.PI * p) / (2f * Mathf.PI);
            SetArcPose(center, Mathf.Lerp(startAngle, endAngle, d), Mathf.Lerp(startY, resultY, d));
            yield return null;
        }
        SetArcPose(center, endAngle, resultY);
        movementCoroutine = null;
        CompleteReturnMovement();
    }

    private void SetArcPose(Vector2 center, float angle, float y)
    {
        float radians = angle * Mathf.Deg2Rad;
        Vector2 position = center + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * turnRadius;
        SetParentPoseWithY(position, 180f - angle, y);
    }

    private float CalculateTurnSpeed(float theta, float startSpeed, float endSpeed)
    {
        float q = Mathf.PI * 0.5f;
        theta = Mathf.Clamp(theta, 0f, q);
        float baseSpeed = ((q - theta) * startSpeed + theta * endSpeed) / q;
        return Mathf.Max(minimumTurnSpeed, baseSpeed + turnAccelerationAmount * Mathf.Sin(2f * theta)) * routeSpeedMultiplier;
    }

    private void CompleteReturnMovement()
    {
        if (currentState == GameState.Result) return;
        currentState = GameState.Result;
        PlayResultBackgroundMusic();
        UpdateResultDisplay();
        ChangeScreen(GameScreen.Result);

        if (!sessionEndSent && shuttleSessionController != null &&
            shuttleSessionController.CurrentSessionId >= 0)
        {
            sessionEndSent = true;
            shuttleSessionController.SendSessionEndCompleted();
        }
    }

    public void CompleteCameraDescent()
    {
        if (currentState != GameState.CameraDescending) return;
        CompleteReturnMovement();
    }

    public void CompleteStartPerformance()
    {
        if (currentState != GameState.BeforeStart) return;
        PlayGameBackgroundMusic();
        StartWave(GameState.Wave1);
    }

    public void CompleteResultBoardSlide()
    {
        if (currentState != GameState.Result) CompleteReturnMovement();
    }

    private void SetupBackgroundMusicSource()
    {
        if (backgroundMusicSource == null)
        {
            backgroundMusicSource = GetComponent<AudioSource>();
            if (backgroundMusicSource == null) backgroundMusicSource = gameObject.AddComponent<AudioSource>();
        }
        backgroundMusicSource.playOnAwake = false;
        backgroundMusicSource.spatialBlend = 0f;
        backgroundMusicSource.volume = backgroundMusicVolume;
    }

    private void PlayPreparationBackgroundMusic() => PlayBackgroundMusic(preparationBackgroundMusic, loopPreparationBackgroundMusic);
    private void PlayGameBackgroundMusic() => PlayBackgroundMusic(gameBackgroundMusic, loopGameBackgroundMusic);
    private void PlayResultBackgroundMusic() => PlayBackgroundMusic(resultBackgroundMusic, loopResultBackgroundMusic);

    private void PlayBackgroundMusic(AudioClip clip, bool loop)
    {
        SetupBackgroundMusicSource();
        if (backgroundMusicSource == null) return;
        backgroundMusicSource.Stop();
        backgroundMusicSource.clip = clip;
        backgroundMusicSource.loop = loop;
        backgroundMusicSource.volume = backgroundMusicVolume;
        backgroundMusicSource.spatialBlend = 0f;
        if (clip != null) backgroundMusicSource.Play();
    }

    private void SetParentPose(Vector2 position, float yaw) => SetParentPoseWithY(position, yaw, gameplayY);

    private void SetParentPoseWithY(Vector2 position, float yaw, float y)
    {
        cameraParent.position = new Vector3(routeOrigin.x + position.x, y, routeOrigin.z + position.y);
        cameraParent.rotation = initialRotation * Quaternion.Euler(0f, yaw, 0f);
    }

    private void ApplyCameraLocalTransforms()
    {
        SetCameraLocalTransform(cameraA, new Vector3(-0.5f, cameraLocalHeight, 0f), -90f);
        SetCameraLocalTransform(cameraB, new Vector3(0f, cameraLocalHeight, 0.5f), 0f);
        SetCameraLocalTransform(cameraC, new Vector3(0.5f, cameraLocalHeight, 0f), 90f);
    }

    private static void SetCameraLocalTransform(Transform target, Vector3 position, float yaw)
    {
        if (target == null) return;
        target.localPosition = position;
        target.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void AddScore(int playerIndex, int amount)
    {
        EnsureScoreArray();
        if (!IsValidPlayerIndex(playerIndex)) return;
        scores[playerIndex] += amount;
        UpdateScoreText();
    }

    public void SetScore(int playerIndex, int value)
    {
        EnsureScoreArray();
        if (!IsValidPlayerIndex(playerIndex)) return;
        scores[playerIndex] = value;
        UpdateScoreText();
    }

    public int GetScore(int playerIndex)
    {
        EnsureScoreArray();
        return IsValidPlayerIndex(playerIndex) ? scores[playerIndex] : 0;
    }

    private void UpdateResultDisplay()
    {
        EnsureScoreArray();
        int[] ranks = CalculateRanks();
        for (int i = 0; i < 3; i++)
        {
            string playerName = playerNames != null && i < playerNames.Length && !string.IsNullOrWhiteSpace(playerNames[i])
                ? playerNames[i] : $"プレイヤー{(char)('A' + i)}";
            if (resultNameTexts != null && i < resultNameTexts.Length && resultNameTexts[i] != null) resultNameTexts[i].text = playerName;
            if (resultScoreTexts != null && i < resultScoreTexts.Length && resultScoreTexts[i] != null) resultScoreTexts[i].text = $"{scores[i]}点";
            if (resultRankTexts != null && i < resultRankTexts.Length && resultRankTexts[i] != null) resultRankTexts[i].text = $"{ranks[i]}位";
        }
    }

    private int[] CalculateRanks()
    {
        int[] ranks = new int[3];
        for (int i = 0; i < 3; i++)
        {
            ranks[i] = 1;
            for (int j = 0; j < 3; j++) if (scores[j] > scores[i]) ranks[i]++;
        }
        return ranks;
    }

    private void ResetGame()
    {
        foreach (Bullet bullet in FindObjectsByType<Bullet>(FindObjectsSortMode.None)) if (bullet != null) Destroy(bullet.gameObject);
        foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) if (enemy != null) Destroy(enemy.gameObject);
        EnsureScoreArray();
        System.Array.Clear(scores, 0, scores.Length);
        sessionEndSent = false;
        ShowPreparation();
    }

    private void ShowPreparation()
    {
        PlayPreparationBackgroundMusic();
        currentState = GameState.None;
        totalRemainingTime = TotalDuration;
        waveRemainingTime = 0f;
        sessionEndSent = false;
        StopMovement();
        cameraParent.position = new Vector3(routeOrigin.x, resultY, routeOrigin.z);
        cameraParent.rotation = initialRotation;
        ApplyCameraLocalTransforms();
        ChangeScreen(GameScreen.Preparation);
        UpdateTimerText();
        UpdateScoreText();
        UpdateResultDisplay();
    }

    private void StopMovement()
    {
        if (movementCoroutine == null) return;
        StopCoroutine(movementCoroutine);
        movementCoroutine = null;
    }

    private void ChangeScreen(GameScreen screen)
    {
        currentScreen = screen;
        SetScreenActiveSafely(preparationScreen, screen == GameScreen.Preparation);
        SetScreenActiveSafely(gameScreen, screen == GameScreen.Game);
        SetScreenActiveSafely(resultScreen, screen == GameScreen.Result);
    }

    private void SetScreenActiveSafely(GameObject obj, bool active)
    {
        if (obj == null) return;
        if (!active && (obj == gameObject || transform.IsChildOf(obj.transform)))
        {
            Debug.LogError("画面UIはGameManagerの親ではない別オブジェクトにしてください。", this);
            return;
        }
        obj.SetActive(active);
    }

    private void UpdateTimerText()
    {
        int seconds = Mathf.CeilToInt(totalRemainingTime);
        string value = $"残り時間 {seconds / 60:00}:{seconds % 60:00}";
        if (remainingTimeTexts != null)
            foreach (TMP_Text text in remainingTimeTexts) if (text != null) text.text = value;
    }

    private void UpdateScoreText()
    {
        if (scoreTexts == null) return;
        for (int i = 0; i < scoreTexts.Length; i++)
            if (scoreTexts[i] != null) scoreTexts[i].text = $"スコア {(scores != null && i < scores.Length ? scores[i] : 0)}";
    }

    private void EnsureScoreArray()
    {
        if (scores == null || scores.Length != 3) scores = new int[3];
    }

    private bool IsValidPlayerIndex(int index) => scores != null && index >= 0 && index < scores.Length;
    private static bool IsWave(GameState state) => state == GameState.Wave1 || state == GameState.Wave2 || state == GameState.Wave3 || state == GameState.Wave4;
    private static bool IsTurning(GameState state) => state == GameState.TurningToWave2 || state == GameState.TurningToWave3 || state == GameState.TurningToWave4 || state == GameState.ReturningToResult;
}
