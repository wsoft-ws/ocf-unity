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
        [Header("距離和 <= 1.5d")]
        [Min(0)] public int within1_5dCount = 20;

        [Header("1.5d < 距離和 <= 3d")]
        [Min(0)] public int from1_5dTo3dCount;

        [Header("3d < 距離和 <= 5d")]
        [Min(0)] public int from3dTo5dCount;

        [Header("5d < 距離和 <= 10d")]
        [Min(0)] public int from5dTo10dCount = 10;

        [Header("10d < 距離和 <= 20d")]
        [Min(0)] public int from10dTo20dCount;
    }

    [System.Serializable]
    private class WaveSpawnSettings
    {
        [Header("このWAVEで生成するプレハブと重み")]
        public List<WeightedEnemyPrefab> enemyPrefabs =
            new List<WeightedEnemyPrefab>();

        [Header("距離段階ごとの生成数")]
        public DistanceSpawnSettings spawnCounts =
            new DistanceSpawnSettings();

        [Header("初速")]
        [Min(0f)] public float minimumSpeed = 1f;
        [Min(0f)] public float maximumSpeed = 5f;
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Transform enemysParent;

    [Header("生成直後の速度倍率")]
    [SerializeField, Min(0f)] private float initialSpeedMultiplier = 0.2f;

    [Header("WAVE別設定")]
    [SerializeField] private WaveSpawnSettings wave1 =
        new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave2 =
        new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave3 =
        new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave4 =
        new WaveSpawnSettings();

    private bool hasSpawned;

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        if (enemysParent == null)
        {
            GameObject enemysObject = GameObject.Find("Enemys");

            enemysParent = enemysObject != null
                ? enemysObject.transform
                : transform;
        }
    }

    private void Start()
    {
        SpawnAllEnemies();
    }

    public void SpawnAllEnemies()
    {
        if (hasSpawned || gameManager == null)
            return;

        hasSpawned = true;

        Vector3 origin = gameManager.RouteOrigin;
        float r = gameManager.TurnRadius;

        // WAVE1だけは、本来の始点(0, 0)と終点(0, 50)の
        // 中点(0, 25)をスポーン範囲計算上の始点として使用する。
        Vector3 wave1OriginalStart =
            origin + new Vector3(0f, 0f, 0f);
        Vector3 wave1End =
            origin + new Vector3(0f, 0f, 50f);
        Vector3 wave1SpawnStart =
            Vector3.Lerp(wave1OriginalStart, wave1End, 0.5f);

        SpawnWave(
            "WAVE1",
            wave1,
            wave1SpawnStart,
            wave1End);

        SpawnWave(
            "WAVE2",
            wave2,
            origin + new Vector3(r, 0f, 50f + r),
            origin + new Vector3(r + 30f, 0f, 50f + r));

        SpawnWave(
            "WAVE3",
            wave3,
            origin + new Vector3(2f * r + 30f, 0f, 50f),
            origin + new Vector3(2f * r + 30f, 0f, 0f));

        SpawnWave(
            "WAVE4",
            wave4,
            origin + new Vector3(r + 30f, 0f, -r),
            origin + new Vector3(r, 0f, -r));
    }

    private void SpawnWave(
        string waveName,
        WaveSpawnSettings settings,
        Vector3 worldStart,
        Vector3 worldEnd)
    {
        if (settings == null || settings.spawnCounts == null)
            return;

        if (!HasValidPrefab(settings))
        {
            Debug.LogWarning(
                $"{waveName}には重みが1以上の有効なEnemyプレハブがありません。",
                this);
            return;
        }

        float d = Vector3.Distance(worldStart, worldEnd);
        DistanceSpawnSettings counts = settings.spawnCounts;

        SpawnDistanceBand(
            waveName, settings, counts.within1_5dCount,
            worldStart, worldEnd, d,
            1f, 1.5f, "0_to_1.5d");

        SpawnDistanceBand(
            waveName, settings, counts.from1_5dTo3dCount,
            worldStart, worldEnd, d,
            1.5f, 3f, "1.5d_to_3d");

        SpawnDistanceBand(
            waveName, settings, counts.from3dTo5dCount,
            worldStart, worldEnd, d,
            3f, 5f, "3d_to_5d");

        SpawnDistanceBand(
            waveName, settings, counts.from5dTo10dCount,
            worldStart, worldEnd, d,
            5f, 10f, "5d_to_10d");

        SpawnDistanceBand(
            waveName, settings, counts.from10dTo20dCount,
            worldStart, worldEnd, d,
            10f, 20f, "10d_to_20d");
    }

    private void SpawnDistanceBand(
        string waveName,
        WaveSpawnSettings settings,
        int spawnCount,
        Vector3 start,
        Vector3 end,
        float routeDistance,
        float minimumMultiplier,
        float maximumMultiplier,
        string bandName)
    {
        if (spawnCount <= 0)
            return;

        float minimumDistanceSum = routeDistance * minimumMultiplier;
        float maximumDistanceSum = routeDistance * maximumMultiplier;
        int generatedCount = 0;

        for (int i = 0; i < spawnCount; i++)
        {
            if (!TryGetSpawnPositionInBand(
                    start,
                    end,
                    minimumDistanceSum,
                    maximumDistanceSum,
                    out Vector3 spawnPosition))
            {
                Debug.LogWarning(
                    $"{waveName} {bandName}: {i + 1}体目の生成位置を決定できませんでした。",
                    this);
                continue;
            }

            Enemy enemy = SpawnEnemy(settings, spawnPosition);

            if (enemy == null)
                continue;

            generatedCount++;
            enemy.name =
                $"{waveName}_{bandName}_{generatedCount}_{enemy.name}";
        }

        Debug.Log(
            $"{waveName} {bandName}: {generatedCount}/{spawnCount}体生成",
            this);
    }

    private bool TryGetSpawnPositionInBand(
        Vector3 start,
        Vector3 end,
        float minimumDistanceSum,
        float maximumDistanceSum,
        out Vector3 spawnPosition)
    {
        Vector3 axis = end - start;
        float routeDistance = axis.magnitude;

        if (routeDistance <= Mathf.Epsilon)
        {
            spawnPosition = start;
            return minimumDistanceSum <= 0f;
        }

        float maximumSemiMajorAxis = maximumDistanceSum * 0.5f;
        float focalDistance = routeDistance * 0.5f;

        if (maximumSemiMajorAxis < focalDistance)
        {
            spawnPosition = Vector3.zero;
            return false;
        }

        float maximumSemiMinorAxis = Mathf.Sqrt(
            Mathf.Max(
                0f,
                maximumSemiMajorAxis * maximumSemiMajorAxis -
                focalDistance * focalDistance));

        Vector3 center = (start + end) * 0.5f;
        Quaternion rotation = Quaternion.FromToRotation(
            Vector3.right,
            axis.normalized);

        const int maximumAttempts = 1000;

        for (int attempt = 0; attempt < maximumAttempts; attempt++)
        {
            Vector3 unitPoint = Random.insideUnitSphere;
            Vector3 ellipsoidPoint = new Vector3(
                unitPoint.x * maximumSemiMajorAxis,
                unitPoint.y * maximumSemiMinorAxis,
                unitPoint.z * maximumSemiMinorAxis);

            Vector3 candidate = center + rotation * ellipsoidPoint;
            float distanceSum =
                Vector3.Distance(candidate, start) +
                Vector3.Distance(candidate, end);

            bool lowerBoundSatisfied =
                minimumDistanceSum <= routeDistance ||
                distanceSum > minimumDistanceSum;

            if (lowerBoundSatisfied &&
                distanceSum <= maximumDistanceSum)
            {
                spawnPosition = candidate;
                return true;
            }
        }

        spawnPosition = Vector3.zero;
        return false;
    }

    private Enemy SpawnEnemy(
        WaveSpawnSettings settings,
        Vector3 spawnPosition)
    {
        Enemy prefab = GetRandomPrefabByWeight(settings);

        if (prefab == null)
            return null;

        Vector3 direction = Random.onUnitSphere;

        if (direction.sqrMagnitude <= Mathf.Epsilon)
            direction = Vector3.forward;

        float minimumSpeed = Mathf.Min(
            settings.minimumSpeed,
            settings.maximumSpeed);
        float maximumSpeed = Mathf.Max(
            settings.minimumSpeed,
            settings.maximumSpeed);

        Enemy enemy = Instantiate(
            prefab,
            spawnPosition,
            Quaternion.LookRotation(direction),
            enemysParent);

        // 終了時に生成元プレハブ単位で種類を判定するため記録する。
        enemy.InitializeEnemyType(prefab);

        Rigidbody enemyRigidbody = enemy.GetComponent<Rigidbody>();

        if (enemyRigidbody != null)
        {
            float speed = Random.Range(minimumSpeed, maximumSpeed) *
                          initialSpeedMultiplier;

            enemyRigidbody.linearVelocity = direction * speed;
            enemyRigidbody.angularVelocity = Vector3.zero;
        }

        return enemy;
    }

    private static bool HasValidPrefab(WaveSpawnSettings settings)
    {
        if (settings.enemyPrefabs == null ||
            settings.enemyPrefabs.Count == 0)
        {
            return false;
        }

        foreach (WeightedEnemyPrefab entry in settings.enemyPrefabs)
        {
            if (entry != null &&
                entry.Prefab != null &&
                entry.Weight > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static Enemy GetRandomPrefabByWeight(
        WaveSpawnSettings settings)
    {
        int totalWeight = 0;

        foreach (WeightedEnemyPrefab entry in settings.enemyPrefabs)
        {
            if (entry == null ||
                entry.Prefab == null ||
                entry.Weight <= 0)
            {
                continue;
            }

            totalWeight += entry.Weight;
        }

        if (totalWeight <= 0)
            return null;

        int randomValue = Random.Range(0, totalWeight);

        foreach (WeightedEnemyPrefab entry in settings.enemyPrefabs)
        {
            if (entry == null ||
                entry.Prefab == null ||
                entry.Weight <= 0)
            {
                continue;
            }

            if (randomValue < entry.Weight)
                return entry.Prefab;

            randomValue -= entry.Weight;
        }

        return null;
    }
}
