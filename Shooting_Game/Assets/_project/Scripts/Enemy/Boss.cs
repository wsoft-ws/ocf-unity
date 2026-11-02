using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Boss : Enemy
{
    public enum BossRouteType { Camera1, Camera2 }

    [System.Serializable]
    public class DefeatedSpawnEntry
    {
        public GameObject prefab;
        [Min(0)] public int count = 1;
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Camera camera1;
    [SerializeField] private Camera camera2;

    [Header("軌道選択")]
    [SerializeField] private BossRouteType selectedRouteType;
    [SerializeField] private bool hasSelectedRoute;
    [Tooltip("オンなら常にCamera 2(中央画面)の軌道を使います。")]
    [SerializeField] private bool keepInCamera2Screen = true;
    [SerializeField, Range(0.1f, 1f)] private float screenMargin = 0.6f;

    [Header("WAVE4開始・終了時のカメラ相対座標範囲")]
    [SerializeField] private Vector2 relativeXRange = new Vector2(-80f, 80f);
    [SerializeField] private Vector2 relativeYRange = new Vector2(-30f, 30f);
    [SerializeField] private Vector2 relativeZRange = new Vector2(100f, 200f);
    [SerializeField, Min(0f)] private float minimumRelativeRouteLength = 40f;

    [Header("生成時に決定されたWAVE4相対座標")]
    [SerializeField] private Vector3 startRelativePosition;
    [SerializeField] private Vector3 endRelativePosition;

    [Header("全区間移動設定")]
    [SerializeField, Min(0f)] private float movementSecondsAfterWave4 = 10f;
    [SerializeField] private bool useManualProgress;
    [SerializeField, Range(-1f, 2f)] private float manualProgress;

    [Header("確定済みワールド直線")]
    [SerializeField] private Vector3 startWorldPosition;
    [SerializeField] private Vector3 wave4StartWorldPosition;
    [SerializeField] private Vector3 endWorldPosition;
    [SerializeField] private Vector3 worldVelocity;
    [SerializeField] private float calculatedProgress;
    [SerializeField] private bool hasCalculatedWorldRoute;

    [Header("計算済みルート時間")]
    [SerializeField] private float calculatedSecondsBeforeWave4;
    [SerializeField] private float calculatedWave4Seconds;
    [SerializeField] private float calculatedTotalRouteSeconds;
    [SerializeField] private float calculatedTurn1Seconds;
    [SerializeField] private float calculatedTurn2Seconds;
    [SerializeField] private float calculatedTurn3Seconds;

    [Header("ランダム回転（度/秒）")]
    [SerializeField] private Vector3 minimumAngularVelocity = new Vector3(-20f, -20f, -20f);
    [SerializeField] private Vector3 maximumAngularVelocity = new Vector3(20f, 20f, 20f);
    [SerializeField] private Vector3 selectedAngularVelocity;

    [Header("ダメージスコア")]
    [SerializeField, Min(0)] private int damageScoreMultiplier = 100;
    [SerializeField, Min(0)] private int defeatBonusScore = 1000;

    [Header("撃破時の生成設定")]
    [SerializeField] private List<DefeatedSpawnEntry> defeatedSpawnEntries = new List<DefeatedSpawnEntry>();
    [SerializeField, Min(0f)] private float defeatedSpawnRadius;
    [SerializeField, Min(0f)] private float defeatedSpawnMaximumSpeed = 10f;
    [SerializeField] private Transform defeatedSpawnParent;

    private Rigidbody body;
    private Quaternion initialRotation;
    private bool routeMovementStarted;
    private bool wave4Finished;
    private float elapsedRouteSeconds;
    private float elapsedAfterWave4;
    private GameManager.GameState previousState;

    public BossRouteType SelectedRouteType => selectedRouteType;
    public Vector3 StartRelativePosition => startRelativePosition;
    public Vector3 EndRelativePosition => endRelativePosition;
    public Vector3 StartWorldPosition => startWorldPosition;
    public Vector3 EndWorldPosition => endWorldPosition;
    public Vector3 WorldVelocity => worldVelocity;
    public float CalculatedProgress => calculatedProgress;

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody>();
        initialRotation = transform.rotation;
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        InitializeRouteForSession();
    }

    private void FixedUpdate()
    {
        if (isDead || gameManager == null || !hasCalculatedWorldRoute) return;
        GameManager.GameState state = gameManager.CurrentState;

        if (!routeMovementStarted)
        {
            if (state != GameManager.GameState.Wave1)
            {
                SetBossPosition(startWorldPosition);
                previousState = state;
                return;
            }
            routeMovementStarted = true;
            elapsedRouteSeconds = 0f;
            elapsedAfterWave4 = 0f;
            wave4Finished = false;
        }

        // 状態遷移時は境界点を厳密に合わせ、FixedUpdateとCoroutineの更新差を残さない。
        if (previousState == GameManager.GameState.TurningToWave4 && state == GameManager.GameState.Wave4)
        {
            elapsedRouteSeconds = calculatedSecondsBeforeWave4;
            SetBossPosition(wave4StartWorldPosition);
        }

        if (!wave4Finished && previousState == GameManager.GameState.Wave4 && state != GameManager.GameState.Wave4)
        {
            wave4Finished = true;
            elapsedRouteSeconds = calculatedTotalRouteSeconds;
            elapsedAfterWave4 = 0f;
            calculatedProgress = 1f;
            SetBossPosition(endWorldPosition);
        }

        if (wave4Finished) UpdateAfterWave4Movement();
        else UpdateWave1ToWave4Movement(state);

        RotateBoss();
        previousState = state;
    }

    private void UpdateWave1ToWave4Movement(GameManager.GameState state)
    {
        if (!IsWaveOrTurn(state)) return;

        elapsedRouteSeconds = Mathf.Min(
            calculatedTotalRouteSeconds,
            elapsedRouteSeconds + Time.fixedDeltaTime);

        if (useManualProgress)
        {
            calculatedProgress = manualProgress;
            SetBossPosition(Vector3.LerpUnclamped(startWorldPosition, endWorldPosition, manualProgress));
        }
        else
        {
            calculatedProgress = elapsedRouteSeconds / Mathf.Max(0.01f, calculatedTotalRouteSeconds);
            SetBossPosition(startWorldPosition + worldVelocity * elapsedRouteSeconds);
        }
    }

    private void UpdateAfterWave4Movement()
    {
        if (elapsedAfterWave4 >= movementSecondsAfterWave4) return;
        elapsedAfterWave4 = Mathf.Min(movementSecondsAfterWave4, elapsedAfterWave4 + Time.fixedDeltaTime);
        SetBossPosition(endWorldPosition + worldVelocity * elapsedAfterWave4);
        calculatedProgress = 1f + elapsedAfterWave4 / Mathf.Max(0.01f, calculatedTotalRouteSeconds);
    }

    private void InitializeRouteForSession()
    {
        isDead = false;
        currentHealth = maxHealth;
        hasCalculatedWorldRoute = false;
        calculatedProgress = 0f;
        routeMovementStarted = false;
        wave4Finished = false;
        elapsedRouteSeconds = 0f;
        elapsedAfterWave4 = 0f;
        previousState = gameManager != null ? gameManager.CurrentState : GameManager.GameState.None;

        SelectRandomRoute();
        GenerateRandomRelativeRoute();
        SelectRandomAngularVelocity();
        CalculateFullSessionWorldRoute();
        if (!hasCalculatedWorldRoute) return;

        transform.SetPositionAndRotation(startWorldPosition, initialRotation);
        if (body != null)
        {
            body.position = startWorldPosition;
            body.rotation = initialRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    private void SelectRandomRoute()
    {
        selectedRouteType = keepInCamera2Screen ? BossRouteType.Camera2 :
            (Random.value < 0.5f ? BossRouteType.Camera1 : BossRouteType.Camera2);
        hasSelectedRoute = true;
    }

    private Vector3 RandomRelative()
    {
        float z = Random.Range(relativeZRange.x, relativeZRange.y);
        Camera selectedCamera = SelectedCamera();
        if (keepInCamera2Screen && selectedCamera != null)
        {
            float halfHeight = Mathf.Tan(selectedCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * z * screenMargin;
            float halfWidth = halfHeight * selectedCamera.aspect;
            return new Vector3(Random.Range(-halfWidth, halfWidth), Random.Range(-halfHeight, halfHeight), z);
        }
        return new Vector3(Random.Range(relativeXRange.x, relativeXRange.y), Random.Range(relativeYRange.x, relativeYRange.y), z);
    }

    private void GenerateRandomRelativeRoute()
    {
        startRelativePosition = RandomRelative();
        endRelativePosition = startRelativePosition;
        for (int i = 0; i < 64; i++)
        {
            endRelativePosition = RandomRelative();
            if (Vector3.Distance(startRelativePosition, endRelativePosition) >= minimumRelativeRouteLength) break;
        }
    }

    private Camera SelectedCamera() => selectedRouteType == BossRouteType.Camera1 ? camera1 : camera2;

    private void CalculateFullSessionWorldRoute()
    {
        if (!hasSelectedRoute) SelectRandomRoute();
        if (gameManager == null || gameManager.CameraParent == null)
        {
            hasCalculatedWorldRoute = false;
            return;
        }

        Camera selectedCamera = SelectedCamera();
        if (selectedCamera == null)
        {
            Debug.LogError($"選択軌道のカメラが設定されていません: {selectedRouteType}", this);
            hasCalculatedWorldRoute = false;
            return;
        }

        Vector3 origin = gameManager.RouteOrigin;
        float radius = gameManager.TurnRadius;
        float wave4Distance = gameManager.Wave2And4Distance;

        Matrix4x4 cameraRelativeToParent =
            gameManager.CameraParent.worldToLocalMatrix * selectedCamera.transform.localToWorldMatrix;

        Quaternion wave4ParentRotation =
            gameManager.RouteInitialRotation * Quaternion.Euler(0f, 270f, 0f);

        Vector3 wave4StartParentPosition = new Vector3(
            origin.x + radius + wave4Distance, origin.y, origin.z - radius);
        Vector3 wave4EndParentPosition = new Vector3(
            origin.x + radius, origin.y, origin.z - radius);

        Matrix4x4 wave4StartCameraMatrix =
            Matrix4x4.TRS(wave4StartParentPosition, wave4ParentRotation, Vector3.one) * cameraRelativeToParent;
        Matrix4x4 wave4EndCameraMatrix =
            Matrix4x4.TRS(wave4EndParentPosition, wave4ParentRotation, Vector3.one) * cameraRelativeToParent;

        wave4StartWorldPosition = wave4StartCameraMatrix.MultiplyPoint3x4(startRelativePosition);
        endWorldPosition = wave4EndCameraMatrix.MultiplyPoint3x4(endRelativePosition);

        CalculateRouteDurations();
        worldVelocity = (endWorldPosition - wave4StartWorldPosition) / Mathf.Max(0.01f, calculatedWave4Seconds);
        startWorldPosition = wave4StartWorldPosition - worldVelocity * calculatedSecondsBeforeWave4;
        calculatedTotalRouteSeconds = calculatedSecondsBeforeWave4 + calculatedWave4Seconds;

        ValidateCalculatedRoute(wave4StartCameraMatrix, wave4EndCameraMatrix);
        hasCalculatedWorldRoute = true;
    }

    private void CalculateRouteDurations()
    {
        float multiplier = Mathf.Max(0.01f, gameManager.RouteSpeedMultiplier);
        float wave1Seconds = gameManager.Wave1Duration / multiplier;
        float wave2Seconds = gameManager.Wave2Duration / multiplier;
        float wave3Seconds = gameManager.Wave3Duration / multiplier;
        calculatedWave4Seconds = gameManager.Wave4Duration / multiplier;

        float wave1Speed = gameManager.Wave1And3Distance / Mathf.Max(0.01f, gameManager.Wave1Duration);
        float wave2Speed = gameManager.Wave2And4Distance / Mathf.Max(0.01f, gameManager.Wave2Duration);
        float wave3Speed = gameManager.Wave1And3Distance / Mathf.Max(0.01f, gameManager.Wave3Duration);
        float wave4Speed = gameManager.Wave2And4Distance / Mathf.Max(0.01f, gameManager.Wave4Duration);

        calculatedTurn1Seconds = CalculateTurnDuration(wave1Speed, wave2Speed);
        calculatedTurn2Seconds = CalculateTurnDuration(wave2Speed, wave3Speed);
        calculatedTurn3Seconds = CalculateTurnDuration(wave3Speed, wave4Speed);
        calculatedSecondsBeforeWave4 = wave1Seconds + calculatedTurn1Seconds + wave2Seconds +
                                       calculatedTurn2Seconds + wave3Seconds + calculatedTurn3Seconds;
    }

    private float CalculateTurnDuration(float startSpeed, float endSpeed)
    {
        const int steps = 4096;
        float quarter = Mathf.PI * 0.5f;
        float angleStep = quarter / steps;
        float duration = 0f;
        for (int i = 0; i < steps; i++)
        {
            float angle = (i + 0.5f) * angleStep;
            float baseSpeed = ((quarter - angle) * startSpeed + angle * endSpeed) / quarter;
            float speed = Mathf.Max(gameManager.MinimumTurnSpeed,
                baseSpeed + gameManager.TurnAccelerationAmount * Mathf.Sin(2f * angle)) *
                gameManager.RouteSpeedMultiplier;
            duration += gameManager.TurnRadius * angleStep / Mathf.Max(0.0001f, speed);
        }
        return duration;
    }

    private void ValidateCalculatedRoute(Matrix4x4 startCameraMatrix, Matrix4x4 endCameraMatrix)
    {
        Vector3 verifiedStart = startCameraMatrix.inverse.MultiplyPoint3x4(wave4StartWorldPosition);
        Vector3 verifiedEnd = endCameraMatrix.inverse.MultiplyPoint3x4(endWorldPosition);
        float startError = Vector3.Distance(verifiedStart, startRelativePosition);
        float endError = Vector3.Distance(verifiedEnd, endRelativePosition);
        if (startError > 0.001f || endError > 0.001f)
            Debug.LogError($"BossのWAVE4相対位置計算に誤差があります。開始誤差={startError:F6}, 終了誤差={endError:F6}", this);
    }

    private void SetBossPosition(Vector3 position)
    {
        if (body != null) body.MovePosition(position);
        else transform.position = position;
    }

    private void RotateBoss()
    {
        Quaternion step = Quaternion.Euler(selectedAngularVelocity * Time.fixedDeltaTime);
        if (body != null) body.MoveRotation(body.rotation * step);
        else transform.rotation *= step;
    }

    private void SelectRandomAngularVelocity()
    {
        selectedAngularVelocity = new Vector3(
            Random.Range(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Random.Range(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Random.Range(minimumAngularVelocity.z, maximumAngularVelocity.z));
    }

    private static bool IsWave(GameManager.GameState state) =>
        state == GameManager.GameState.Wave1 || state == GameManager.GameState.Wave2 ||
        state == GameManager.GameState.Wave3 || state == GameManager.GameState.Wave4;

    private static bool IsWaveOrTurn(GameManager.GameState state) =>
        IsWave(state) || state == GameManager.GameState.TurningToWave2 ||
        state == GameManager.GameState.TurningToWave3 || state == GameManager.GameState.TurningToWave4;

    public override void ReceiveDamage(int damage, Bullet attacker)
    {
        if (isDead || damage <= 0) return;
        int before = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        int units = before / 10 - currentHealth / 10;
        if (attacker != null && units > 0) attacker.AddScoreToOwner(units * damageScoreMultiplier);
        if (currentHealth <= 0) Die(attacker);
    }

    protected override void Die(Bullet attacker)
    {
        if (isDead) return;
        isDead = true;
        currentHealth = 0;
        if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        if (attacker != null)
        {
            attacker.AddScoreToOwner(defeatBonusScore);
            attacker.ApplyDefeatedEnemyEffect(effectId, hitKind);
        }
        SpawnDefeatedPrefabs();
    }

    public void ResetForSession() => InitializeRouteForSession();

    private void SpawnDefeatedPrefabs()
    {
        if (defeatedSpawnEntries == null) return;
        Vector3 center = GetSpawnCenter();
        foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
        {
            if (entry == null || entry.prefab == null || entry.count <= 0) continue;
            for (int i = 0; i < entry.count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                GameObject spawned = Instantiate(entry.prefab,
                    center + direction * Random.Range(0f, defeatedSpawnRadius), Random.rotation, defeatedSpawnParent);
                Rigidbody spawnedBody = spawned.GetComponent<Rigidbody>() ?? spawned.GetComponentInChildren<Rigidbody>();
                if (spawnedBody != null)
                {
                    if (spawnedBody.isKinematic) spawnedBody.isKinematic = false;
                    spawnedBody.linearVelocity = direction * Random.Range(0f, defeatedSpawnMaximumSpeed);
                }
            }
        }
    }

    private Vector3 GetSpawnCenter()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(false);
        bool found = false;
        Bounds bounds = default;
        foreach (Collider c in colliders)
        {
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) continue;
            if (!found) { bounds = c.bounds; found = true; }
            else bounds.Encapsulate(c.bounds);
        }
        return found ? bounds.center : transform.position;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        Normalize(ref relativeXRange); Normalize(ref relativeYRange); Normalize(ref relativeZRange);
        minimumRelativeRouteLength = Mathf.Max(0f, minimumRelativeRouteLength);
        movementSecondsAfterWave4 = Mathf.Max(0f, movementSecondsAfterWave4);
        damageScoreMultiplier = Mathf.Max(0, damageScoreMultiplier);
        defeatBonusScore = Mathf.Max(0, defeatBonusScore);
        defeatedSpawnRadius = Mathf.Max(0f, defeatedSpawnRadius);
        defeatedSpawnMaximumSpeed = Mathf.Max(0f, defeatedSpawnMaximumSpeed);
        Vector3 minimum = Vector3.Min(minimumAngularVelocity, maximumAngularVelocity);
        Vector3 maximum = Vector3.Max(minimumAngularVelocity, maximumAngularVelocity);
        minimumAngularVelocity = minimum; maximumAngularVelocity = maximum;
        if (defeatedSpawnEntries != null)
            foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
                if (entry != null) entry.count = Mathf.Max(0, entry.count);
    }

    private static void Normalize(ref Vector2 range)
    {
        if (range.x > range.y) range = new Vector2(range.y, range.x);
    }
}
