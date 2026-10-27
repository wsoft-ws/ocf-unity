using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Boss : Enemy
{
    public enum BossRouteType
    {
        Camera1RightToLeft = 0,
        Camera1LeftFollow = 1,
        Camera2CenterFollow = 2
    }

    [System.Serializable]
    public class DefeatedSpawnEntry
    {
        [Tooltip("撃破時に生成するプレハブ")]
        public GameObject prefab;

        [Tooltip("このプレハブを生成する数")]
        [Min(0)]
        public int count = 1;
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;

    [Tooltip("進行方向を向いて左側を見るカメラ1。Cameraコンポーネントを直接設定してください。")]
    [SerializeField] private Camera camera1;

    [Tooltip("進行方向を見るカメラ2。Cameraコンポーネントを直接設定してください。")]
    [SerializeField] private Camera camera2;

    [Header("現在選択されている軌道")]
    [Tooltip("生成時に3種類からランダムに選択されます。実行中にInspectorで確認できます。")]
    [SerializeField] private BossRouteType selectedRouteType;

    [SerializeField] private bool hasSelectedRoute;

    [Header("画面内と表示距離")]
    [Tooltip("ボス中心を画面端から離すViewport上の余白。0.05なら各端から5%です。")]
    [SerializeField, Range(0f, 0.49f)] private float viewportMargin = 0.05f;

    [Tooltip("対象カメラからボスまでの距離")]
    [SerializeField, Min(0f)] private float distanceFromCamera = 100f;

    [Tooltip("Near/Far Clip Planeから確保する距離")]
    [SerializeField, Min(0.01f)] private float clipPlaneMargin = 1f;

    [Header("WAVE4の軌道1：カメラ1の右から左")]
    [SerializeField, Range(0f, 1f)] private float route1StartX = 0.90f;
    [SerializeField, Range(0f, 1f)] private float route1EndX = 0.10f;
    [SerializeField, Range(0f, 1f)] private float route1Y = 0.55f;

    [Tooltip("右端から左端まで移動する秒数")]
    [SerializeField, Min(0.01f)] private float route1Duration = 30f;

    [Header("WAVE4の軌道2：カメラ1の左側を維持")]
    [SerializeField, Range(0f, 1f)] private float route2X = 0.20f;
    [SerializeField, Range(0f, 1f)] private float route2Y = 0.50f;

    [Header("WAVE4の軌道3：カメラ2の中央付近を維持")]
    [SerializeField, Range(0f, 1f)] private float route3X = 0.50f;
    [SerializeField, Range(0f, 1f)] private float route3Y = 0.60f;

    [Header("WAVE4開始前の自然な移動")]
    [Tooltip("選択された本番軌道の開始位置周辺で行う横方向の揺れ幅")]
    [SerializeField, Range(0f, 0.4f)] private float waitingHorizontalAmplitude = 0.08f;

    [Tooltip("選択された本番軌道の開始位置周辺で行う縦方向の揺れ幅")]
    [SerializeField, Range(0f, 0.4f)] private float waitingVerticalAmplitude = 0.05f;

    [SerializeField, Min(0f)] private float waitingHorizontalFrequency = 0.13f;
    [SerializeField, Min(0f)] private float waitingVerticalFrequency = 0.09f;

    [Tooltip("TurningToWave4中、本番軌道の開始位置へ寄せる速さ")]
    [SerializeField, Min(0.01f)] private float wave4EntrySmoothTime = 2f;

    [Header("ランダム回転（度/秒）")]
    [SerializeField] private Vector3 minimumAngularVelocity =
        new Vector3(-20f, -20f, -20f);

    [SerializeField] private Vector3 maximumAngularVelocity =
        new Vector3(20f, 20f, 20f);

    [Tooltip("生成時に決定された角速度。実行中にInspectorで確認できます。")]
    [SerializeField] private Vector3 selectedAngularVelocity;

    [Header("ダメージスコア")]
    [Tooltip("A / 10 - B / 10 の値に掛けるスコアa")]
    [SerializeField, Min(0)] private int damageScoreMultiplier = 100;

    [Tooltip("最後にとどめを刺したプレイヤーへ与えるスコアb")]
    [SerializeField, Min(0)] private int defeatBonusScore = 1000;

    [Header("撃破時の生成設定")]
    [Tooltip("生成するプレハブと、それぞれの生成数")]
    [SerializeField] private List<DefeatedSpawnEntry> defeatedSpawnEntries =
        new List<DefeatedSpawnEntry>();

    [Tooltip("生成位置をBoss中心からランダムにずらす最大距離")]
    [SerializeField, Min(0f)] private float defeatedSpawnRadius;

    [Tooltip("生成されたプレハブへ与える最大速度。速度は0からこの値までの範囲でランダムに決まります。")]
    [SerializeField, Min(0f)] private float defeatedSpawnMaximumSpeed = 10f;

    [Tooltip("生成されたプレハブの親。未設定ならシーン直下に生成します。")]
    [SerializeField] private Transform defeatedSpawnParent;

    private Rigidbody cachedRigidbody;
    private float movementTime;
    private float wave4ElapsedTime;
    private bool wasWave4;
    private Vector3 movementVelocity;

    public BossRouteType SelectedRouteType => selectedRouteType;
    public Vector3 SelectedAngularVelocity => selectedAngularVelocity;

    protected override void Awake()
    {
        base.Awake();

        cachedRigidbody = GetComponent<Rigidbody>();

        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        SelectRandomRoute();
        SelectRandomAngularVelocity();
    }

    private void FixedUpdate()
    {
        if (isDead)
            return;

        movementTime += Time.fixedDeltaTime;

        UpdateMovement();
        UpdateRandomRotation();
    }

    private void SelectRandomRoute()
    {
        selectedRouteType = (BossRouteType)Random.Range(0, 3);
        hasSelectedRoute = true;
    }

    private void SelectRandomAngularVelocity()
    {
        selectedAngularVelocity = new Vector3(
            Random.Range(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Random.Range(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Random.Range(minimumAngularVelocity.z, maximumAngularVelocity.z));
    }

    private void UpdateMovement()
    {
        if (!hasSelectedRoute)
            SelectRandomRoute();

        if (gameManager == null)
        {
            MoveAlongWaitingRoute();
            return;
        }

        GameManager.GameState state = gameManager.CurrentState;

        if (state == GameManager.GameState.Wave4)
        {
            if (!wasWave4)
            {
                wave4ElapsedTime = 0f;
                movementVelocity = Vector3.zero;
            }

            wasWave4 = true;
            wave4ElapsedTime += Time.fixedDeltaTime;
            MoveAlongWave4Route();
            return;
        }

        wasWave4 = false;
        wave4ElapsedTime = 0f;

        if (state == GameManager.GameState.TurningToWave4)
            MoveTowardWave4Entry();
        else
            MoveAlongWaitingRoute();
    }

    private void MoveAlongWaitingRoute()
    {
        Camera targetCamera = GetTargetCamera();

        if (targetCamera == null)
            return;

        Vector2 entry = GetWave4EntryViewportPosition();

        float x = entry.x +
            Mathf.Sin(movementTime * Mathf.PI * 2f * waitingHorizontalFrequency) *
            waitingHorizontalAmplitude;

        float y = entry.y +
            Mathf.Sin(
                movementTime * Mathf.PI * 2f * waitingVerticalFrequency +
                Mathf.PI * 0.5f) *
            waitingVerticalAmplitude;

        MoveDirectlyToViewportPosition(targetCamera, new Vector2(x, y));
    }

    private void MoveTowardWave4Entry()
    {
        Camera targetCamera = GetTargetCamera();

        if (targetCamera == null)
            return;

        Vector3 targetPosition = ViewportToSafeWorldPosition(
            targetCamera,
            GetWave4EntryViewportPosition());

        Vector3 currentPosition = cachedRigidbody != null
            ? cachedRigidbody.position
            : transform.position;

        Vector3 nextPosition = Vector3.SmoothDamp(
            currentPosition,
            targetPosition,
            ref movementVelocity,
            wave4EntrySmoothTime,
            Mathf.Infinity,
            Time.fixedDeltaTime);

        nextPosition = ClampWorldPositionToCameraViewport(
            targetCamera,
            nextPosition);

        MoveToWorldPosition(nextPosition);
    }

    private void MoveAlongWave4Route()
    {
        Camera targetCamera = GetTargetCamera();

        if (targetCamera == null)
            return;

        Vector2 viewportPosition;

        switch (selectedRouteType)
        {
            case BossRouteType.Camera1RightToLeft:
                float progress = Mathf.Clamp01(
                    wave4ElapsedTime / Mathf.Max(0.01f, route1Duration));

                float smoothProgress = progress * progress * (3f - 2f * progress);

                viewportPosition = new Vector2(
                    Mathf.Lerp(route1StartX, route1EndX, smoothProgress),
                    route1Y);
                break;

            case BossRouteType.Camera1LeftFollow:
                viewportPosition = new Vector2(route2X, route2Y);
                break;

            case BossRouteType.Camera2CenterFollow:
            default:
                viewportPosition = new Vector2(route3X, route3Y);
                break;
        }

        MoveDirectlyToViewportPosition(targetCamera, viewportPosition);
    }

    private Camera GetTargetCamera()
    {
        switch (selectedRouteType)
        {
            case BossRouteType.Camera1RightToLeft:
            case BossRouteType.Camera1LeftFollow:
                return camera1;

            case BossRouteType.Camera2CenterFollow:
            default:
                return camera2;
        }
    }

    private Vector2 GetWave4EntryViewportPosition()
    {
        switch (selectedRouteType)
        {
            case BossRouteType.Camera1RightToLeft:
                return new Vector2(route1StartX, route1Y);

            case BossRouteType.Camera1LeftFollow:
                return new Vector2(route2X, route2Y);

            case BossRouteType.Camera2CenterFollow:
            default:
                return new Vector2(route3X, route3Y);
        }
    }

    private void MoveDirectlyToViewportPosition(
        Camera targetCamera,
        Vector2 viewportPosition)
    {
        Vector3 targetPosition = ViewportToSafeWorldPosition(
            targetCamera,
            viewportPosition);

        movementVelocity = Vector3.zero;
        MoveToWorldPosition(targetPosition);
    }

    private Vector3 ViewportToSafeWorldPosition(
        Camera targetCamera,
        Vector2 viewportPosition)
    {
        float margin = Mathf.Clamp(viewportMargin, 0f, 0.49f);

        float x = Mathf.Clamp(
            viewportPosition.x,
            margin,
            1f - margin);

        float y = Mathf.Clamp(
            viewportPosition.y,
            margin,
            1f - margin);

        float minimumDistance =
            targetCamera.nearClipPlane + clipPlaneMargin;

        float maximumDistance =
            targetCamera.farClipPlane - clipPlaneMargin;

        if (maximumDistance < minimumDistance)
            maximumDistance = minimumDistance;

        float distance = Mathf.Clamp(
            distanceFromCamera,
            minimumDistance,
            maximumDistance);

        return targetCamera.ViewportToWorldPoint(
            new Vector3(x, y, distance));
    }

    private Vector3 ClampWorldPositionToCameraViewport(
        Camera targetCamera,
        Vector3 worldPosition)
    {
        Vector3 viewportPosition =
            targetCamera.WorldToViewportPoint(worldPosition);

        float minimumDistance =
            targetCamera.nearClipPlane + clipPlaneMargin;

        float maximumDistance =
            targetCamera.farClipPlane - clipPlaneMargin;

        if (maximumDistance < minimumDistance)
            maximumDistance = minimumDistance;

        viewportPosition.z = Mathf.Clamp(
            viewportPosition.z,
            minimumDistance,
            maximumDistance);

        float margin = Mathf.Clamp(viewportMargin, 0f, 0.49f);
        viewportPosition.x = Mathf.Clamp(viewportPosition.x, margin, 1f - margin);
        viewportPosition.y = Mathf.Clamp(viewportPosition.y, margin, 1f - margin);

        return targetCamera.ViewportToWorldPoint(viewportPosition);
    }

    private void MoveToWorldPosition(Vector3 position)
    {
        if (cachedRigidbody != null)
            cachedRigidbody.MovePosition(position);
        else
            transform.position = position;
    }

    private void UpdateRandomRotation()
    {
        Quaternion rotationIncrement = Quaternion.Euler(
            selectedAngularVelocity * Time.fixedDeltaTime);

        if (cachedRigidbody != null)
        {
            cachedRigidbody.MoveRotation(
                cachedRigidbody.rotation * rotationIncrement);
        }
        else
        {
            transform.rotation = transform.rotation * rotationIncrement;
        }
    }

    public override void ReceiveDamage(int damage, Bullet attackerBullet)
    {
        if (isDead || damage <= 0)
            return;

        int healthBeforeDamage = currentHealth;
        int healthAfterDamage = Mathf.Max(0, currentHealth - damage);

        currentHealth = healthAfterDamage;

        int crossedHealthUnits =
            healthBeforeDamage / 10 - healthAfterDamage / 10;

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

        SpawnDefeatedPrefabs();
        Destroy(gameObject);
    }

    private void SpawnDefeatedPrefabs()
    {
        if (defeatedSpawnEntries == null || defeatedSpawnEntries.Count == 0)
            return;

        Vector3 spawnCenter = GetSpawnCenter();
        float maximumSpeed = Mathf.Max(0f, defeatedSpawnMaximumSpeed);
        float maximumRadius = Mathf.Max(0f, defeatedSpawnRadius);

        foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
        {
            if (entry == null || entry.prefab == null || entry.count <= 0)
                continue;

            for (int i = 0; i < entry.count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                float spawnDistance = Random.Range(0f, maximumRadius);
                Vector3 spawnPosition = spawnCenter + direction * spawnDistance;

                GameObject spawnedObject = Instantiate(
                    entry.prefab,
                    spawnPosition,
                    Random.rotation,
                    defeatedSpawnParent);

                float speed = Random.Range(0f, maximumSpeed);
                ApplySpawnVelocity(spawnedObject, direction * speed);
            }
        }
    }

    private Vector3 GetSpawnCenter()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(false);

        if (colliders == null || colliders.Length == 0)
            return transform.position;

        bool hasValidBounds = false;
        Bounds combinedBounds = default;

        foreach (Collider targetCollider in colliders)
        {
            if (targetCollider == null ||
                !targetCollider.enabled ||
                !targetCollider.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!hasValidBounds)
            {
                combinedBounds = targetCollider.bounds;
                hasValidBounds = true;
            }
            else
            {
                combinedBounds.Encapsulate(targetCollider.bounds);
            }
        }

        return hasValidBounds
            ? combinedBounds.center
            : transform.position;
    }

    private void ApplySpawnVelocity(
        GameObject spawnedObject,
        Vector3 velocity)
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

        viewportMargin = Mathf.Clamp(viewportMargin, 0f, 0.49f);
        distanceFromCamera = Mathf.Max(0f, distanceFromCamera);
        clipPlaneMargin = Mathf.Max(0.01f, clipPlaneMargin);
        route1Duration = Mathf.Max(0.01f, route1Duration);
        wave4EntrySmoothTime = Mathf.Max(0.01f, wave4EntrySmoothTime);
        waitingHorizontalFrequency = Mathf.Max(0f, waitingHorizontalFrequency);
        waitingVerticalFrequency = Mathf.Max(0f, waitingVerticalFrequency);
        damageScoreMultiplier = Mathf.Max(0, damageScoreMultiplier);
        defeatBonusScore = Mathf.Max(0, defeatBonusScore);
        defeatedSpawnRadius = Mathf.Max(0f, defeatedSpawnRadius);
        defeatedSpawnMaximumSpeed = Mathf.Max(0f, defeatedSpawnMaximumSpeed);

        Vector3 validatedMinimumAngularVelocity = new Vector3(
            Mathf.Min(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Mathf.Min(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Mathf.Min(minimumAngularVelocity.z, maximumAngularVelocity.z));

        Vector3 validatedMaximumAngularVelocity = new Vector3(
            Mathf.Max(minimumAngularVelocity.x, maximumAngularVelocity.x),
            Mathf.Max(minimumAngularVelocity.y, maximumAngularVelocity.y),
            Mathf.Max(minimumAngularVelocity.z, maximumAngularVelocity.z));

        minimumAngularVelocity = validatedMinimumAngularVelocity;
        maximumAngularVelocity = validatedMaximumAngularVelocity;

        if (defeatedSpawnEntries != null)
        {
            foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
            {
                if (entry != null)
                    entry.count = Mathf.Max(0, entry.count);
            }
        }
    }
}
