using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Boss : Enemy
{
    public enum BossRouteType
    {
        Camera1,
        Camera2
    }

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
    [Tooltip("オンなら常にCamera 2(中央画面)の軌道を使い、出発点と到着点をその画面内に収めます。")]
    [SerializeField] private bool keepInCamera2Screen = true;
    [Tooltip("画面の端からどれだけ内側に配置するか。1で端まで、0.6で中央寄りの6割です。")]
    [SerializeField, Range(0.1f, 1f)] private float screenMargin = 0.6f;

    [Header("選択Camera基準の相対座標範囲")]
    [SerializeField] private Vector2 relativeXRange = new Vector2(-80f, 80f);
    [SerializeField] private Vector2 relativeYRange = new Vector2(-30f, 30f);
    [SerializeField] private Vector2 relativeZRange = new Vector2(100f, 200f);
    [SerializeField, Min(0f)] private float minimumRelativeRouteLength = 40f;

    [Header("生成時に決定された相対座標")]
    [SerializeField] private Vector3 startRelativePosition;
    [SerializeField] private Vector3 endRelativePosition;

    [Header("全区間移動設定")]
    [Tooltip("WAVE4終了後もこの秒数だけ同じ直線上を移動します。")]
    [SerializeField, Min(0f)] private float movementSecondsAfterWave4 = 10f;
    [Tooltip("WAVEとWAVEの間の旋回中も、直前までの速度で同じ直線上を進めます。")]
    [SerializeField] private bool moveDuringTurns = true;
    [SerializeField] private bool useManualProgress;
    [SerializeField, Range(-1f, 2f)] private float manualProgress;

    [Header("確定済みワールド直線")]
    [SerializeField] private Vector3 startWorldPosition;
    [SerializeField] private Vector3 endWorldPosition;
    [SerializeField] private Vector3 worldVelocity;
    [SerializeField] private float calculatedProgress;
    [SerializeField] private bool hasCalculatedWorldRoute;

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
    private float lastWaveProgress;
    private Vector3 positionAtWave4End;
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

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        InitializeRouteForSession();
    }

    private void FixedUpdate()
    {
        if (isDead || gameManager == null || !hasCalculatedWorldRoute)
            return;

        GameManager.GameState state = gameManager.CurrentState;

        if (!routeMovementStarted)
        {
            if (state != GameManager.GameState.Wave1)
            {
                MoveToRoutePosition(0f);
                previousState = state;
                return;
            }

            routeMovementStarted = true;
            elapsedRouteSeconds = 0f;
            elapsedAfterWave4 = 0f;
            wave4Finished = false;
            lastWaveProgress = 0f;
        }

        if (!wave4Finished &&
            previousState == GameManager.GameState.Wave4 &&
            state != GameManager.GameState.Wave4)
        {
            wave4Finished = true;
            elapsedAfterWave4 = 0f;
            positionAtWave4End = transform.position;
        }

        if (wave4Finished)
        {
            UpdateAfterWave4Movement();
        }
        else
        {
            UpdateWave1ToWave4Movement(state);
        }

        RotateBoss();
        previousState = state;
    }

    private void UpdateWave1ToWave4Movement(GameManager.GameState state)
    {
        bool isWaveOrTurn = IsWaveOrTurn(state);
        if (!isWaveOrTurn)
            return;

        if (IsWave(state))
        {
            float totalWaveSeconds = Mathf.Max(0.01f, gameManager.RemainingPlaySeconds);
            float consumedWaveSeconds = Mathf.Max(0f, GetInitialRemainingPlaySeconds() - totalWaveSeconds);
            elapsedRouteSeconds = Mathf.Max(elapsedRouteSeconds, consumedWaveSeconds);
            lastWaveProgress = Mathf.Clamp01(
                elapsedRouteSeconds / Mathf.Max(0.01f, GetInitialRemainingPlaySeconds()));
        }
        else if (moveDuringTurns)
        {
            elapsedRouteSeconds += Time.fixedDeltaTime;
            lastWaveProgress = Mathf.Clamp01(
                elapsedRouteSeconds / Mathf.Max(0.01f, GetInitialRemainingPlaySeconds()));
        }

        float totalBeforeBonus = Mathf.Max(0.01f, GetInitialRemainingPlaySeconds());
        float progressAtWave4End = totalBeforeBonus /
            (totalBeforeBonus + Mathf.Max(0f, movementSecondsAfterWave4));

        calculatedProgress = useManualProgress
            ? manualProgress
            : Mathf.Clamp01(lastWaveProgress) * progressAtWave4End;

        MoveToRoutePosition(calculatedProgress);
    }

    private void UpdateAfterWave4Movement()
    {
        elapsedAfterWave4 = Mathf.Min(
            movementSecondsAfterWave4,
            elapsedAfterWave4 + Time.fixedDeltaTime);

        float bonusProgress = movementSecondsAfterWave4 <= Mathf.Epsilon
            ? 1f
            : elapsedAfterWave4 / movementSecondsAfterWave4;

        float totalBeforeBonus = Mathf.Max(0.01f, GetInitialRemainingPlaySeconds());
        float progressAtWave4End = totalBeforeBonus /
            (totalBeforeBonus + Mathf.Max(0f, movementSecondsAfterWave4));

        calculatedProgress = useManualProgress
            ? manualProgress
            : Mathf.Lerp(progressAtWave4End, 1f, bonusProgress);

        MoveToRoutePosition(calculatedProgress);
    }

    private float initialRemainingPlaySeconds;

    private float GetInitialRemainingPlaySeconds()
    {
        return Mathf.Max(0.01f, initialRemainingPlaySeconds);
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
        lastWaveProgress = 0f;
        previousState = gameManager != null ? gameManager.CurrentState : GameManager.GameState.None;

        SelectRandomRoute();
        GenerateRandomRelativeRoute();
        SelectRandomAngularVelocity();
        CalculateFullSessionWorldRoute();

        initialRemainingPlaySeconds = gameManager != null
            ? Mathf.Max(0.01f, gameManager.RemainingPlaySeconds)
            : 0.01f;

        if (!hasCalculatedWorldRoute)
            return;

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
        selectedRouteType = keepInCamera2Screen
            ? BossRouteType.Camera2
            : Random.value < 0.5f ? BossRouteType.Camera1 : BossRouteType.Camera2;
        hasSelectedRoute = true;
    }

    private Vector3 RandomRelative()
    {
        float z = Random.Range(relativeZRange.x, relativeZRange.y);
        Camera selectedCamera = SelectedCamera();

        if (keepInCamera2Screen && selectedCamera != null)
        {
            float halfHeight = Mathf.Tan(
                selectedCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * z * screenMargin;
            float halfWidth = halfHeight * selectedCamera.aspect;
            return new Vector3(
                Random.Range(-halfWidth, halfWidth),
                Random.Range(-halfHeight, halfHeight),
                z);
        }

        return new Vector3(
            Random.Range(relativeXRange.x, relativeXRange.y),
            Random.Range(relativeYRange.x, relativeYRange.y),
            z);
    }

    private void GenerateRandomRelativeRoute()
    {
        startRelativePosition = RandomRelative();
        endRelativePosition = startRelativePosition;

        for (int i = 0; i < 64; i++)
        {
            endRelativePosition = RandomRelative();
            if (Vector3.Distance(startRelativePosition, endRelativePosition) >= minimumRelativeRouteLength)
                break;
        }
    }

    private Camera SelectedCamera()
    {
        return selectedRouteType == BossRouteType.Camera1 ? camera1 : camera2;
    }

    private void CalculateFullSessionWorldRoute()
    {
        if (!hasSelectedRoute)
            SelectRandomRoute();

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
        float turnRadius = gameManager.TurnRadius;

        // WAVE1開始時のCamera Parent姿勢。
        Vector3 wave1StartPosition = origin;
        Quaternion wave1StartRotation = GetRouteBaseRotation();

        // WAVE4終了時のCamera Parent姿勢。
        Vector3 wave4EndPosition = new Vector3(
            origin.x + turnRadius,
            origin.y,
            origin.z - turnRadius);
        Quaternion wave4EndRotation = GetRouteBaseRotation() * Quaternion.Euler(0f, 270f, 0f);

        Matrix4x4 cameraRelativeToParent =
            gameManager.CameraParent.worldToLocalMatrix * selectedCamera.transform.localToWorldMatrix;

        Matrix4x4 startCameraMatrix =
            Matrix4x4.TRS(wave1StartPosition, wave1StartRotation, Vector3.one) * cameraRelativeToParent;
        Matrix4x4 endCameraMatrix =
            Matrix4x4.TRS(wave4EndPosition, wave4EndRotation, Vector3.one) * cameraRelativeToParent;

        startWorldPosition = startCameraMatrix.MultiplyPoint3x4(startRelativePosition);
        endWorldPosition = endCameraMatrix.MultiplyPoint3x4(endRelativePosition);

        float duration = Mathf.Max(
            0.01f,
            gameManager.RemainingPlaySeconds + movementSecondsAfterWave4);
        worldVelocity = (endWorldPosition - startWorldPosition) / duration;
        hasCalculatedWorldRoute = true;
    }

    private Quaternion GetRouteBaseRotation()
    {
        if (gameManager == null || gameManager.CameraParent == null)
            return Quaternion.identity;

        switch (gameManager.CurrentState)
        {
            case GameManager.GameState.Wave2:
                return gameManager.CameraParent.rotation * Quaternion.Inverse(Quaternion.Euler(0f, 90f, 0f));
            case GameManager.GameState.Wave3:
                return gameManager.CameraParent.rotation * Quaternion.Inverse(Quaternion.Euler(0f, 180f, 0f));
            case GameManager.GameState.Wave4:
            case GameManager.GameState.ReturningToResult:
            case GameManager.GameState.CameraDescending:
            case GameManager.GameState.Result:
                return gameManager.CameraParent.rotation * Quaternion.Inverse(Quaternion.Euler(0f, 270f, 0f));
            default:
                return gameManager.CameraParent.rotation;
        }
    }

    private void MoveToRoutePosition(float progress)
    {
        if (!hasCalculatedWorldRoute)
            return;

        Vector3 position = Vector3.LerpUnclamped(
            startWorldPosition,
            endWorldPosition,
            progress);

        if (body != null)
            body.MovePosition(position);
        else
            transform.position = position;
    }

    private void RotateBoss()
    {
        Quaternion rotationStep = Quaternion.Euler(selectedAngularVelocity * Time.fixedDeltaTime);
        if (body != null)
            body.MoveRotation(body.rotation * rotationStep);
        else
            transform.rotation *= rotationStep;
    }

    private void SelectRandomAngularVelocity()
    {
        selectedAngularVelocity = new Vector3(
            Random.Range(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Random.Range(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Random.Range(minimumAngularVelocity.z, maximumAngularVelocity.z));
    }

    private static bool IsWave(GameManager.GameState state)
    {
        return state == GameManager.GameState.Wave1 ||
               state == GameManager.GameState.Wave2 ||
               state == GameManager.GameState.Wave3 ||
               state == GameManager.GameState.Wave4;
    }

    private static bool IsWaveOrTurn(GameManager.GameState state)
    {
        return IsWave(state) ||
               state == GameManager.GameState.TurningToWave2 ||
               state == GameManager.GameState.TurningToWave3 ||
               state == GameManager.GameState.TurningToWave4;
    }

    public override void ReceiveDamage(int damage, Bullet attacker)
    {
        if (isDead || damage <= 0)
            return;

        int before = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        int units = before / 10 - currentHealth / 10;

        if (attacker != null && units > 0)
            attacker.AddScoreToOwner(units * damageScoreMultiplier);

        if (currentHealth <= 0)
            Die(attacker);
    }

    protected override void Die(Bullet attacker)
    {
        if (isDead)
            return;

        isDead = true;
        currentHealth = 0;

        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        if (attacker != null)
        {
            attacker.AddScoreToOwner(defeatBonusScore);
            attacker.ApplyDefeatedEnemyEffect(effectId, hitKind);
        }

        SpawnDefeatedPrefabs();

        // リスタート時に同じBossを再利用するため、Boss本体はDestroyしない。
        // 撃破後も表示状態は変更しない。
    }

    public void ResetForSession()
    {
        InitializeRouteForSession();
    }

    private void SpawnDefeatedPrefabs()
    {
        if (defeatedSpawnEntries == null)
            return;

        Vector3 center = GetSpawnCenter();

        foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
        {
            if (entry == null || entry.prefab == null || entry.count <= 0)
                continue;

            for (int i = 0; i < entry.count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                GameObject spawned = Instantiate(
                    entry.prefab,
                    center + direction * Random.Range(0f, defeatedSpawnRadius),
                    Random.rotation,
                    defeatedSpawnParent);

                Rigidbody spawnedBody =
                    spawned.GetComponent<Rigidbody>() ?? spawned.GetComponentInChildren<Rigidbody>();

                if (spawnedBody != null)
                {
                    if (spawnedBody.isKinematic)
                        spawnedBody.isKinematic = false;

                    spawnedBody.linearVelocity =
                        direction * Random.Range(0f, defeatedSpawnMaximumSpeed);
                }
            }
        }
    }

    private Vector3 GetSpawnCenter()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(false);
        bool found = false;
        Bounds bounds = default;

        foreach (Collider currentCollider in colliders)
        {
            if (currentCollider == null ||
                !currentCollider.enabled ||
                !currentCollider.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!found)
            {
                bounds = currentCollider.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(currentCollider.bounds);
            }
        }

        return found ? bounds.center : transform.position;
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        Normalize(ref relativeXRange);
        Normalize(ref relativeYRange);
        Normalize(ref relativeZRange);
        minimumRelativeRouteLength = Mathf.Max(0f, minimumRelativeRouteLength);
        movementSecondsAfterWave4 = Mathf.Max(0f, movementSecondsAfterWave4);
        damageScoreMultiplier = Mathf.Max(0, damageScoreMultiplier);
        defeatBonusScore = Mathf.Max(0, defeatBonusScore);
        defeatedSpawnRadius = Mathf.Max(0f, defeatedSpawnRadius);
        defeatedSpawnMaximumSpeed = Mathf.Max(0f, defeatedSpawnMaximumSpeed);

        Vector3 minimum = Vector3.Min(minimumAngularVelocity, maximumAngularVelocity);
        Vector3 maximum = Vector3.Max(minimumAngularVelocity, maximumAngularVelocity);
        minimumAngularVelocity = minimum;
        maximumAngularVelocity = maximum;

        if (defeatedSpawnEntries != null)
        {
            foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
            {
                if (entry != null)
                    entry.count = Mathf.Max(0, entry.count);
            }
        }
    }

    private static void Normalize(ref Vector2 range)
    {
        if (range.x > range.y)
            range = new Vector2(range.y, range.x);
    }
}
