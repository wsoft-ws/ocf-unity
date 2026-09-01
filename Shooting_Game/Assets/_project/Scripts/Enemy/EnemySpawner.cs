using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("生成したEnemyの格納先")]
    [SerializeField]
    private Transform enemiesParent;

    [Header("フェーズ1で生成するEnemy Prefab")]
    [SerializeField]
    private List<Enemy> phase1EnemyPrefabs = new List<Enemy>();

    [Header("フェーズ2・3・4で生成するEnemy Prefab")]
    [SerializeField]
    private List<Enemy> normalEnemyPrefabs = new List<Enemy>();

    [Header("生成間隔")]
    [SerializeField, Min(0.1f)]
    private float spawnInterval = 1f;

    [Header("フェーズ1の生成数")]
    [SerializeField, Min(1)]
    private int phase1SpawnCount = 5;

    [Header("フェーズ2・3・4の生成数")]
    [SerializeField, Min(1)]
    private int normalSpawnCount = 10;

    [Header("通常Enemyの移動速度範囲")]
    [SerializeField, Min(0f)]
    private float normalEnemyMinSpeed = 1f;

    [SerializeField, Min(0f)]
    private float normalEnemyMaxSpeed = 5f;

    [Header("通常Enemyの移動方向")]
    [SerializeField]
    private bool useRandomDirection = true;

    [SerializeField]
    private Vector3 normalEnemyDirection = Vector3.back;

    [Header("フェーズ3の大型Enemy")]
    [SerializeField]
    private Boss phase3LargeEnemyPrefab;

    [Header("フェーズ3大型EnemyのSpawner基準座標")]
    [SerializeField]
    private Vector3 phase3LargeEnemyRelativePosition =
        new Vector3(0f, 0f, 20f);

    [Header("フェーズ3大型Enemyの移動方向")]
    [SerializeField]
    private Vector3 phase3LargeEnemyDirection = Vector3.back;

    [Header("フェーズ3大型Enemyの移動速度")]
    [SerializeField, Min(0f)]
    private float phase3LargeEnemySpeed = 2f;

    [Header("通常Enemyの生成範囲")]
    [SerializeField]
    private Vector3 spawnAreaSize =
        new Vector3(20f, 10f, 20f);

    [Header("Spawnerの移動")]
    [SerializeField]
    private float spawnerMoveSpeed = 1f;

    [Header("現在の状態・確認用")]
    [SerializeField]
    private GameManager.GamePhase currentPhase =
        GameManager.GamePhase.None;

    [SerializeField]
    private int currentSpawnCount;

    [SerializeField]
    private int totalSpawnCount;

    [SerializeField]
    private bool isSpawning;

    [SerializeField]
    private bool hasSpawnedLargeEnemy;

    private Coroutine spawnCoroutine;

    private void Awake()
    {
        if (enemiesParent == null)
        {
            GameObject enemiesObject = GameObject.Find("Enemies");

            if (enemiesObject != null)
            {
                enemiesParent = enemiesObject.transform;
            }
        }

        if (enemiesParent == null)
        {
            Debug.LogWarning(
                "EnemiesオブジェクトがEnemySpawnerに登録されていません。" +
                " 生成したEnemyはシーン直下に配置されます。",
                this
            );
        }
    }

    private void Update()
    {
        transform.position +=
            Vector3.right *
            spawnerMoveSpeed *
            Time.deltaTime;
    }

    public void ApplyPhaseSettings(GameManager.GamePhase phase)
    {
        StopSpawning();

        currentPhase = phase;
        currentSpawnCount = 0;
        hasSpawnedLargeEnemy = false;

        switch (currentPhase)
        {
            case GameManager.GamePhase.Phase1:
                break;

            case GameManager.GamePhase.Phase2:
                break;

            case GameManager.GamePhase.Phase3:
                SpawnPhase3LargeEnemy();
                break;

            case GameManager.GamePhase.Phase4:
                break;

            case GameManager.GamePhase.Finished:
                Debug.Log(
                    "ゲーム終了のためEnemy生成を停止しました。",
                    this
                );
                return;

            case GameManager.GamePhase.None:
            default:
                Debug.LogWarning(
                    $"未対応のフェーズが渡されました: {phase}",
                    this
                );
                return;
        }

        StartSpawning();

        Debug.Log(
            $"{currentPhase}の設定を適用しました。" +
            $" 通常Enemy生成予定数: {GetCurrentSpawnLimit()}",
            this
        );
    }

    public void StartSpawning()
    {
        if (spawnCoroutine != null)
        {
            return;
        }

        if (!HasValidPrefabForCurrentPhase())
        {
            Debug.LogError(
                $"{currentPhase}で生成可能なEnemy Prefabがありません。" +
                " InspectorのPrefabリストを確認してください。",
                this
            );
            return;
        }

        isSpawning = true;
        spawnCoroutine = StartCoroutine(SpawnRoutine());
    }

    public void StopSpawning()
    {
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }

        isSpawning = false;
    }

    private IEnumerator SpawnRoutine()
    {
        int spawnLimit = GetCurrentSpawnLimit();

        while (currentSpawnCount < spawnLimit)
        {
            if (!SpawnEnemy())
            {
                break;
            }

            yield return new WaitForSeconds(spawnInterval);
        }

        spawnCoroutine = null;
        isSpawning = false;

        Debug.Log(
            $"{currentPhase}の通常Enemy生成を終了しました。" +
            $" 生成数: {currentSpawnCount}",
            this
        );
    }

    private int GetCurrentSpawnLimit()
    {
        switch (currentPhase)
        {
            case GameManager.GamePhase.Phase1:
                return phase1SpawnCount;

            case GameManager.GamePhase.Phase2:
            case GameManager.GamePhase.Phase3:
            case GameManager.GamePhase.Phase4:
                return normalSpawnCount;

            default:
                return 0;
        }
    }

    private bool SpawnEnemy()
    {
        Enemy selectedPrefab = GetRandomEnemyPrefab();

        if (selectedPrefab == null)
        {
            Debug.LogError(
                "生成可能なEnemy Prefabを選択できませんでした。" +
                $" 現在のフェーズ: {currentPhase}",
                this
            );
            return false;
        }

        Vector3 spawnPosition = GetRandomPosition();
        Vector3 moveDirection = GetNormalEnemyDirection();
        float moveSpeed = GetNormalEnemySpeed();

        Enemy enemy = Instantiate(
            selectedPrefab,
            spawnPosition,
            Quaternion.identity,
            enemiesParent
        );

        enemy.Initialize(
            spawnPosition,
            moveDirection,
            moveSpeed
        );

        currentSpawnCount++;
        totalSpawnCount++;

        Debug.Log(
            $"{enemy.name}を生成しました。" +
            $" フェーズ: {currentPhase}," +
            $" 開始座標: {spawnPosition}," +
            $" 移動方向: {moveDirection.normalized}," +
            $" 移動速度: {moveSpeed}," +
            $" フェーズ内生成数: {currentSpawnCount}," +
            $" 合計生成数: {totalSpawnCount}",
            enemy
        );

        return true;
    }

    private Vector3 GetNormalEnemyDirection()
    {
        if (useRandomDirection)
        {
            return Random.onUnitSphere.normalized;
        }

        if (normalEnemyDirection.sqrMagnitude > 0f)
        {
            return normalEnemyDirection.normalized;
        }

        Debug.LogWarning(
            "通常Enemyの移動方向が(0, 0, 0)です。" +
            " Vector3.backを使用します。",
            this
        );

        return Vector3.back;
    }

    private float GetNormalEnemySpeed()
    {
        float minimumSpeed = Mathf.Min(
            normalEnemyMinSpeed,
            normalEnemyMaxSpeed
        );

        float maximumSpeed = Mathf.Max(
            normalEnemyMinSpeed,
            normalEnemyMaxSpeed
        );

        return Random.Range(minimumSpeed, maximumSpeed);
    }

    private Enemy GetRandomEnemyPrefab()
    {
        List<Enemy> validPrefabs = GetValidPrefabs(
            GetPrefabListForCurrentPhase()
        );

        if (validPrefabs.Count == 0)
        {
            return null;
        }

        int randomIndex = Random.Range(0, validPrefabs.Count);
        return validPrefabs[randomIndex];
    }

    private List<Enemy> GetPrefabListForCurrentPhase()
    {
        switch (currentPhase)
        {
            case GameManager.GamePhase.Phase1:
                return phase1EnemyPrefabs;

            case GameManager.GamePhase.Phase2:
            case GameManager.GamePhase.Phase3:
            case GameManager.GamePhase.Phase4:
                return normalEnemyPrefabs;

            default:
                return null;
        }
    }

    private List<Enemy> GetValidPrefabs(List<Enemy> sourcePrefabs)
    {
        List<Enemy> validPrefabs = new List<Enemy>();

        if (sourcePrefabs == null)
        {
            return validPrefabs;
        }

        foreach (Enemy enemyPrefab in sourcePrefabs)
        {
            if (enemyPrefab != null)
            {
                validPrefabs.Add(enemyPrefab);
            }
        }

        return validPrefabs;
    }

    private bool HasValidPrefabForCurrentPhase()
    {
        return GetValidPrefabs(
            GetPrefabListForCurrentPhase()
        ).Count > 0;
    }

    private void SpawnPhase3LargeEnemy()
    {
        if (currentPhase != GameManager.GamePhase.Phase3 ||
            hasSpawnedLargeEnemy)
        {
            return;
        }

        if (phase3LargeEnemyPrefab == null)
        {
            Debug.LogWarning(
                "フェーズ3の大型Enemy Prefabが設定されていません。",
                this
            );
            return;
        }

        Vector3 spawnPosition =
            transform.position +
            phase3LargeEnemyRelativePosition;

        Vector3 moveDirection = phase3LargeEnemyDirection;

        if (moveDirection.sqrMagnitude <= 0f)
        {
            Debug.LogWarning(
                "フェーズ3大型Enemyの移動方向が(0, 0, 0)です。" +
                " Vector3.backを使用します。",
                this
            );

            moveDirection = Vector3.back;
        }

        Boss largeEnemy = Instantiate(
            phase3LargeEnemyPrefab,
            spawnPosition,
            Quaternion.identity,
            enemiesParent
        );

        largeEnemy.Initialize(
            spawnPosition,
            moveDirection,
            phase3LargeEnemySpeed
        );

        hasSpawnedLargeEnemy = true;
        totalSpawnCount++;

        Debug.Log(
            "フェーズ3の大型Enemyを生成しました。" +
            $" Spawner位置: {transform.position}," +
            $" 相対位置: {phase3LargeEnemyRelativePosition}," +
            $" 生成位置: {spawnPosition}," +
            $" 移動方向: {moveDirection.normalized}," +
            $" 移動速度: {phase3LargeEnemySpeed}",
            largeEnemy
        );
    }

    private Vector3 GetRandomPosition()
    {
        Vector3 halfSize = spawnAreaSize * 0.5f;

        Vector3 randomOffset = new Vector3(
            Random.Range(-halfSize.x, halfSize.x),
            Random.Range(-halfSize.y, halfSize.y),
            Random.Range(-halfSize.z, halfSize.z)
        );

        return transform.position + randomOffset;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position, spawnAreaSize);

        Gizmos.color = Color.yellow;

        Vector3 largeEnemyPosition =
            transform.position +
            phase3LargeEnemyRelativePosition;

        Gizmos.DrawWireSphere(largeEnemyPosition, 1f);

        if (phase3LargeEnemyDirection.sqrMagnitude > 0f)
        {
            Gizmos.DrawLine(
                largeEnemyPosition,
                largeEnemyPosition +
                phase3LargeEnemyDirection.normalized * 5f
            );
        }
    }

    private void OnDisable()
    {
        StopSpawning();
    }
}
