using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Boss : Enemy
{
    public enum BossRouteType { Camera1 = 0, Camera2 = 1 }

    [System.Serializable]
    public class DefeatedSpawnEntry
    {
        [Tooltip("撃破時に生成するプレハブ")]
        public GameObject prefab;

        [Tooltip("このプレハブを生成する数")]
        [Min(0)] public int count = 1;
    }

    [Header("参照")]
    [SerializeField] private Camera camera1;
    [SerializeField] private Camera camera2;

    [Header("現在選択されている軌道")]
    [Tooltip("生成時にCamera1またはCamera2からランダムに選択します。")]
    [SerializeField] private BossRouteType selectedRouteType;
    [SerializeField] private bool hasSelectedRoute;

    [Header("WAVE4進行割合")]
    [Tooltip("0=開始相対位置、1=終了相対位置。現在はInspectorから手動設定します。")]
    [SerializeField, Range(0f, 1f)] private float wave4Progress;

    [Tooltip("進行割合にSmoothStepを適用します。軌道は直線のままです。")]
    [SerializeField] private bool smoothWave4Movement;

    [Header("Camera 1用相対軌道")]
    [Tooltip("Camera 1から見た開始位置。X=右、Y=上、Z=前")]
    [SerializeField] private Vector3 camera1StartRelativePosition =
        new Vector3(100f, 0f, 100f);

    [Tooltip("Camera 1から見た終了位置。X=右、Y=上、Z=前")]
    [SerializeField] private Vector3 camera1EndRelativePosition =
        new Vector3(-100f, 0f, 100f);

    [Header("Camera 2用相対軌道")]
    [Tooltip("Camera 2から見た開始位置。X=右、Y=上、Z=前")]
    [SerializeField] private Vector3 camera2StartRelativePosition =
        new Vector3(-50f, 20f, 100f);

    [Tooltip("Camera 2から見た終了位置。X=右、Y=上、Z=前")]
    [SerializeField] private Vector3 camera2EndRelativePosition =
        new Vector3(50f, -20f, 100f);

    [Header("現在の追従状態")]
    [SerializeField] private Vector3 currentRelativePosition;
    [SerializeField] private Vector3 currentTargetWorldPosition;

    [Header("ランダム回転（度/秒）")]
    [SerializeField] private Vector3 minimumAngularVelocity =
        new Vector3(-20f, -20f, -20f);

    [SerializeField] private Vector3 maximumAngularVelocity =
        new Vector3(20f, 20f, 20f);

    [SerializeField] private Vector3 selectedAngularVelocity;

    [Header("ダメージスコア")]
    [SerializeField, Min(0)] private int damageScoreMultiplier = 100;
    [SerializeField, Min(0)] private int defeatBonusScore = 1000;

    [Header("撃破時の生成設定")]
    [SerializeField] private List<DefeatedSpawnEntry> defeatedSpawnEntries =
        new List<DefeatedSpawnEntry>();

    [SerializeField, Min(0f)] private float defeatedSpawnRadius;
    [SerializeField, Min(0f)] private float defeatedSpawnMaximumSpeed = 10f;
    [SerializeField] private Transform defeatedSpawnParent;

    private Rigidbody cachedRigidbody;
    private bool cameraMissingErrorLogged;

    public BossRouteType SelectedRouteType => selectedRouteType;
    public Vector3 SelectedAngularVelocity => selectedAngularVelocity;
    public float Wave4Progress => wave4Progress;
    public Vector3 CurrentRelativePosition => currentRelativePosition;
    public Vector3 CurrentTargetWorldPosition => currentTargetWorldPosition;

    protected override void Awake()
    {
        base.Awake();

        cachedRigidbody = GetComponent<Rigidbody>();

        SelectRandomRoute();
        SelectRandomAngularVelocity();
        UpdateFollowPosition();
    }

    private void FixedUpdate()
    {
        if (isDead)
            return;

        UpdateFollowPosition();
        UpdateRandomRotation();
    }

    private void SelectRandomRoute()
    {
        selectedRouteType = Random.value < 0.5f
            ? BossRouteType.Camera1
            : BossRouteType.Camera2;

        hasSelectedRoute = true;
    }

    public void SetWave4Progress(float progress)
    {
        wave4Progress = Mathf.Clamp01(progress);
    }

    private Camera GetSelectedCamera()
    {
        return selectedRouteType == BossRouteType.Camera1
            ? camera1
            : camera2;
    }

    private void GetSelectedRelativeRoute(
        out Vector3 start,
        out Vector3 end)
    {
        if (selectedRouteType == BossRouteType.Camera1)
        {
            start = camera1StartRelativePosition;
            end = camera1EndRelativePosition;
        }
        else
        {
            start = camera2StartRelativePosition;
            end = camera2EndRelativePosition;
        }
    }

    private void UpdateFollowPosition()
    {
        if (!hasSelectedRoute)
            SelectRandomRoute();

        Camera selectedCamera = GetSelectedCamera();

        if (selectedCamera == null)
        {
            if (!cameraMissingErrorLogged)
            {
                cameraMissingErrorLogged = true;
                Debug.LogError(
                    $"選択された軌道のCameraが設定されていません: {selectedRouteType}",
                    this);
            }

            return;
        }

        cameraMissingErrorLogged = false;

        GetSelectedRelativeRoute(
            out Vector3 start,
            out Vector3 end);

        float progress = Mathf.Clamp01(wave4Progress);

        if (smoothWave4Movement)
            progress = progress * progress * (3f - 2f * progress);

        currentRelativePosition =
            Vector3.LerpUnclamped(start, end, progress);

        currentTargetWorldPosition =
            selectedCamera.transform.TransformPoint(currentRelativePosition);

        MoveToWorldPosition(currentTargetWorldPosition);
    }

    private void MoveToWorldPosition(Vector3 position)
    {
        if (cachedRigidbody != null)
            cachedRigidbody.MovePosition(position);
        else
            transform.position = position;
    }

    private void SelectRandomAngularVelocity()
    {
        selectedAngularVelocity = new Vector3(
            Random.Range(
                minimumAngularVelocity.x,
                maximumAngularVelocity.x),
            Random.Range(
                minimumAngularVelocity.y,
                maximumAngularVelocity.y),
            Random.Range(
                minimumAngularVelocity.z,
                maximumAngularVelocity.z));
    }

    private void UpdateRandomRotation()
    {
        Quaternion increment = Quaternion.Euler(
            selectedAngularVelocity * Time.fixedDeltaTime);

        if (cachedRigidbody != null)
        {
            cachedRigidbody.MoveRotation(
                cachedRigidbody.rotation * increment);
        }
        else
        {
            transform.rotation *= increment;
        }
    }

    public override void ReceiveDamage(
        int damage,
        Bullet attackerBullet)
    {
        if (isDead || damage <= 0)
            return;

        int before = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - damage);

        int crossed = before / 10 - currentHealth / 10;
        int score = crossed * damageScoreMultiplier;

        if (attackerBullet != null && score > 0)
            attackerBullet.AddScoreToOwner(score);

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

        Vector3 center = GetSpawnCenter();

        foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
        {
            if (entry == null || entry.prefab == null || entry.count <= 0)
                continue;

            for (int i = 0; i < entry.count; i++)
            {
                Vector3 direction = Random.onUnitSphere;
                Vector3 position = center +
                    direction * Random.Range(0f, defeatedSpawnRadius);

                GameObject spawned = Instantiate(
                    entry.prefab,
                    position,
                    Random.rotation,
                    defeatedSpawnParent);

                ApplySpawnVelocity(
                    spawned,
                    direction * Random.Range(
                        0f,
                        defeatedSpawnMaximumSpeed));
            }
        }
    }

    private Vector3 GetSpawnCenter()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(false);
        bool found = false;
        Bounds bounds = default;

        foreach (Collider colliderComponent in colliders)
        {
            if (colliderComponent == null ||
                !colliderComponent.enabled ||
                !colliderComponent.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (!found)
            {
                bounds = colliderComponent.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(colliderComponent.bounds);
            }
        }

        return found ? bounds.center : transform.position;
    }

    private void ApplySpawnVelocity(
        GameObject spawned,
        Vector3 velocity)
    {
        if (spawned == null)
            return;

        Rigidbody body = spawned.GetComponent<Rigidbody>();

        if (body == null)
            body = spawned.GetComponentInChildren<Rigidbody>();

        if (body == null)
        {
            Debug.LogWarning(
                $"生成したプレハブ『{spawned.name}』にRigidbodyがないため、初速度を設定できません。",
                spawned);
            return;
        }

        if (body.isKinematic)
            body.isKinematic = false;

        body.linearVelocity = velocity;
    }

    protected override void OnValidate()
    {
        base.OnValidate();

        wave4Progress = Mathf.Clamp01(wave4Progress);
        damageScoreMultiplier = Mathf.Max(0, damageScoreMultiplier);
        defeatBonusScore = Mathf.Max(0, defeatBonusScore);
        defeatedSpawnRadius = Mathf.Max(0f, defeatedSpawnRadius);
        defeatedSpawnMaximumSpeed =
            Mathf.Max(0f, defeatedSpawnMaximumSpeed);

        Vector3 min = new Vector3(
            Mathf.Min(
                minimumAngularVelocity.x,
                maximumAngularVelocity.x),
            Mathf.Min(
                minimumAngularVelocity.y,
                maximumAngularVelocity.y),
            Mathf.Min(
                minimumAngularVelocity.z,
                maximumAngularVelocity.z));

        Vector3 max = new Vector3(
            Mathf.Max(
                minimumAngularVelocity.x,
                maximumAngularVelocity.x),
            Mathf.Max(
                minimumAngularVelocity.y,
                maximumAngularVelocity.y),
            Mathf.Max(
                minimumAngularVelocity.z,
                maximumAngularVelocity.z));

        minimumAngularVelocity = min;
        maximumAngularVelocity = max;

        if (defeatedSpawnEntries == null)
            return;

        foreach (DefeatedSpawnEntry entry in defeatedSpawnEntries)
        {
            if (entry != null)
                entry.count = Mathf.Max(0, entry.count);
        }
    }
}
