using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [Header("生成するPrefab")]
    [SerializeField] private List<Enemy> enemyPrefabs = new List<Enemy>();

    [Header("生成設定")]
    [SerializeField, Min(0.1f)] private float spawnInterval = 1f;
    [SerializeField, Min(1)] private int spawnCount = 10;

    [Header("生成範囲")]
    [SerializeField] private Vector3 spawnAreaSize =
        new Vector3(20f, 10f, 20f);

    [Header("Spawnerの移動")]
    [SerializeField] private float spawnerMoveSpeed = 1f;

    private Coroutine spawnCoroutine;
    private int timecount = 0;

    public void StartSpawning()
    {
        if (spawnCoroutine != null)
        {
            return;
        }

        spawnCoroutine = StartCoroutine(SpawnRoutine());
    }

    public void StopSpawning()
    {
        if (spawnCoroutine == null)
        {
            return;
        }

        StopCoroutine(spawnCoroutine);
        spawnCoroutine = null;
    }

    private IEnumerator SpawnRoutine()
    {
        for (int i = 0; i < spawnCount; i++)
        {
            SpawnEnemy();

            yield return new WaitForSeconds(spawnInterval);
        }

        spawnCoroutine = null;
    }

    private void SpawnEnemy()
    {
        // リストが未設定、または空の場合は生成しない
        if (enemyPrefabs == null || enemyPrefabs.Count == 0)
        {
            Debug.LogError(
                "生成するEnemy Prefabが設定されていません。",
                this
            );
            return;
        }

        // リスト内から一様ランダムに選択
        int randomIndex = Random.Range(0, enemyPrefabs.Count);
        Enemy selectedPrefab = enemyPrefabs[randomIndex];

        // リスト内に未設定の要素がある場合
        if (selectedPrefab == null)
        {
            Debug.LogError(
                $"Enemy Prefabsの要素 {randomIndex} が未設定です。",
                this
            );
            return;
        }

        Vector3 spawnPosition = GetRandomPosition();

        Enemy enemy = Instantiate(
            selectedPrefab,
            spawnPosition,
            Quaternion.identity,
            transform
        );

        enemy.Initialize(spawnPosition);

        Debug.Log(
            $"{enemy.name}を生成しました。" +
            $"Prefab番号: {randomIndex}, 生成座標: {spawnPosition}",
            enemy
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

        Gizmos.DrawWireCube(
            transform.position,
            spawnAreaSize
        );
    }

    private void Update()
    {
        transform.position +=
            Vector3.right * spawnerMoveSpeed * Time.deltaTime;

        if (timecount == 40)
        {
            SpawnEnemy();
            timecount = 0;
        }
        else
        {
            timecount++;
        }
    }
}