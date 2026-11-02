using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public enum GameScreen { Preparation, Game, Result }
    public enum GameState { None, BeforeStart, Wave1, TurningToWave2, Wave2, TurningToWave3, Wave3, TurningToWave4, Wave4, ReturningToResult, CameraDescending, Result }

    [Header("画面")]
    [SerializeField] private GameObject preparationScreen, gameScreen, resultScreen;
    [Header("Shuttle通信")]
    [SerializeField] private ShuttleSessionController shuttleSessionController;
    [SerializeField] private bool allowKeyboardStart = true;
    [Header("WAVE時間")]
    [SerializeField, Min(0.01f)] private float routeSpeedMultiplier = 1.2f;
    [SerializeField] private float wave1Duration = 60f, wave2Duration = 120f, wave3Duration = 90f, wave4Duration = 30f;
    [Header("WAVE距離")]
    [Tooltip("WAVE1とWAVE3の直線距離")]
    [SerializeField, Min(0.01f)] private float wave1And3Distance = 50f;
    [Tooltip("WAVE2とWAVE4の直線距離")]
    [SerializeField, Min(0.01f)] private float wave2And4Distance = 30f;
    [Header("WAVE間の右旋回")]
    [SerializeField, Min(0.01f)] private float turnRadius = 1600f;
    [SerializeField, Min(0f)] private float turnAccelerationAmount = 100f;
    [SerializeField, Min(0.0001f)] private float minimumTurnSpeed = 0.01f;
    [Tooltip("最後のボーナスステージ(結果画面へ戻る旋回)の終わりの速度。")]
    [SerializeField, Min(0.01f)] private float returnArcEndSpeed = 5f;
    [Header("開始時の上昇")]
    [SerializeField, Min(0.01f)] private float ascentDuration = 3f;
    [Header("BGM")]
    [SerializeField] private AudioClip preparationBackgroundMusic, gameBackgroundMusic, resultBackgroundMusic;
    [SerializeField] private AudioSource backgroundMusicSource;
    [SerializeField, Range(0f, 1f)] private float backgroundMusicVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float earthStationBackgroundMusicVolume = 0.25f;
    [SerializeField] private bool loopPreparationBackgroundMusic = true, loopGameBackgroundMusic = true, loopResultBackgroundMusic = true;
    [Header("基地から出る音(session_prepare待機中~上昇完了まで)")]
    [SerializeField] private AudioClip earthStationLoopSound;
    [SerializeField] private AudioSource earthStationLoopSource;
    [SerializeField, Range(0f, 1f)] private float earthStationLoopVolume = 0.5f;
    [SerializeField, Range(0f, 1f)] private float earthStationLoopStopProgress = 0.3f;
    [SerializeField] private AudioClip ascentMilestoneSound;
    [SerializeField] private AudioSource ascentMilestoneSource;
    [SerializeField, Range(0f, 1f)] private float ascentMilestoneProgress = 0.2f;
    [SerializeField] private AudioClip decelerationTurnSound;
    [SerializeField] private AudioSource decelerationTurnSource;
    [SerializeField, Range(0f, 6f)] private float decelerationTurnVolume = 4f;
    [SerializeField] private AudioClip sessionEndSound;
    [SerializeField] private AudioSource sessionEndSource;
    [SerializeField, Range(0f, 6f)] private float sessionEndVolume = 4f;
    [Header("終了時の下降")]
    [SerializeField] private float resultY = -10f;
    [SerializeField, Min(0.01f)] private float returnDuration = 8f;
    [SerializeField] private bool syncDescentWithMusic = true;
    [SerializeField, Min(0.01f)] private float minimumDescentDuration = 3f;
    [Header("カメラ")]
    [SerializeField] private Transform cameraParent, cameraA, cameraB, cameraC;
    [SerializeField] private float cameraLocalHeight;
    [Header("上昇演出の背景画像")]
    [SerializeField] private Sprite ascentFrontSprite, ascentSideSprite;
    [Header("3画面同時出力")]
    [SerializeField] private bool activateAdditionalDisplays = true;
    [SerializeField] private Transform audioListenerCamera;
    [Header("ゲーム中表示")]
    [SerializeField] private TMP_Text[] remainingTimeTexts = new TMP_Text[3], scoreTexts = new TMP_Text[3];
    [Header("リザルト表示")]
    [SerializeField] private TMP_Text[] resultNameTexts = new TMP_Text[3], resultScoreTexts = new TMP_Text[3], resultRankTexts = new TMP_Text[3];
    [SerializeField] private string[] playerNames = { "プレイヤーA", "プレイヤーB", "プレイヤーC" };
    [Header("現在の状態")]
    [SerializeField] private GameScreen currentScreen;
    [SerializeField] private GameState currentState;
    [SerializeField] private float totalRemainingTime, waveRemainingTime;
    [SerializeField] private int[] scores = new int[3];
    [SerializeField] private bool sessionEndSent;
    private bool keyboardStartPending;

    public GameState CurrentState => currentState;
    public bool ShowAscentBackdrop => currentScreen == GameScreen.Preparation || currentState == GameState.BeforeStart || currentState == GameState.ReturningToResult || currentState == GameState.CameraDescending || currentScreen == GameScreen.Result;
    public float AscentProgress => Mathf.InverseLerp(resultY, gameplayY, cameraParent.position.y);
    public bool CanShoot => IsWave(currentState) || IsTurning(currentState);
    public float TotalRemainingTime => totalRemainingTime;
    public Transform CameraParent => cameraParent;
    public Vector3 RouteOrigin => routeOrigin;
    public float TurnRadius => turnRadius;
    public float Wave1And3Distance => wave1And3Distance;
    public float Wave2And4Distance => wave2And4Distance;
    public bool IsPlaying => currentScreen == GameScreen.Game;
    public float RemainingPlaySeconds => totalRemainingTime / Mathf.Max(.01f, routeSpeedMultiplier);

    // BossがWAVE4の相対位置からWAVE1開始位置を逆算するための公開値。
    public Quaternion RouteInitialRotation => initialRotation;
    public float RouteSpeedMultiplier => Mathf.Max(0.01f, routeSpeedMultiplier);
    public float Wave1Duration => wave1Duration;
    public float Wave2Duration => wave2Duration;
    public float Wave3Duration => wave3Duration;
    public float Wave4Duration => wave4Duration;
    public float TurnAccelerationAmount => turnAccelerationAmount;
    public float MinimumTurnSpeed => minimumTurnSpeed;

    private float TotalDuration => wave1Duration + wave2Duration + wave3Duration + wave4Duration;
    private Vector3 routeOrigin;
    private float gameplayY;
    private Quaternion initialRotation;
    private Coroutine movementCoroutine;
    private Coroutine postshowResetCoroutine;

    private void Awake()
    {
        if (cameraParent == null) { Debug.LogError("Camera Parentを設定してください。", this); enabled = false; return; }
        if (shuttleSessionController == null) shuttleSessionController = FindFirstObjectByType<ShuttleSessionController>();
        routeOrigin = cameraParent.position;
        gameplayY = routeOrigin.y;
        initialRotation = cameraParent.rotation;
        SetupBackgroundMusicSource();
        ApplyCameraLocalTransforms();
        ConfigureThreeDisplays();
        ConfigureAudioListeners();
        CreatePlayHuds();
        CreateAscentBackdrops();
    }

    private void Start() => ShowPreparation();
    private void Update() { CheckReset(); if (currentScreen == GameScreen.Preparation) CheckStart(); else if (currentScreen == GameScreen.Game) UpdateGame(); }

    private void CreatePlayHuds()
    {
        Transform[] roots = { cameraA, cameraB, cameraC };
        for (int i = 0; i < 3; i++)
        {
            Camera c = roots[i] != null ? roots[i].GetComponentInChildren<Camera>(true) : null;
            if (c == null) continue;
            GameObject h = new GameObject($"Main Play HUD {i + 1}", typeof(RectTransform));
            h.transform.SetParent(transform, false);
            h.AddComponent<MainPlayHud>().Initialize(this, i, c.targetDisplay);
        }
    }

    private void CreateAscentBackdrops()
    {
        Transform[] roots = { cameraA, cameraB, cameraC };
        Sprite[] sprites = { ascentSideSprite, ascentFrontSprite, ascentSideSprite };
        for (int i = 0; i < 3; i++)
        {
            Camera c = roots[i] != null ? roots[i].GetComponentInChildren<Camera>(true) : null;
            if (c == null || sprites[i] == null) continue;
            GameObject h = new GameObject($"Ascent Backdrop {i + 1}", typeof(RectTransform));
            h.transform.SetParent(transform, false);
            h.AddComponent<AscentBackdrop>().Initialize(this, sprites[i], c.targetDisplay);
        }
    }

    [Serializable]
    private class DisplaySettings { public int leftDisplay = 0; public int centerDisplay = 1; public int rightDisplay = 2; }

    private void ConfigureThreeDisplays()
    {
        DisplaySettings s = LoadDisplaySettings();
        SetCameraOutput(cameraA, s.leftDisplay); SetCameraOutput(cameraB, s.centerDisplay); SetCameraOutput(cameraC, s.rightDisplay);
        HideMainWindowIfUnused(s);
        if (!activateAdditionalDisplays) return;
        ActivateDisplay(s.leftDisplay); ActivateDisplay(s.centerDisplay); ActivateDisplay(s.rightDisplay);
    }

    private static void ActivateDisplay(int index) { if (index <= 0 || index >= Display.displays.Length) return; Display.displays[index].Activate(); }
#if UNITY_STANDALONE_WIN
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    private const int SW_SHOWMINIMIZED = 2;
#endif
    private static void HideMainWindowIfUnused(DisplaySettings s)
    {
        if (s.leftDisplay == 0 || s.centerDisplay == 0 || s.rightDisplay == 0) return;
#if UNITY_STANDALONE_WIN
        Application.runInBackground = true;
        ShowWindow(GetActiveWindow(), SW_SHOWMINIMIZED);
#endif
    }

    private static DisplaySettings LoadDisplaySettings()
    {
        try
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "settings.json");
            if (System.IO.File.Exists(path)) return JsonUtility.FromJson<DisplaySettings>(System.IO.File.ReadAllText(path));
            DisplaySettings defaults = new DisplaySettings();
            System.IO.File.WriteAllText(path, JsonUtility.ToJson(defaults, true));
            return defaults;
        }
        catch (Exception e) { Debug.LogWarning($"settings.jsonの読み込みに失敗しました。既定の画面配置(0,1,2)を使用します: {e.Message}"); }
        return new DisplaySettings();
    }

    private static void SetCameraOutput(Transform root, int display) { if (root == null) return; foreach (Camera c in root.GetComponentsInChildren<Camera>(true)) { c.targetDisplay = display; c.enabled = true; } }
    private void ConfigureAudioListeners() { if (audioListenerCamera == null) audioListenerCamera = cameraB; SetListeners(cameraA, cameraA == audioListenerCamera); SetListeners(cameraB, cameraB == audioListenerCamera); SetListeners(cameraC, cameraC == audioListenerCamera); }
    private static void SetListeners(Transform root, bool value) { if (root == null) return; foreach (AudioListener a in root.GetComponentsInChildren<AudioListener>(true)) a.enabled = value; }

    private void CheckStart()
    {
        if (!allowKeyboardStart || keyboardStartPending || Keyboard.current == null || !Keyboard.current.spaceKey.wasPressedThisFrame) return;
        keyboardStartPending = true;
        if (shuttleSessionController != null)
            shuttleSessionController.PlayPreshowThen(() => { keyboardStartPending = false; StartPreparedSession(); });
        else { keyboardStartPending = false; StartPreparedSession(); }
    }

    // 準備画面で待機中(ポストショー後のリセットが済んでいる)の場合だけ、次のセッションを開始できる。
    public bool CanStartPreparedSession => currentScreen == GameScreen.Preparation && currentState == GameState.None;

    public bool StartPreparedSession()
    {
        if (!CanStartPreparedSession) return false;
        sessionEndSent = false;
        EnsureScoreArray(); Array.Clear(scores, 0, scores.Length);
        currentState = GameState.BeforeStart;
        totalRemainingTime = TotalDuration;
        waveRemainingTime = 0;
        ChangeScreen(GameScreen.Game); UpdateTimerText(); UpdateScoreText(); StopMovement();
        foreach (EnemySpawner spawner in FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.ReleaseFrozenEnemies();
        movementCoroutine = StartCoroutine(Ascend());
        return true;
    }

    private IEnumerator Ascend()
    {
        Vector3 s = cameraParent.position, e = new Vector3(routeOrigin.x, gameplayY, routeOrigin.z);
        bool stopped = false, played = false;
        for (float t = 0; t < ascentDuration;)
        {
            t += Time.deltaTime; float p = Mathf.Clamp01(t / ascentDuration), d = p - Mathf.Sin(2 * Mathf.PI * p) / (2 * Mathf.PI);
            cameraParent.position = Vector3.LerpUnclamped(s, e, d);
            if (!stopped && p >= earthStationLoopStopProgress) { StopEarthStationLoop(); stopped = true; }
            if (!played && p >= ascentMilestoneProgress) { PlayAscentMilestoneSound(); played = true; }
            yield return null;
        }
        cameraParent.position = e; movementCoroutine = null; if (!stopped) StopEarthStationLoop(); CompleteStartPerformance();
    }

    private void UpdateGame()
    {
        if (!IsWave(currentState)) return;
        float dt = Time.deltaTime * routeSpeedMultiplier;
        totalRemainingTime = Mathf.Max(0, totalRemainingTime - dt);
        waveRemainingTime = Mathf.Max(0, waveRemainingTime - dt);
        float d = GetWaveDuration(currentState);
        SetWaveProgress(currentState, d <= 0 ? 1 : 1 - waveRemainingTime / d);
        UpdateTimerText();
        if (waveRemainingTime <= 0) FinishCurrentWave();
    }

    private void StartWave(GameState s) { currentState = s; waveRemainingTime = GetWaveDuration(s); SetWaveProgress(s, 0); }
    private float GetWaveDuration(GameState s) { switch (s) { case GameState.Wave1: return wave1Duration; case GameState.Wave2: return wave2Duration; case GameState.Wave3: return wave3Duration; case GameState.Wave4: return wave4Duration; default: return 0; } }
    private float GetWaveMoveSpeed(GameState s) { float d = GetWaveDuration(s); if (d <= 0) return 0; float length = (s == GameState.Wave1 || s == GameState.Wave3) ? wave1And3Distance : wave2And4Distance; return length / d; }

    private void SetWaveProgress(GameState w, float p)
    {
        p = Mathf.Clamp01(p); float r = turnRadius, a = wave1And3Distance, b = wave2And4Distance;
        switch (w)
        {
            case GameState.Wave1: SetParentPose(Vector2.Lerp(Vector2.zero, new Vector2(0, a), p), 0); break;
            case GameState.Wave2: SetParentPose(Vector2.Lerp(new Vector2(r, a + r), new Vector2(r + b, a + r), p), 90); break;
            case GameState.Wave3: SetParentPose(Vector2.Lerp(new Vector2(2 * r + b, a), new Vector2(2 * r + b, 0), p), 180); break;
            case GameState.Wave4: SetParentPose(Vector2.Lerp(new Vector2(r + b, -r), new Vector2(r, -r), p), 270); break;
        }
    }

    private void FinishCurrentWave()
    {
        GameState f = currentState; SetWaveProgress(f, 1); float r = turnRadius, a = wave1And3Distance, b = wave2And4Distance;
        switch (f)
        {
            case GameState.Wave1: currentState = GameState.TurningToWave2; StartArc(new Vector2(r, a), 180, 90, GetWaveMoveSpeed(f), GetWaveMoveSpeed(GameState.Wave2), () => StartWave(GameState.Wave2)); break;
            case GameState.Wave2: currentState = GameState.TurningToWave3; StartArc(new Vector2(r + b, a), 90, 0, GetWaveMoveSpeed(f), GetWaveMoveSpeed(GameState.Wave3), () => StartWave(GameState.Wave3)); break;
            case GameState.Wave3: currentState = GameState.TurningToWave4; StartArc(new Vector2(r + b, 0), 0, -90, GetWaveMoveSpeed(f), GetWaveMoveSpeed(GameState.Wave4), () => StartWave(GameState.Wave4)); break;
            case GameState.Wave4: currentState = GameState.ReturningToResult; totalRemainingTime = 0; UpdateTimerText(); PlayDecelerationTurnSound(); StartArc(new Vector2(r, 0), -90, -180, GetWaveMoveSpeed(f), returnArcEndSpeed, Descend); break;
        }
    }

    private void StartArc(Vector2 c, float sa, float ea, float ss, float es, Action done) { StopMovement(); movementCoroutine = StartCoroutine(MoveArc(c, sa, ea, ss, es, done)); }
    private IEnumerator MoveArc(Vector2 c, float sa, float ea, float ss, float es, Action done)
    {
        float t = 0, q = Mathf.PI * .5f, sign = ea < sa ? -1 : 1;
        while (t < q) { t = Mathf.Min(q, t + CalculateTurnSpeed(t, ss, es) / turnRadius * Time.deltaTime); SetArcPose(c, sa + sign * t * Mathf.Rad2Deg, gameplayY); yield return null; }
        SetArcPose(c, ea, gameplayY); movementCoroutine = null; done?.Invoke();
    }

    private void Descend() { currentState = GameState.CameraDescending; movementCoroutine = StartCoroutine(DescendRoutine()); }
    private float GetDescentDuration() { if (!syncDescentWithMusic || backgroundMusicSource == null || !backgroundMusicSource.isPlaying || backgroundMusicSource.loop || backgroundMusicSource.clip != gameBackgroundMusic || gameBackgroundMusic == null) return returnDuration; float remaining = (gameBackgroundMusic.length - backgroundMusicSource.time) / Mathf.Max(.01f, Mathf.Abs(backgroundMusicSource.pitch)); return Mathf.Max(minimumDescentDuration, remaining); }
    private IEnumerator DescendRoutine() { Vector3 s = cameraParent.position, e = new Vector3(routeOrigin.x, resultY, routeOrigin.z); float duration = GetDescentDuration(); for (float t = 0; t < duration;) { t += Time.deltaTime; float p = Mathf.Clamp01(t / duration), d = p - Mathf.Sin(2 * Mathf.PI * p) / (2 * Mathf.PI); cameraParent.position = Vector3.LerpUnclamped(s, e, d); yield return null; } cameraParent.position = e; movementCoroutine = null; CompleteReturnMovement(); }
    private float CalculateTurnSpeed(float t, float s, float e) { float q = Mathf.PI * .5f; t = Mathf.Clamp(t, 0, q); return Mathf.Max(minimumTurnSpeed, ((q - t) * s + t * e) / q + turnAccelerationAmount * Mathf.Sin(2 * t)) * routeSpeedMultiplier; }
    private void SetArcPose(Vector2 c, float angle, float y) { float z = angle * Mathf.Deg2Rad; Vector2 p = c + new Vector2(Mathf.Cos(z), Mathf.Sin(z)) * turnRadius; SetParentPoseWithY(p, 180 - angle, y); }
    private void SetParentPose(Vector2 p, float yaw) => SetParentPoseWithY(p, yaw, gameplayY);
    private void SetParentPoseWithY(Vector2 p, float yaw, float y) { cameraParent.position = new Vector3(routeOrigin.x + p.x, y, routeOrigin.z + p.y); cameraParent.rotation = initialRotation * Quaternion.Euler(0, yaw, 0); }

    public void CompleteStartPerformance() { if (currentState != GameState.BeforeStart) return; PlayBackgroundMusic(gameBackgroundMusic, loopGameBackgroundMusic, backgroundMusicVolume); StartWave(GameState.Wave1); }
    private void CompleteReturnMovement() { if (currentState == GameState.Result) return; currentState = GameState.Result; PlaySessionEndSound(); PlayBackgroundMusic(resultBackgroundMusic, loopResultBackgroundMusic, earthStationBackgroundMusicVolume); UpdateResultDisplay(); ChangeScreen(GameScreen.Result); if (!sessionEndSent && shuttleSessionController != null && shuttleSessionController.CurrentSessionId >= 0) { sessionEndSent = true; shuttleSessionController.SendSessionEndCompleted(); } StopPostshowReset(); postshowResetCoroutine = StartCoroutine(ResetAfterPostshow()); }

    // ポストショー終了後はプレイヤーがゲームエリアから退出するため、重いリセット(敵の破棄と再生成)をここでまとめて行う。
    private IEnumerator ResetAfterPostshow()
    {
        if (sessionEndSound != null) yield return new WaitForSeconds(sessionEndSound.length);
        postshowResetCoroutine = null;
        ResetGame();
        foreach (EnemySpawner spawner in FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.RespawnAllEnemies();
    }

    private void StopPostshowReset() { if (postshowResetCoroutine != null) { StopCoroutine(postshowResetCoroutine); postshowResetCoroutine = null; } }
    public void CompleteCameraDescent() { if (currentState == GameState.CameraDescending) CompleteReturnMovement(); }
    public void CompleteResultBoardSlide() { if (currentState != GameState.Result) CompleteReturnMovement(); }

    private void SetupBackgroundMusicSource() { if (backgroundMusicSource == null) { backgroundMusicSource = GetComponent<AudioSource>(); if (backgroundMusicSource == null) backgroundMusicSource = gameObject.AddComponent<AudioSource>(); } backgroundMusicSource.playOnAwake = false; backgroundMusicSource.spatialBlend = 0; }
    private void PlayBackgroundMusic(AudioClip c, bool loop, float volume) { SetupBackgroundMusicSource(); backgroundMusicSource.Stop(); backgroundMusicSource.clip = c; backgroundMusicSource.loop = loop; backgroundMusicSource.volume = volume; if (c != null) backgroundMusicSource.Play(); }
    private void SetupEarthStationLoopSource() { if (earthStationLoopSource == null) earthStationLoopSource = gameObject.AddComponent<AudioSource>(); earthStationLoopSource.playOnAwake = false; earthStationLoopSource.loop = true; earthStationLoopSource.spatialBlend = 0; earthStationLoopSource.volume = earthStationLoopVolume; }
    private void PlayEarthStationLoop() { if (earthStationLoopSound == null) return; SetupEarthStationLoopSource(); earthStationLoopSource.clip = earthStationLoopSound; earthStationLoopSource.Play(); }
    private void StopEarthStationLoop() { if (earthStationLoopSource != null) earthStationLoopSource.Stop(); }
    private void SetupAscentMilestoneSource() { if (ascentMilestoneSource == null) ascentMilestoneSource = gameObject.AddComponent<AudioSource>(); ascentMilestoneSource.playOnAwake = false; ascentMilestoneSource.spatialBlend = 0; }
    private void PlayAscentMilestoneSound() { if (ascentMilestoneSound == null) return; SetupAscentMilestoneSource(); ascentMilestoneSource.PlayOneShot(ascentMilestoneSound); }
    private void SetupDecelerationTurnSource() { if (decelerationTurnSource == null) decelerationTurnSource = gameObject.AddComponent<AudioSource>(); decelerationTurnSource.playOnAwake = false; decelerationTurnSource.spatialBlend = 0; decelerationTurnSource.volume = decelerationTurnVolume; }
    private void PlayDecelerationTurnSound() { if (decelerationTurnSound == null) return; SetupDecelerationTurnSource(); decelerationTurnSource.PlayOneShot(decelerationTurnSound); }
    private void SetupSessionEndSource() { if (sessionEndSource == null) sessionEndSource = gameObject.AddComponent<AudioSource>(); sessionEndSource.playOnAwake = false; sessionEndSource.spatialBlend = 0; sessionEndSource.volume = sessionEndVolume; }
    private void PlaySessionEndSound() { if (sessionEndSound == null) return; SetupSessionEndSource(); sessionEndSource.PlayOneShot(sessionEndSound); }

    private void ApplyCameraLocalTransforms() { SetCameraLocal(cameraA, new Vector3(-.5f, cameraLocalHeight, 0), -90); SetCameraLocal(cameraB, new Vector3(0, cameraLocalHeight, .5f), 0); SetCameraLocal(cameraC, new Vector3(.5f, cameraLocalHeight, 0), 90); }
    private static void SetCameraLocal(Transform t, Vector3 p, float y) { if (t == null) return; t.localPosition = p; t.localRotation = Quaternion.Euler(0, y, 0); }
    public void AddScore(int i, int a) { EnsureScoreArray(); if (IsValidPlayerIndex(i)) { scores[i] += a; UpdateScoreText(); } }
    public void SetScore(int i, int v) { EnsureScoreArray(); if (IsValidPlayerIndex(i)) { scores[i] = v; UpdateScoreText(); } }
    public int GetScore(int i) { EnsureScoreArray(); return IsValidPlayerIndex(i) ? scores[i] : 0; }

    private void UpdateResultDisplay()
    {
        EnsureScoreArray(); int[] ranks = CalculateRanks();
        for (int i = 0; i < 3; i++)
        {
            string n = playerNames != null && i < playerNames.Length && !string.IsNullOrWhiteSpace(playerNames[i]) ? playerNames[i] : $"プレイヤー{(char)('A' + i)}";
            if (resultNameTexts != null && i < resultNameTexts.Length && resultNameTexts[i]) resultNameTexts[i].text = n;
            if (resultScoreTexts != null && i < resultScoreTexts.Length && resultScoreTexts[i]) resultScoreTexts[i].text = $"{scores[i]}点";
            if (resultRankTexts != null && i < resultRankTexts.Length && resultRankTexts[i]) resultRankTexts[i].text = $"{ranks[i]}位";
        }
    }

    private int[] CalculateRanks() { int[] r = { 1, 1, 1 }; for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (scores[j] > scores[i]) r[i]++; return r; }
    private void CheckReset() { if (Keyboard.current == null) return; bool shift = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed; if (shift && Keyboard.current.escapeKey.wasPressedThisFrame) ResetGame(); }
    private void ResetGame() { StopPostshowReset(); foreach (Bullet b in FindObjectsByType<Bullet>(FindObjectsSortMode.None)) if (b != null) Destroy(b.gameObject); foreach (Enemy e in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) if (e != null && !(e is Boss)) Destroy(e.gameObject); EnsureScoreArray(); Array.Clear(scores, 0, 3); sessionEndSent = false; ShowPreparation(); foreach (Boss boss in FindObjectsByType<Boss>(FindObjectsSortMode.None)) if (boss != null) boss.ResetForSession(); }
    private void ShowPreparation() { PlayBackgroundMusic(preparationBackgroundMusic, loopPreparationBackgroundMusic, earthStationBackgroundMusicVolume); PlayEarthStationLoop(); currentState = GameState.None; totalRemainingTime = TotalDuration; sessionEndSent = false; waveRemainingTime = 0; StopMovement(); cameraParent.position = new Vector3(routeOrigin.x, resultY, routeOrigin.z); cameraParent.rotation = initialRotation; ApplyCameraLocalTransforms(); ChangeScreen(GameScreen.Preparation); UpdateTimerText(); UpdateScoreText(); UpdateResultDisplay(); }

    private void ChangeScreen(GameScreen screen) { currentScreen = screen; SetScreenActiveSafely(preparationScreen, screen == GameScreen.Preparation); SetScreenActiveSafely(gameScreen, screen == GameScreen.Game); SetScreenActiveSafely(resultScreen, screen == GameScreen.Result); }
    private void SetScreenActiveSafely(GameObject obj, bool active) { if (obj == null) return; if (!active && (obj == gameObject || transform.IsChildOf(obj.transform))) { Debug.LogError("画面UIはGameManagerの親ではない別オブジェクトにしてください。", this); return; } obj.SetActive(active); }
    private void StopMovement() { if (movementCoroutine != null) { StopCoroutine(movementCoroutine); movementCoroutine = null; } }
    private void UpdateTimerText() { int s = Mathf.CeilToInt(totalRemainingTime); string v = $"残り時間 {s / 60:00}:{s % 60:00}"; if (remainingTimeTexts != null) foreach (TMP_Text t in remainingTimeTexts) if (t != null) t.text = v; }
    private void UpdateScoreText() { if (scoreTexts == null) return; for (int i = 0; i < scoreTexts.Length; i++) if (scoreTexts[i] != null) scoreTexts[i].text = $"スコア {(scores != null && i < scores.Length ? scores[i] : 0)}"; }
    private void EnsureScoreArray() { if (scores == null || scores.Length != 3) scores = new int[3]; }
    private bool IsValidPlayerIndex(int i) => scores != null && i >= 0 && i < scores.Length;
    private static bool IsWave(GameState s) => s == GameState.Wave1 || s == GameState.Wave2 || s == GameState.Wave3 || s == GameState.Wave4;
    private static bool IsTurning(GameState s) => s == GameState.TurningToWave2 || s == GameState.TurningToWave3 || s == GameState.TurningToWave4 || s == GameState.ReturningToResult;

    private void OnValidate()
    {
        backgroundMusicVolume = Mathf.Clamp01(backgroundMusicVolume);
        earthStationBackgroundMusicVolume = Mathf.Clamp01(earthStationBackgroundMusicVolume);
        routeSpeedMultiplier = Mathf.Max(0.01f, routeSpeedMultiplier);
        wave1Duration = Mathf.Max(0.01f, wave1Duration);
        wave2Duration = Mathf.Max(0.01f, wave2Duration);
        wave3Duration = Mathf.Max(0.01f, wave3Duration);
        wave4Duration = Mathf.Max(0.01f, wave4Duration);
        turnRadius = Mathf.Max(0.01f, turnRadius);
        turnAccelerationAmount = Mathf.Max(0f, turnAccelerationAmount);
        minimumTurnSpeed = Mathf.Max(0.0001f, minimumTurnSpeed);
        returnDuration = Mathf.Max(.01f, returnDuration);
        wave1And3Distance = Mathf.Max(.01f, wave1And3Distance);
        wave2And4Distance = Mathf.Max(.01f, wave2And4Distance);
    }
}
