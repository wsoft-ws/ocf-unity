using System.Collections.Generic;
using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    private class WaveSpawnSettings
    {
        [Min(0.01f)] public float spawnInterval = 0.1f;
        [Min(0f)] public float minimumSpeed = 1f;
        [Min(0f)] public float maximumSpeed = 5f;
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private CameraPartyController cameraController;
    [SerializeField] private Transform enemysParent;

    [Header("通常Enemyのプレハブ")]
    [SerializeField] private List<Enemy> enemyPrefabs = new List<Enemy>();

    [Header("生成範囲")]
    [SerializeField, Min(0f)] private float chebyshevRadius = 10f;

    [Header("WAVE別設定")]
    [SerializeField] private WaveSpawnSettings wave1 = new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave2 = new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave3 = new WaveSpawnSettings();
    [SerializeField] private WaveSpawnSettings wave4 = new WaveSpawnSettings();

    private float spawnTimer;
    private GameManager.GameState previousState;

    private void Awake()
    {
        if (enemysParent == null)
        {
            GameObject enemysObject = GameObject.Find("Enemys");

            if (enemysObject != null)
            {
                enemysParent = enemysObject.transform;
            }
        }
    }

    private void Update()
    {
        FollowCameraA();
        UpdateSpawning();
    }

    private void FollowCameraA()
    {
        if (cameraController == null)
        {
            return;
        }

        Transform cameraA = cameraController.CameraATransform;

        if (cameraA != null)
        {
            transform.position =
                cameraA.position + new Vector3(50f, 0f, 30f);
        }
    }

    private void UpdateSpawning()
    {
        if (gameManager == null)
        {
            return;
        }

        GameManager.GameState state = gameManager.CurrentState;
        WaveSpawnSettings settings = GetSettings(state);

        if (settings == null)
        {
            spawnTimer = 0f;
            previousState = state;
            return;
        }

        bool continuesWave1Settings =
            previousState == GameManager.GameState.BeforeStart &&
            state == GameManager.GameState.Wave1;

        if (state != previousState && !continuesWave1Settings)
        {
            spawnTimer = 0f;
        }

        previousState = state;
        spawnTimer -= Time.deltaTime;

        if (spawnTimer > 0f)
        {
            return;
        }

        SpawnEnemy(settings);
        spawnTimer = settings.spawnInterval;
    }

    private void SpawnEnemy(WaveSpawnSettings settings)
    {
        if (enemyPrefabs == null || enemyPrefabs.Count == 0)
        {
            return;
        }

        Enemy prefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Count)];

        if (prefab == null)
        {
            return;
        }

        Vector3 offset = new Vector3(
            Random.Range(-chebyshevRadius, chebyshevRadius),
            Random.Range(-chebyshevRadius, chebyshevRadius),
            Random.Range(-chebyshevRadius, chebyshevRadius)
        );

        Vector3 direction = Random.onUnitSphere;
        float minimumSpeed = Mathf.Min(
            settings.minimumSpeed,
            settings.maximumSpeed
        );
        float maximumSpeed = Mathf.Max(
            settings.minimumSpeed,
            settings.maximumSpeed
        );

        Enemy enemy = Instantiate(
            prefab,
            transform.position + offset,
            Quaternion.LookRotation(direction),
            enemysParent
        );

        Rigidbody enemyRigidbody = enemy.GetComponent<Rigidbody>();

        if (enemyRigidbody != null)
        {
            enemyRigidbody.linearVelocity =
                direction * Random.Range(minimumSpeed, maximumSpeed);
        }
    }

    private WaveSpawnSettings GetSettings(GameManager.GameState state)
    {
        switch (state)
        {
            case GameManager.GameState.BeforeStart:
            case GameManager.GameState.Wave1:
                return wave1;
            case GameManager.GameState.Wave2:
                return wave2;
            case GameManager.GameState.Wave3:
                return wave3;
            case GameManager.GameState.Wave4:
                return wave4;
            default:
                return null;
        }
    }
}
