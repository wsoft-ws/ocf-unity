using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    private sealed class MarkedEnemyRecord
    {
        public Enemy enemy;
        public Enemy sourcePrefab;
        public int playerIndex;
        public int scoreValue;
        public long order;
    }

    public enum GameScreen { Preparation, Game, Result }

    public enum GameState
    {
        None,
        BeforeStart,
        Wave1,
        TurningToWave2,
        Wave2,
        TurningToWave3,
        Wave3,
        TurningToWave4,
        Wave4,
        ReturningToResult,
        CameraDescending,
        Result
    }

    [Header("画面")]
    [SerializeField] private GameObject preparationScreen;
    [SerializeField] private GameObject gameScreen;
    [SerializeField] private GameObject resultScreen;

    [Header("WAVE時間")]
    [SerializeField] private float wave1Duration = 60f;
    [SerializeField] private float wave2Duration = 120f;
    [SerializeField] private float wave3Duration = 90f;
    [SerializeField] private float wave4Duration = 30f;

    [Header("WAVE間の右旋回")]
    [SerializeField, Min(0.01f)] private float turnRadius = 1600f;
    [SerializeField, Min(0f)] private float turnAccelerationAmount = 100f;
    [SerializeField, Min(0.0001f)] private float minimumTurnSpeed = 0.01f;
    [SerializeField, Min(0f)] private float finalTurnEndSpeed;

    [Header("開始時の上昇")]
    [SerializeField, Min(0.01f)] private float ascentDuration = 3f;

    [Header("終了時の下降")]
    [SerializeField] private float resultY = -10f;
    [SerializeField, Min(0.01f)] private float descentDuration = 3f;

    [Header("カメラ")]
    [SerializeField] private Transform cameraParent;
    [SerializeField] private Transform cameraA;
    [SerializeField] private Transform cameraB;
    [SerializeField] private Transform cameraC;
    [SerializeField] private float cameraLocalHeight;
    [SerializeField, Range(0, 2)] private int currentCameraIndex = 1;

    [Header("ゲーム中表示")]
    [SerializeField] private TMP_Text[] remainingTimeTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] scoreTexts = new TMP_Text[3];

    [Header("リザルト表示：A、B、Cの順")]
    [SerializeField] private TMP_Text[] resultNameTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] resultScoreTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] resultRankTexts = new TMP_Text[3];
    [SerializeField] private string[] playerNames =
        { "プレイヤーA", "プレイヤーB", "プレイヤーC" };

    [Header("現在の状態")]
    [SerializeField] private GameScreen currentScreen;
    [SerializeField] private GameState currentState;
    [SerializeField] private float totalRemainingTime;
    [SerializeField] private float waveRemainingTime;
    [SerializeField] private int[] scores = new int[3];

    public GameState CurrentState => currentState;
    public bool CanShoot => IsWave(currentState) || IsTurning(currentState);
    public float TotalRemainingTime => totalRemainingTime;
    public Transform CameraParent => cameraParent;
    public Vector3 RouteOrigin => routeOrigin;
    public float TurnRadius => turnRadius;

    private float TotalDuration =>
        wave1Duration + wave2Duration + wave3Duration + wave4Duration;

    private Vector3 routeOrigin;
    private float gameplayY;
    private Quaternion initialRotation;
    private Coroutine movementCoroutine;

    private readonly Dictionary<Enemy, MarkedEnemyRecord> markedEnemies =
        new Dictionary<Enemy, MarkedEnemyRecord>();
    private long nextMarkingOrder;
    private bool markingRewardsApplied;

    private void Awake()
    {
        if (cameraParent == null)
        {
            Debug.LogError("Camera Parentを設定してください。", this);
            enabled = false;
            return;
        }

        routeOrigin = cameraParent.position;
        gameplayY = routeOrigin.y;
        initialRotation = cameraParent.rotation;
        ApplyCameraLocalTransforms();
        ApplySelectedCamera();
    }

    private void Start() => ShowPreparation();

    private void Update()
    {
        CheckReset();
        CheckCameraSwitch();

        if (currentScreen == GameScreen.Preparation)
            CheckStart();
        else if (currentScreen == GameScreen.Game)
            UpdateGame();
    }

    private void CheckCameraSwitch()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
            SelectCamera((currentCameraIndex + 1) % 3);
        else if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
            SelectCamera((currentCameraIndex + 2) % 3);
    }

    private void SelectCamera(int index)
    {
        currentCameraIndex = Mathf.Clamp(index, 0, 2);
        ApplySelectedCamera();
    }

    private void ApplySelectedCamera()
    {
        SetCameraEnabled(cameraA, currentCameraIndex == 0);
        SetCameraEnabled(cameraB, currentCameraIndex == 1);
        SetCameraEnabled(cameraC, currentCameraIndex == 2);
    }

    private static void SetCameraEnabled(Transform root, bool value)
    {
        if (root == null) return;

        foreach (Camera target in root.GetComponentsInChildren<Camera>(true))
            target.enabled = value;

        foreach (AudioListener target in
                 root.GetComponentsInChildren<AudioListener>(true))
            target.enabled = value;
    }

    private void CheckStart()
    {
        if (Keyboard.current == null ||
            !Keyboard.current.spaceKey.wasPressedThisFrame)
            return;

        currentState = GameState.BeforeStart;
        totalRemainingTime = TotalDuration;
        ChangeScreen(GameScreen.Game);
        UpdateTimerText();
        UpdateScoreText();
        StartAscent();
    }

    private void StartAscent()
    {
        StopMovement();
        movementCoroutine = StartCoroutine(AscendToGameplayHeight());
    }

    private IEnumerator AscendToGameplayHeight()
    {
        Vector3 start = cameraParent.position;
        Vector3 end = new Vector3(routeOrigin.x, gameplayY, routeOrigin.z);
        float height = end.y - start.y;
        float elapsed = 0f;

        while (elapsed < ascentDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Min(elapsed, ascentDuration);
            float normalizedDistance =
                t / ascentDuration -
                Mathf.Sin(2f * Mathf.PI * t / ascentDuration) /
                (2f * Mathf.PI);

            cameraParent.position = new Vector3(
                start.x,
                start.y + height * normalizedDistance,
                start.z);
            yield return null;
        }

        cameraParent.position = end;
        movementCoroutine = null;
        CompleteStartPerformance();
    }

    private void CheckReset()
    {
        if (Keyboard.current == null) return;

        bool shift = Keyboard.current.leftShiftKey.isPressed ||
                     Keyboard.current.rightShiftKey.isPressed;

        if (shift && Keyboard.current.escapeKey.wasPressedThisFrame)
            ResetGame();
    }

    private void UpdateGame()
    {
        if (!IsWave(currentState)) return;

        totalRemainingTime = Mathf.Max(0f, totalRemainingTime - Time.deltaTime);
        waveRemainingTime = Mathf.Max(0f, waveRemainingTime - Time.deltaTime);

        float duration = GetWaveDuration(currentState);
        float progress = duration <= 0f
            ? 1f
            : 1f - waveRemainingTime / duration;

        SetWaveProgress(currentState, progress);
        UpdateTimerText();

        if (waveRemainingTime <= 0f)
            FinishCurrentWave();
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

        switch (state)
        {
            case GameState.Wave1:
            case GameState.Wave3:
                return 50f / duration;
            case GameState.Wave2:
            case GameState.Wave4:
                return 30f / duration;
            default:
                return 0f;
        }
    }

    private void SetWaveProgress(GameState wave, float progress)
    {
        progress = Mathf.Clamp01(progress);
        float r = turnRadius;

        switch (wave)
        {
            case GameState.Wave1:
                SetParentPose(Vector2.Lerp(
                    new Vector2(0f, 0f),
                    new Vector2(0f, 50f), progress), 0f);
                break;
            case GameState.Wave2:
                SetParentPose(Vector2.Lerp(
                    new Vector2(r, 50f + r),
                    new Vector2(r + 30f, 50f + r), progress), 90f);
                break;
            case GameState.Wave3:
                SetParentPose(Vector2.Lerp(
                    new Vector2(2f * r + 30f, 50f),
                    new Vector2(2f * r + 30f, 0f), progress), 180f);
                break;
            case GameState.Wave4:
                SetParentPose(Vector2.Lerp(
                    new Vector2(r + 30f, -r),
                    new Vector2(r, -r), progress), 270f);
                break;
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
                StartArc(new Vector2(r, 50f), 180f, 90f,
                    GetWaveMoveSpeed(GameState.Wave1),
                    GetWaveMoveSpeed(GameState.Wave2),
                    () => StartWave(GameState.Wave2));
                break;
            case GameState.Wave2:
                currentState = GameState.TurningToWave3;
                StartArc(new Vector2(r + 30f, 50f), 90f, 0f,
                    GetWaveMoveSpeed(GameState.Wave2),
                    GetWaveMoveSpeed(GameState.Wave3),
                    () => StartWave(GameState.Wave3));
                break;
            case GameState.Wave3:
                currentState = GameState.TurningToWave4;
                StartArc(new Vector2(r + 30f, 0f), 0f, -90f,
                    GetWaveMoveSpeed(GameState.Wave3),
                    GetWaveMoveSpeed(GameState.Wave4),
                    () => StartWave(GameState.Wave4));
                break;
            case GameState.Wave4:
                currentState = GameState.ReturningToResult;
                totalRemainingTime = 0f;
                UpdateTimerText();
                StartReturnArcWithHalfDescent(
                    new Vector2(r, 0f), -90f, -180f,
                    GetWaveMoveSpeed(GameState.Wave4),
                    finalTurnEndSpeed);
                break;
        }
    }

    private void StartArc(
        Vector2 center,
        float startAngle,
        float endAngle,
        float startSpeed,
        float endSpeed,
        System.Action onComplete)
    {
        StopMovement();
        movementCoroutine = StartCoroutine(MoveAlongArc(
            center, startAngle, endAngle,
            startSpeed, endSpeed, onComplete));
    }

    private IEnumerator MoveAlongArc(
        Vector2 center,
        float startAngle,
        float endAngle,
        float startSpeed,
        float endSpeed,
        System.Action onComplete)
    {
        float theta = 0f;
        float totalAngle = Mathf.PI * 0.5f;
        float directionSign = endAngle < startAngle ? -1f : 1f;

        while (theta < totalAngle)
        {
            float speed = CalculateTurnSpeed(theta, startSpeed, endSpeed);
            float angularSpeed = speed / turnRadius;
            theta = Mathf.Min(
                totalAngle,
                theta + angularSpeed * Time.deltaTime);

            float angle = startAngle +
                          directionSign * theta * Mathf.Rad2Deg;
            float radians = angle * Mathf.Deg2Rad;
            Vector2 position = center + new Vector2(
                Mathf.Cos(radians),
                Mathf.Sin(radians)) * turnRadius;

            SetParentPose(position, 180f - angle);
            yield return null;
        }

        float endRadians = endAngle * Mathf.Deg2Rad;
        Vector2 endPosition = center + new Vector2(
            Mathf.Cos(endRadians),
            Mathf.Sin(endRadians)) * turnRadius;

        SetParentPose(endPosition, 180f - endAngle);
        movementCoroutine = null;
        onComplete?.Invoke();
    }

    private float CalculateTurnSpeed(
        float theta,
        float startSpeed,
        float endSpeed)
    {
        float quarterTurn = Mathf.PI * 0.5f;
        theta = Mathf.Clamp(theta, 0f, quarterTurn);

        float baseSpeed =
            ((quarterTurn - theta) * startSpeed + theta * endSpeed) /
            quarterTurn;
        float accelerationSpeed =
            turnAccelerationAmount * Mathf.Sin(2f * theta);

        return Mathf.Max(
            minimumTurnSpeed,
            baseSpeed + accelerationSpeed);
    }

    private void StartReturnArcWithHalfDescent(
        Vector2 center,
        float startAngle,
        float endAngle,
        float startSpeed,
        float endSpeed)
    {
        StopMovement();
        movementCoroutine = StartCoroutine(
            MoveReturnArcWithHalfDescent(
                center, startAngle, endAngle, startSpeed, endSpeed));
    }

    private IEnumerator MoveReturnArcWithHalfDescent(
        Vector2 center,
        float startAngle,
        float endAngle,
        float startSpeed,
        float endSpeed)
    {
        float startY = cameraParent.position.y;
        float halfwayY = (startY + resultY) * 0.5f;
        float theta = 0f;
        float totalAngle = Mathf.PI * 0.5f;
        float directionSign = endAngle < startAngle ? -1f : 1f;

        while (theta < totalAngle)
        {
            float speed = CalculateTurnSpeed(theta, startSpeed, endSpeed);
            float angularSpeed = speed / turnRadius;
            theta = Mathf.Min(
                totalAngle,
                theta + angularSpeed * Time.deltaTime);

            float progress = theta / totalAngle;
            float angle = startAngle +
                          directionSign * theta * Mathf.Rad2Deg;
            float radians = angle * Mathf.Deg2Rad;
            Vector2 routePosition = center + new Vector2(
                Mathf.Cos(radians),
                Mathf.Sin(radians)) * turnRadius;

            SetParentPoseWithY(
                routePosition,
                180f - angle,
                Mathf.Lerp(startY, halfwayY, progress));
            yield return null;
        }

        float endRadians = endAngle * Mathf.Deg2Rad;
        Vector2 endPosition = center + new Vector2(
            Mathf.Cos(endRadians),
            Mathf.Sin(endRadians)) * turnRadius;

        SetParentPoseWithY(
            endPosition,
            180f - endAngle,
            halfwayY);
        movementCoroutine = null;
        BeginCameraDescent();
    }

    private void BeginCameraDescent()
    {
        currentState = GameState.CameraDescending;
        StopMovement();
        movementCoroutine = StartCoroutine(DescendToResult());
    }

    private IEnumerator DescendToResult()
    {
        Vector3 start = cameraParent.position;
        Vector3 end = new Vector3(start.x, resultY, start.z);
        float elapsed = 0f;

        while (elapsed < descentDuration)
        {
            elapsed += Time.deltaTime;
            cameraParent.position = Vector3.Lerp(
                start, end,
                Mathf.Clamp01(elapsed / descentDuration));
            yield return null;
        }

        cameraParent.position = end;
        movementCoroutine = null;
        CompleteCameraDescent();
    }

    public void CompleteCameraDescent()
    {
        if (currentState != GameState.CameraDescending) return;

        currentState = GameState.Result;
        ApplyMarkingRewards();
        UpdateResultDisplay();
        ChangeScreen(GameScreen.Result);
    }

    public void CompleteStartPerformance()
    {
        if (currentState == GameState.BeforeStart)
            StartWave(GameState.Wave1);
    }

    public void CompleteResultBoardSlide()
    {
        if (currentState == GameState.CameraDescending)
        {
            CompleteCameraDescent();
        }
        else if (currentState != GameState.Result)
        {
            currentState = GameState.Result;
            ApplyMarkingRewards();
            UpdateResultDisplay();
            ChangeScreen(GameScreen.Result);
        }
    }

    private void SetParentPose(Vector2 routePosition, float yaw)
    {
        SetParentPoseWithY(routePosition, yaw, gameplayY);
    }

    private void SetParentPoseWithY(
        Vector2 routePosition,
        float yaw,
        float worldY)
    {
        cameraParent.position = new Vector3(
            routeOrigin.x + routePosition.x,
            worldY,
            routeOrigin.z + routePosition.y);
        cameraParent.rotation = initialRotation *
            Quaternion.Euler(0f, yaw, 0f);
    }

    private void ApplyCameraLocalTransforms()
    {
        SetCameraLocalTransform(
            cameraA,
            new Vector3(-0.5f, cameraLocalHeight, 0f),
            -90f);
        SetCameraLocalTransform(
            cameraB,
            new Vector3(0f, cameraLocalHeight, 0.5f),
            0f);
        SetCameraLocalTransform(
            cameraC,
            new Vector3(0.5f, cameraLocalHeight, 0f),
            90f);
    }

    private static void SetCameraLocalTransform(
        Transform target,
        Vector3 localPosition,
        float yaw)
    {
        if (target == null) return;
        target.localPosition = localPosition;
        target.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public long RegisterMarkedEnemy(
        Enemy enemy,
        Enemy sourcePrefab,
        int playerIndex,
        int scoreValue)
    {
        EnsureScoreArray();

        if (enemy == null ||
            sourcePrefab == null ||
            !IsValidPlayerIndex(playerIndex) ||
            markedEnemies.ContainsKey(enemy))
            return -1;

        long order = nextMarkingOrder++;
        markedEnemies.Add(enemy, new MarkedEnemyRecord
        {
            enemy = enemy,
            sourcePrefab = sourcePrefab,
            playerIndex = playerIndex,
            scoreValue = scoreValue,
            order = order
        });
        return order;
    }

    public void UnregisterMarkedEnemy(Enemy enemy)
    {
        if (ReferenceEquals(enemy, null)) return;
        markedEnemies.Remove(enemy);
    }

    private void ApplyMarkingRewards()
    {
        if (markingRewardsApplied) return;

        markingRewardsApplied = true;
        EnsureScoreArray();

        Dictionary<Enemy, MarkedEnemyRecord> representatives =
            new Dictionary<Enemy, MarkedEnemyRecord>();

        foreach (MarkedEnemyRecord record in markedEnemies.Values)
        {
            if (record == null ||
                record.enemy == null ||
                !record.enemy.IsMarked ||
                record.sourcePrefab == null)
                continue;

            if (!representatives.TryGetValue(
                    record.sourcePrefab,
                    out MarkedEnemyRecord current) ||
                record.order < current.order)
            {
                representatives[record.sourcePrefab] = record;
            }
        }

        foreach (MarkedEnemyRecord representative in representatives.Values)
        {
            int baseScore = Mathf.Max(0, representative.scoreValue);

            for (int playerIndex = 0;
                 playerIndex < scores.Length;
                 playerIndex++)
            {
                scores[playerIndex] += baseScore;
            }

            if (IsValidPlayerIndex(representative.playerIndex))
                scores[representative.playerIndex] += baseScore * 2;
        }

        UpdateScoreText();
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
            string playerName =
                playerNames != null &&
                i < playerNames.Length &&
                !string.IsNullOrWhiteSpace(playerNames[i])
                    ? playerNames[i]
                    : $"プレイヤー{(char)('A' + i)}";

            if (resultNameTexts != null &&
                i < resultNameTexts.Length &&
                resultNameTexts[i] != null)
                resultNameTexts[i].text = playerName;

            if (resultScoreTexts != null &&
                i < resultScoreTexts.Length &&
                resultScoreTexts[i] != null)
                resultScoreTexts[i].text = $"{scores[i]}点";

            if (resultRankTexts != null &&
                i < resultRankTexts.Length &&
                resultRankTexts[i] != null)
                resultRankTexts[i].text = $"{ranks[i]}位";
        }
    }

    private int[] CalculateRanks()
    {
        int[] ranks = new int[3];

        for (int i = 0; i < 3; i++)
        {
            ranks[i] = 1;
            for (int j = 0; j < 3; j++)
                if (scores[j] > scores[i]) ranks[i]++;
        }

        return ranks;
    }

    private void EnsureScoreArray()
    {
        if (scores == null || scores.Length != 3)
            scores = new int[3];
    }

    private bool IsValidPlayerIndex(int index)
    {
        return scores != null && index >= 0 && index < scores.Length;
    }

    private static bool IsWave(GameState state)
    {
        return state == GameState.Wave1 ||
               state == GameState.Wave2 ||
               state == GameState.Wave3 ||
               state == GameState.Wave4;
    }

    private static bool IsTurning(GameState state)
    {
        return state == GameState.TurningToWave2 ||
               state == GameState.TurningToWave3 ||
               state == GameState.TurningToWave4 ||
               state == GameState.ReturningToResult;
    }

    private void ResetGame()
    {
        markedEnemies.Clear();
        nextMarkingOrder = 0;
        markingRewardsApplied = false;

        foreach (Bullet bullet in
                 FindObjectsByType<Bullet>(FindObjectsSortMode.None))
            if (bullet != null) Destroy(bullet.gameObject);

        foreach (Bullet2 bullet in
                 FindObjectsByType<Bullet2>(FindObjectsSortMode.None))
            if (bullet != null) Destroy(bullet.gameObject);

        foreach (Enemy enemy in
                 FindObjectsByType<Enemy>(FindObjectsSortMode.None))
            if (enemy != null) Destroy(enemy.gameObject);

        ResetLocalScores();
        ShowPreparation();
    }

    private void ResetParentTransform()
    {
        StopMovement();
        cameraParent.position = new Vector3(
            routeOrigin.x,
            resultY,
            routeOrigin.z);
        cameraParent.rotation = initialRotation;
        ApplyCameraLocalTransforms();
    }

    private void StopMovement()
    {
        if (movementCoroutine == null) return;
        StopCoroutine(movementCoroutine);
        movementCoroutine = null;
    }

    private void ResetLocalScores()
    {
        EnsureScoreArray();
        System.Array.Clear(scores, 0, scores.Length);
        UpdateScoreText();
    }

    private void ShowPreparation()
    {
        markingRewardsApplied = false;
        currentState = GameState.None;
        totalRemainingTime = TotalDuration;
        waveRemainingTime = 0f;
        ResetParentTransform();
        ChangeScreen(GameScreen.Preparation);
        UpdateTimerText();
        UpdateScoreText();
        UpdateResultDisplay();
    }

    private void ChangeScreen(GameScreen screen)
    {
        currentScreen = screen;
        SetScreenActiveSafely(
            preparationScreen,
            screen == GameScreen.Preparation);
        SetScreenActiveSafely(
            gameScreen,
            screen == GameScreen.Game);
        SetScreenActiveSafely(
            resultScreen,
            screen == GameScreen.Result);
    }

    private void SetScreenActiveSafely(GameObject screenObject, bool active)
    {
        if (screenObject == null) return;

        if (!active &&
            (screenObject == gameObject ||
             transform.IsChildOf(screenObject.transform)))
        {
            Debug.LogError(
                "画面UIはGameManagerの親ではない別オブジェクトにしてください。",
                this);
            return;
        }

        screenObject.SetActive(active);
    }

    private void UpdateTimerText()
    {
        int seconds = Mathf.CeilToInt(totalRemainingTime);
        string value =
            $"残り時間 {seconds / 60:00}:{seconds % 60:00}";

        if (remainingTimeTexts == null) return;
        foreach (TMP_Text text in remainingTimeTexts)
            if (text != null) text.text = value;
    }

    private void UpdateScoreText()
    {
        if (scoreTexts == null) return;

        for (int i = 0; i < scoreTexts.Length; i++)
        {
            if (scoreTexts[i] == null) continue;
            int score = scores != null && i < scores.Length ? scores[i] : 0;
            scoreTexts[i].text = $"スコア {score}";
        }
    }
}
