using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    private class WeightedEnemyPrefab
    {
        [SerializeField] private Enemy prefab;
        [SerializeField, Min(0)] private int weight = 1;
        public Enemy Prefab => prefab;
        public int Weight => weight;
    }

    [System.Serializable]
    private class DistanceSpawnSettings
    {
        [Header("距離和 <= 3d")] [Min(0)] public int within1_5dCount = 20;
        [Header("3d < 距離和 <= 6d")] [Min(0)] public int from1_5dTo3dCount;
        [Header("6d < 距離和 <= 10d")] [Min(0)] public int from3dTo5dCount;
        [Header("10d < 距離和 <= 20d")] [Min(0)] public int from5dTo10dCount = 10;
        [Header("20d < 距離和 <= 40d")] [Min(0)] public int from10dTo20dCount;
    }

    [System.Serializable]
    private class WaveSpawnSettings
    {
        [Header("このWAVE固有のプレハブと重み")]
        public List<WeightedEnemyPrefab> enemyPrefabs = new List<WeightedEnemyPrefab>();
        [Header("距離段階ごとの生成数")]
        public DistanceSpawnSettings spawnCounts = new DistanceSpawnSettings();
        [Header("初速")]
        [Min(0f)] public float minimumSpeed = 1f;
        [Min(0f)] public float maximumSpeed = 5f;
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Transform enemysParent;

    [Header("全WAVE共通のプレハブと重み")]
    [Tooltip("各WAVEの固有リストと合算して、設定された重みに従って抽選します。")]
    [SerializeField] private List<WeightedEnemyPrefab> commonEnemyPrefabs = new List<WeightedEnemyPrefab>();

    [Header("生成直後の速度倍率")]
    [SerializeField, Min(0f)] private float initialSpeedMultiplier = 0.2f;

    [Header("WAVE別設定")]
    [SerializeField] private WaveSpawnSettings wave1 = new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave2 = new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave3 = new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave4 = new WaveSpawnSettings();

    [Header("最初の3旋回区間の敵")]
    [Tooltip("TURN1からTURN3を合わせた合計生成数です。")]
    [SerializeField, Min(0)] private int turningEnemySpawnCount = 30;
    [Tooltip("旋回経路上の点から、この半径の球内部へ生成します。")]
    [SerializeField, Min(0f)] private float turningEnemySpawnRadius = 200f;
    [Tooltip("最初の3旋回区間で共通して使用する重み付きプレハブ一覧です。")]
    [SerializeField] private List<WeightedEnemyPrefab> turningEnemyPrefabs = new List<WeightedEnemyPrefab>();
    [Header("旋回区間の敵の初速")]
    [SerializeField, Min(0f)] private float turningEnemyMinimumSpeed = 1f;
    [SerializeField, Min(0f)] private float turningEnemyMaximumSpeed = 5f;

    [Header("ボーナスステージ(最後の旋回区間)の敵")]
    [Tooltip("最後の旋回区間に追加で生成する数です。")]
    [SerializeField, Min(0)] private int bonusStageEnemySpawnCount = 80;
    [Tooltip("最後の旋回区間の経路上の点から、この半径の球内部へ生成します。")]
    [SerializeField, Min(0f)] private float bonusStageSpawnRadius = 200f;
    [Tooltip("最後の旋回区間に生成する重み付きプレハブ一覧です。大きくて当てやすいデブリを入れます。")]
    [SerializeField] private List<WeightedEnemyPrefab> bonusStageEnemyPrefabs = new List<WeightedEnemyPrefab>();
    [Tooltip("WAVEの敵のうち、最後の旋回区間からこの距離以内に出るものを間引きの対象にします。")]
    [SerializeField, Min(0f)] private float bonusStageThinningDistance = 300f;
    [Tooltip("間引きの対象のうち、生成しない割合です。エレメンタリオと、ボーナスステージ用一覧に入っているプレハブは間引きません。")]
    [SerializeField, Range(0f, 1f)] private float bonusStageThinningRatio = 0.7f;

    private bool hasSpawned;

    // ゲーム開始前に生成した敵は、待機中にルートから流れていかないよう止めておき、開始時に初速を与える。
    private readonly List<(Rigidbody body, Vector3 velocity)> frozenEnemies = new List<(Rigidbody, Vector3)>();

    private void Awake()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (enemysParent == null)
        {
            GameObject enemysObject = GameObject.Find("Enemys");
            enemysParent = enemysObject != null ? enemysObject.transform : transform;
        }
    }

    private void Start() => SpawnAllEnemies();

    public void RespawnAllEnemies()
    {
        hasSpawned = false;
        frozenEnemies.Clear();
        SpawnAllEnemies();
    }

    public void SpawnAllEnemies()
    {
        if (hasSpawned || gameManager == null) return;
        hasSpawned = true;

        Vector3 origin = gameManager.RouteOrigin;
        float r = gameManager.TurnRadius;
        float l13 = gameManager.Wave1And3Distance;
        float l24 = gameManager.Wave2And4Distance;
        Vector3 wave1OriginalStart = origin;
        Vector3 wave1End = origin + new Vector3(0f, 0f, l13);
        Vector3 wave1SpawnStart = Vector3.Lerp(wave1OriginalStart, wave1End, 0.5f);

        SpawnWave("WAVE1", wave1, wave1SpawnStart, wave1End);
        SpawnWave("WAVE2", wave2, origin + new Vector3(r, 0f, l13 + r), origin + new Vector3(r + l24, 0f, l13 + r));
        SpawnWave("WAVE3", wave3, origin + new Vector3(2f * r + l24, 0f, l13), origin + new Vector3(2f * r + l24, 0f, 0f));
        SpawnWave("WAVE4", wave4, origin + new Vector3(r + l24, 0f, -r), origin + new Vector3(r, 0f, -r));

        SpawnTurningEnemies();
        SpawnBonusStageEnemies();
    }

    // 最後の旋回区間(ReturningToResult)。中心(r, 0)のまわりを-90度から-180度まで回る
    private const float BonusStageStartAngle = -90f;
    private const float BonusStageEndAngle = -180f;

    private Vector3 BonusStageCenter =>
        gameManager.RouteOrigin + new Vector3(gameManager.TurnRadius, 0f, 0f);

    private void SpawnBonusStageEnemies()
    {
        if (bonusStageEnemySpawnCount <= 0) return;
        int totalWeight = GetTotalWeight(bonusStageEnemyPrefabs);
        if (totalWeight <= 0)
        {
            Debug.LogWarning("ボーナスステージ用リストに、重みが1以上の有効なEnemyプレハブがありません。", this);
            return;
        }

        int generatedCount = 0;
        for (int i = 0; i < bonusStageEnemySpawnCount; i++)
        {
            int randomValue = Random.Range(0, totalWeight);
            Enemy prefab = TrySelectPrefab(bonusStageEnemyPrefabs, ref randomValue);
            if (prefab == null) continue;

            float angle = Mathf.Lerp(BonusStageStartAngle, BonusStageEndAngle, Random.value) * Mathf.Deg2Rad;
            Vector3 routePoint = BonusStageCenter + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * gameManager.TurnRadius;
            Enemy enemy = SpawnTurningEnemy(routePoint + Random.insideUnitSphere * bonusStageSpawnRadius, prefab);
            if (enemy == null) continue;

            generatedCount++;
            enemy.name = $"BONUS_{generatedCount}_{enemy.name}";
        }

        Debug.Log($"ボーナスステージの周辺に敵を{generatedCount}/{bonusStageEnemySpawnCount}体生成しました。", this);
    }

    // ボーナスステージの近くに出る、小さくて当てにくいWAVEの敵を間引く
    private bool ShouldThinOutForBonusStage(Enemy prefab, Vector3 position)
    {
        if (bonusStageThinningRatio <= 0f || prefab == null || prefab.EffectId > 0) return false;
        if (IsInList(bonusStageEnemyPrefabs, prefab)) return false;
        if (DistanceToBonusStageRoute(position) > bonusStageThinningDistance) return false;
        return Random.value < bonusStageThinningRatio;
    }

    private float DistanceToBonusStageRoute(Vector3 position)
    {
        Vector3 center = BonusStageCenter;
        Vector3 offset = position - center;
        float angle = Mathf.Atan2(offset.z, offset.x) * Mathf.Rad2Deg;
        // 経路は-180度〜-90度なので、+180度(=-180度)付近も含めて範囲に収める
        if (angle > 0f) angle -= 360f;
        angle = Mathf.Clamp(angle, BonusStageEndAngle, BonusStageStartAngle) * Mathf.Deg2Rad;
        Vector3 nearest = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * gameManager.TurnRadius;
        return Vector3.Distance(position, nearest);
    }

    private static bool IsInList(List<WeightedEnemyPrefab> prefabs, Enemy prefab)
    {
        if (prefabs == null) return false;
        foreach (WeightedEnemyPrefab entry in prefabs)
            if (entry != null && entry.Prefab == prefab) return true;
        return false;
    }

    private void SpawnTurningEnemies()
    {
        int totalWeight = GetTotalWeight(turningEnemyPrefabs);
        if (turningEnemySpawnCount <= 0) return;
        if (totalWeight <= 0)
        {
            Debug.LogWarning("旋回区間用リストに、重みが1以上の有効なEnemyプレハブがありません。", this);
            return;
        }

        int generatedCount = 0;
        for (int i = 0; i < turningEnemySpawnCount; i++)
        {
            int randomValue = Random.Range(0, totalWeight);
            Enemy prefab = TrySelectPrefab(turningEnemyPrefabs, ref randomValue);
            if (prefab == null) continue;

            Vector3 routePoint = GetRandomPointOnFirstThreeTurns();
            Vector3 spawnPosition = routePoint + Random.insideUnitSphere * turningEnemySpawnRadius;
            Enemy enemy = SpawnTurningEnemy(spawnPosition, prefab);
            if (enemy == null) continue;

            generatedCount++;
            enemy.name = $"TURN_{generatedCount}_{enemy.name}";
        }

        Debug.Log($"最初の3旋回区間の周辺に敵を{generatedCount}/{turningEnemySpawnCount}体生成しました。", this);
    }

    private Vector3 GetRandomPointOnFirstThreeTurns()
    {
        Vector3 origin = gameManager.RouteOrigin;
        float r = gameManager.TurnRadius;
        float l13 = gameManager.Wave1And3Distance;
        float l24 = gameManager.Wave2And4Distance;
        int section = Random.Range(0, 3);
        Vector2 center;
        float startAngle;

        switch (section)
        {
            case 0:
                center = new Vector2(r, l13);
                startAngle = 180f;
                break;
            case 1:
                center = new Vector2(r + l24, l13);
                startAngle = 90f;
                break;
            default:
                center = new Vector2(r + l24, 0f);
                startAngle = 0f;
                break;
        }

        float progress = Random.value;
        float angle = (startAngle - 90f * progress) * Mathf.Deg2Rad;
        Vector2 localPoint = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
        return origin + new Vector3(localPoint.x, 0f, localPoint.y);
    }

    private Enemy SpawnTurningEnemy(Vector3 spawnPosition, Enemy prefab)
    {
        if (prefab == null) return null;
        Quaternion randomRotation = Random.rotationUniform;
        Enemy enemy = Instantiate(prefab, spawnPosition, randomRotation, enemysParent);
        Rigidbody body = enemy.GetComponent<Rigidbody>();
        if (body != null)
        {
            float min = Mathf.Min(turningEnemyMinimumSpeed, turningEnemyMaximumSpeed);
            float max = Mathf.Max(turningEnemyMinimumSpeed, turningEnemyMaximumSpeed);
            Vector3 direction = Random.onUnitSphere;
            if (direction.sqrMagnitude <= Mathf.Epsilon) direction = Vector3.forward;
            SetInitialVelocity(body, direction.normalized * Random.Range(min, max) * initialSpeedMultiplier);
            body.angularVelocity = Vector3.zero;
        }
        return enemy;
    }

    private void SpawnWave(string waveName, WaveSpawnSettings settings, Vector3 worldStart, Vector3 worldEnd)
    {
        if (settings == null || settings.spawnCounts == null) return;
        if (!HasValidPrefab(settings))
        {
            Debug.LogWarning($"{waveName}には、WAVE固有リストと共通リストのどちらにも重みが1以上の有効なEnemyプレハブがありません。", this);
            return;
        }

        float d = Vector3.Distance(worldStart, worldEnd);
        DistanceSpawnSettings c = settings.spawnCounts;
        SpawnDistanceBand(waveName, settings, c.within1_5dCount, worldStart, worldEnd, d, 1f, 3f, "0_to_3d");
        SpawnDistanceBand(waveName, settings, c.from1_5dTo3dCount, worldStart, worldEnd, d, 3f, 6f, "3d_to_6d");
        SpawnDistanceBand(waveName, settings, c.from3dTo5dCount, worldStart, worldEnd, d, 6f, 10f, "6d_to_10d");
        SpawnDistanceBand(waveName, settings, c.from5dTo10dCount, worldStart, worldEnd, d, 10f, 20f, "10d_to_20d");
        SpawnDistanceBand(waveName, settings, c.from10dTo20dCount, worldStart, worldEnd, d, 20f, 40f, "20d_to_40d");
    }

    private void SpawnDistanceBand(string waveName, WaveSpawnSettings settings, int spawnCount, Vector3 start, Vector3 end, float routeDistance, float minimumMultiplier, float maximumMultiplier, string bandName)
    {
        if (spawnCount <= 0) return;
        float minimumDistanceSum = routeDistance * minimumMultiplier;
        float maximumDistanceSum = routeDistance * maximumMultiplier;
        int generatedCount = 0;
        int thinnedCount = 0;

        for (int i = 0; i < spawnCount; i++)
        {
            if (!TryGetSpawnPositionInBand(start, end, minimumDistanceSum, maximumDistanceSum, out Vector3 position))
            {
                Debug.LogWarning($"{waveName} {bandName}: {i + 1}体目の生成位置を決定できませんでした。", this);
                continue;
            }
            Enemy prefab = GetRandomPrefabByWeight(settings);
            if (ShouldThinOutForBonusStage(prefab, position))
            {
                thinnedCount++;
                continue;
            }
            Enemy enemy = SpawnEnemy(settings, position, prefab);
            if (enemy == null) continue;
            generatedCount++;
            enemy.name = $"{waveName}_{bandName}_{generatedCount}_{enemy.name}";
        }
        Debug.Log($"{waveName} {bandName}: {generatedCount}/{spawnCount}体生成(ボーナスステージ付近で{thinnedCount}体間引き)", this);
    }

    private bool TryGetSpawnPositionInBand(Vector3 start, Vector3 end, float minimumDistanceSum, float maximumDistanceSum, out Vector3 spawnPosition)
    {
        Vector3 axis = end - start;
        float routeDistance = axis.magnitude;
        if (routeDistance <= Mathf.Epsilon)
        {
            spawnPosition = start;
            return minimumDistanceSum <= 0f;
        }

        float major = maximumDistanceSum * 0.5f;
        float focal = routeDistance * 0.5f;
        if (major < focal) { spawnPosition = Vector3.zero; return false; }
        float minor = Mathf.Sqrt(Mathf.Max(0f, major * major - focal * focal));
        Vector3 center = (start + end) * 0.5f;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.right, axis.normalized);

        for (int attempt = 0; attempt < 1000; attempt++)
        {
            Vector3 u = Random.insideUnitSphere;
            Vector3 candidate = center + rotation * new Vector3(u.x * major, u.y * minor, u.z * minor);
            float sum = Vector3.Distance(candidate, start) + Vector3.Distance(candidate, end);
            bool lowerOk = minimumDistanceSum <= routeDistance || sum > minimumDistanceSum;
            if (lowerOk && sum <= maximumDistanceSum) { spawnPosition = candidate; return true; }
        }
        spawnPosition = Vector3.zero;
        return false;
    }

    private Enemy SpawnEnemy(WaveSpawnSettings settings, Vector3 spawnPosition, Enemy selectedPrefab = null)
    {
        Enemy prefab = selectedPrefab != null ? selectedPrefab : GetRandomPrefabByWeight(settings);
        if (prefab == null) return null;
        Vector3 direction = Random.onUnitSphere;
        if (direction.sqrMagnitude <= Mathf.Epsilon) direction = Vector3.forward;
        float min = Mathf.Min(settings.minimumSpeed, settings.maximumSpeed);
        float max = Mathf.Max(settings.minimumSpeed, settings.maximumSpeed);
        Enemy enemy = Instantiate(prefab, spawnPosition, Quaternion.LookRotation(direction), enemysParent);
        Rigidbody body = enemy.GetComponent<Rigidbody>();
        if (body != null)
        {
            SetInitialVelocity(body, direction * Random.Range(min, max) * initialSpeedMultiplier);
            body.angularVelocity = Vector3.zero;
        }
        return enemy;
    }

    private void SetInitialVelocity(Rigidbody body, Vector3 velocity)
    {
        if (gameManager != null && gameManager.IsPlaying)
        {
            body.linearVelocity = velocity;
            return;
        }

        body.linearVelocity = Vector3.zero;
        if (velocity != Vector3.zero) frozenEnemies.Add((body, velocity));
    }

    // ゲーム開始時にGameManagerから呼ばれ、止めておいた敵に初速を与える。
    public void ReleaseFrozenEnemies()
    {
        foreach ((Rigidbody body, Vector3 velocity) in frozenEnemies)
            if (body != null) body.linearVelocity = velocity;
        frozenEnemies.Clear();
    }

    private bool HasValidPrefab(WaveSpawnSettings settings) =>
        HasValidPrefabInList(settings.enemyPrefabs) || HasValidPrefabInList(commonEnemyPrefabs);

    private static bool HasValidPrefabInList(List<WeightedEnemyPrefab> prefabs)
    {
        if (prefabs == null) return false;
        foreach (WeightedEnemyPrefab entry in prefabs) if (IsValidEntry(entry)) return true;
        return false;
    }

    private Enemy GetRandomPrefabByWeight(WaveSpawnSettings settings)
    {
        int total = GetTotalWeight(settings.enemyPrefabs) + GetTotalWeight(commonEnemyPrefabs);
        if (total <= 0) return null;
        int value = Random.Range(0, total);
        Enemy selected = TrySelectPrefab(settings.enemyPrefabs, ref value);
        return selected != null ? selected : TrySelectPrefab(commonEnemyPrefabs, ref value);
    }

    private static int GetTotalWeight(List<WeightedEnemyPrefab> prefabs)
    {
        if (prefabs == null) return 0;
        int total = 0;
        foreach (WeightedEnemyPrefab entry in prefabs) if (IsValidEntry(entry)) total += entry.Weight;
        return total;
    }

    private static Enemy TrySelectPrefab(List<WeightedEnemyPrefab> prefabs, ref int randomValue)
    {
        if (prefabs == null) return null;
        foreach (WeightedEnemyPrefab entry in prefabs)
        {
            if (!IsValidEntry(entry)) continue;
            if (randomValue < entry.Weight) return entry.Prefab;
            randomValue -= entry.Weight;
        }
        return null;
    }

    private static bool IsValidEntry(WeightedEnemyPrefab entry) =>
        entry != null && entry.Prefab != null && entry.Weight > 0;

    private void OnValidate()
    {
        initialSpeedMultiplier = Mathf.Max(0f, initialSpeedMultiplier);
        turningEnemySpawnCount = Mathf.Max(0, turningEnemySpawnCount);
        turningEnemySpawnRadius = Mathf.Max(0f, turningEnemySpawnRadius);
        turningEnemyMinimumSpeed = Mathf.Max(0f, turningEnemyMinimumSpeed);
        turningEnemyMaximumSpeed = Mathf.Max(0f, turningEnemyMaximumSpeed);
    }
}
