using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Boss : Enemy
{
    public enum BossRouteType
    {
        Camera1 = 0,
        Camera2 = 1
    }

    [System.Serializable]
    public class DefeatedSpawnEntry
    {
        [Tooltip("撃破時に生成するプレハブ")]
        public GameObject prefab;

        [Tooltip("このプレハブを生成する数")]
        [Min(0)] public int count = 1;
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Camera camera1;
    [SerializeField] private Camera camera2;

    [Header("軌道選択")]
    [SerializeField] private BossRouteType selectedRouteType;
    [SerializeField] private bool hasSelectedRoute;

    [Header("Camera 1基準の相対座標範囲")]
    [SerializeField] private Vector2 relativeXRange = new Vector2(-80f, 80f);
    [SerializeField] private Vector2 relativeYRange = new Vector2(-30f, 30f);
    [SerializeField] private Vector2 relativeZRange = new Vector2(100f, 200f);

    [Tooltip("開始相対位置と終了相対位置の最低距離")]
    [SerializeField, Min(0f)] private float minimumRelativeRouteLength = 40f;

    [Header("生成時に決定された相対座標")]
    [SerializeField] private Vector3 startRelativePosition;
    [SerializeField] private Vector3 endRelativePosition;

    [Header("WAVE4設定")]
    [Tooltip("GameManagerのWAVE4時間と同じ値にしてください。")]
    [SerializeField, Min(0.01f)] private float wave4Duration = 30f;

    [Tooltip("オンの場合、自動時間計算ではなく手動進行割合を使用します。")]
    [SerializeField] private bool useManualProgress;

    [Tooltip("0=WAVE4開始、1=WAVE4終了。負数はWAVE4開始前です。")]
    [SerializeField, Range(-20f, 1f)] private float manualProgress;

    [Header("確定済みワールド直線")]
    [Tooltip("WAVE4開始時に条件を満たす固定ワールド座標")]
    [SerializeField] private Vector3 startWorldPosition;

    [Tooltip("WAVE4終了時に条件を満たす固定ワールド座標")]
    [SerializeField] private Vector3 endWorldPosition;

    [Tooltip("ワールド座標上の一定速度")]
    [SerializeField] private Vector3 worldVelocity;

    [Tooltip("現在の直線上の進行割合")]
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

    private Rigidbody cachedRigidbody;
    private Quaternion routeInitialRotation;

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

        cachedRigidbody = GetComponent<Rigidbody>();

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        SelectRandomRoute();
        GenerateRandomRelativeRoute();
        SelectRandomAngularVelocity();
        CalculateFixedWorldRoute();
    }

    private void FixedUpdate()
    {
        if (isDead)
            return;

        if (!hasCalculatedWorldRoute)
            CalculateFixedWorldRoute();

        UpdateLinearWorldMovement();
        UpdateRandomRotation();
    }

    private void SelectRandomRoute()
    {
        selectedRouteType = Random.value < 0.5f
            ? BossRouteType.Camera1
            : BossRouteType.Camera2;

        hasSelectedRoute = true;
    }

    private void GenerateRandomRelativeRoute()
    {
        startRelativePosition = CreateRandomRelativePosition();
        endRelativePosition = startRelativePosition;

        const int maximumAttempts = 64;

        for (int attempt = 0; attempt < maximumAttempts; attempt++)
        {
            Vector3 candidate = CreateRandomRelativePosition();
            endRelativePosition = candidate;

            if (Vector3.Distance(startRelativePosition, candidate) >= minimumRelativeRouteLength)
                break;
        }
    }

    private Vector3 CreateRandomRelativePosition()
    {
        return new Vector3(
            Random.Range(relativeXRange.x, relativeXRange.y),
            Random.Range(relativeYRange.x, relativeYRange.y),
            Random.Range(relativeZRange.x, relativeZRange.y));
    }

    private Camera GetSelectedCamera()
    {
        return selectedRouteType == BossRouteType.Camera1
            ? camera1
            : camera2;
    }

    private void CalculateFixedWorldRoute()
    {
        if (!hasSelectedRoute)
            SelectRandomRoute();

        if (gameManager == null || gameManager.CameraParent == null)
        {
            Debug.LogError("GameManagerまたはCameraParentが設定されていません。", this);
            hasCalculatedWorldRoute = false;
            return;
        }

        Camera selectedCamera = GetSelectedCamera();

        if (selectedCamera == null)
        {
            Debug.LogError($"選択軌道のカメラが設定されていません: {selectedRouteType}", this);
            hasCalculatedWorldRoute = false;
            return;
        }

        routeInitialRotation = EstimateInitialRouteRotation();

        float r = gameManager.TurnRadius;
        Vector3 origin = gameManager.RouteOrigin;

        // GameManager.SetWaveProgress(Wave4, 0/1)と同じ親座標。
        Vector3 wave4StartParentPosition = new Vector3(
            origin.x + r + 30f,
            origin.y,
            origin.z - r);

        Vector3 wave4EndParentPosition = new Vector3(
            origin.x + r,
            origin.y,
            origin.z - r);

        Quaternion wave4ParentRotation =
            routeInitialRotation * Quaternion.Euler(0f, 270f, 0f);

        // CameraのCameraParent基準ローカル姿勢を取得する。
        Matrix4x4 cameraRelativeToParent =
            gameManager.CameraParent.worldToLocalMatrix *
            selectedCamera.transform.localToWorldMatrix;

        Matrix4x4 startParentMatrix = Matrix4x4.TRS(
            wave4StartParentPosition,
            wave4ParentRotation,
            Vector3.one);

        Matrix4x4 endParentMatrix = Matrix4x4.TRS(
            wave4EndParentPosition,
            wave4ParentRotation,
            Vector3.one);

        Matrix4x4 startCameraMatrix =
            startParentMatrix * cameraRelativeToParent;

        Matrix4x4 endCameraMatrix =
            endParentMatrix * cameraRelativeToParent;

        // 条件を満たすWAVE4開始・終了時の固定ワールド座標。
        startWorldPosition =
            startCameraMatrix.MultiplyPoint3x4(startRelativePosition);

        endWorldPosition =
            endCameraMatrix.MultiplyPoint3x4(endRelativePosition);

        worldVelocity =
            (endWorldPosition - startWorldPosition) /
            Mathf.Max(0.01f, wave4Duration);

        hasCalculatedWorldRoute = true;

        Debug.Log(
            $"Boss固定ワールド軌道決定: {selectedRouteType}, " +
            $"StartWorld={startWorldPosition}, " +
            $"EndWorld={endWorldPosition}, " +
            $"Velocity={worldVelocity}",
            this);
    }

    private Quaternion EstimateInitialRouteRotation()
    {
        Quaternion currentRotation = gameManager.CameraParent.rotation;
        float knownYaw;

        switch (gameManager.CurrentState)
        {
            case GameManager.GameState.Wave2:
                knownYaw = 90f;
                break;

            case GameManager.GameState.Wave3:
                knownYaw = 180f;
                break;

            case GameManager.GameState.Wave4:
            case GameManager.GameState.ReturningToResult:
                knownYaw = 270f;
                break;

            case GameManager.GameState.Wave1:
            case GameManager.GameState.BeforeStart:
            case GameManager.GameState.None:
            default:
                knownYaw = 0f;
                break;
        }

        return currentRotation * Quaternion.Inverse(
            Quaternion.Euler(0f, knownYaw, 0f));
    }

    private void UpdateLinearWorldMovement()
    {
        if (!hasCalculatedWorldRoute)
            return;

        calculatedProgress = useManualProgress
            ? manualProgress
            : CalculateAutomaticProgress();

        // 固定した2つのワールド座標だけを補間する。
        // カメラの現在位置は使わないため、ワールド座標上で等速直線運動になる。
        Vector3 targetWorldPosition = Vector3.LerpUnclamped(
            startWorldPosition,
            endWorldPosition,
            calculatedProgress);

        if (cachedRigidbody != null)
            cachedRigidbody.MovePosition(targetWorldPosition);
        else
            transform.position = targetWorldPosition;
    }

    private float CalculateAutomaticProgress()
    {
        if (gameManager == null)
            return manualProgress;

        // WAVE4開始時: TotalRemainingTime == wave4Duration -> 0
        // WAVE4終了時: TotalRemainingTime == 0 -> 1
        // WAVE4以前: 負数となり、同じ直線を同じ速度で逆算できる。
        return 1f - gameManager.TotalRemainingTime /
            Mathf.Max(0.01f, wave4Duration);
    }

    private void SelectRandomAngularVelocity()
    {
        selectedAngularVelocity = new Vector3(
            Random.Range(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Random.Range(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Random.Range(minimumAngularVelocity.z, maximumAngularVelocity.z));
    }

    private void UpdateRandomRotation()
    {
        Quaternion increment = Quaternion.Euler(
            selectedAngularVelocity * Time.fixedDeltaTime);

        if (cachedRigidbody != null)
            cachedRigidbody.MoveRotation(cachedRigidbody.rotation * increment);
        else
            transform.rotation *= increment;
    }

    public override void ReceiveDamage(int damage, Bullet attackerBullet)
    {
        if (isDead || damage <= 0)
            return;

        int healthBeforeDamage = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - damage);

        int crossedHealthUnits =
            healthBeforeDamage / 10 - currentHealth / 10;

        int damageScore = crossedHealthUnits * damageScoreMultiplier;

        if (attackerBullet != null && damageScore > 0)
            attackerBullet.AddScoreToOwner(damageScore);

        if (currentHealth <= 0)
            Die(attackerBullet);
    }

    protected override void Die(Bullet attackerBullet)
    {
        if (isDead)
            return;

        isDead = true;
        currentHealth = 0;

        if (cachedRigidbody != null)
        {
            cachedRigidbody.linearVelocity = Vector3.zero;
            cachedRigidbody.angularVelocity = Vector3.zero;
        }

        if (attackerBullet != null)
        {
            attackerBullet.AddScoreToOwner(defeatBonusScore);
            attackerBullet.ApplyDefeatedEnemyEffect(effectId);
        }

        Debug.Log($"撃破されたBossプレハブ: {gameObject.name}", gameObject);
        SpawnDefeatedPrefabs();
        Destroy(gameObject);
    }

    private void SpawnDefeatedPrefabs()
    {
        if (defeatedSpawnEntries == null)
            return;

        Vector3 spawnCenter = GetSpawnCenter();

        foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
        {
            if (entry == null || entry.prefab == null || entry.count <= 0)
                continue;

            for (int i = 0; i < entry.count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                Vector3 spawnPosition = spawnCenter +
                    direction * Random.Range(0f, defeatedSpawnRadius);

                GameObject spawnedObject = Instantiate(
                    entry.prefab,
                    spawnPosition,
                    Random.rotation,
                    defeatedSpawnParent);

                ApplySpawnVelocity(
                    spawnedObject,
                    direction * Random.Range(0f, defeatedSpawnMaximumSpeed));
            }
        }
    }

    private Vector3 GetSpawnCenter()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(false);
        bool found = false;
        Bounds bounds = default;

        foreach (Collider targetCollider in colliders)
        {
            if (targetCollider == null ||
                !targetCollider.enabled ||
                !targetCollider.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!found)
            {
                bounds = targetCollider.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(targetCollider.bounds);
            }
        }

        return found ? bounds.center : transform.position;
    }

    private void ApplySpawnVelocity(GameObject spawnedObject, Vector3 velocity)
    {
        if (spawnedObject == null)
            return;

        Rigidbody targetRigidbody = spawnedObject.GetComponent<Rigidbody>();

        if (targetRigidbody == null)
            targetRigidbody = spawnedObject.GetComponentInChildren<Rigidbody>();

        if (targetRigidbody == null)
        {
            Debug.LogWarning(
                $"生成したプレハブ『{spawnedObject.name}』にRigidbodyがないため、初速度を設定できません。",
                spawnedObject);
            return;
        }

        if (targetRigidbody.isKinematic)
            targetRigidbody.isKinematic = false;

        targetRigidbody.linearVelocity = velocity;
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        NormalizeRange(ref relativeXRange);
        NormalizeRange(ref relativeYRange);
        NormalizeRange(ref relativeZRange);

        minimumRelativeRouteLength = Mathf.Max(0f, minimumRelativeRouteLength);
        wave4Duration = Mathf.Max(0.01f, wave4Duration);
        damageScoreMultiplier = Mathf.Max(0, damageScoreMultiplier);
        defeatBonusScore = Mathf.Max(0, defeatBonusScore);
        defeatedSpawnRadius = Mathf.Max(0f, defeatedSpawnRadius);
        defeatedSpawnMaximumSpeed = Mathf.Max(0f, defeatedSpawnMaximumSpeed);

        Vector3 minimum = new Vector3(
            Mathf.Min(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Mathf.Min(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Mathf.Min(minimumAngularVelocity.z, maximumAngularVelocity.z));

        Vector3 maximum = new Vector3(
            Mathf.Max(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Mathf.Max(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Mathf.Max(minimumAngularVelocity.z, maximumAngularVelocity.z));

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

    private static void NormalizeRange(ref Vector2 range)
    {
        if (range.x > range.y)
            range = new Vector2(range.y, range.x);
    }
}
