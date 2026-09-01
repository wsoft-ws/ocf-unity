using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Boss : MonoBehaviour
{
    [Header("ゲーム進行")]
    [SerializeField]
    private GameManager gameManager;

    [Header("サウンド")]
    [SerializeField]
    private SoundManager soundManager;

    [Header("自転速度の範囲")]
    [SerializeField, Min(0f)]
    private float minRotationSpeed = 30f;

    [SerializeField, Min(0f)]
    private float maxRotationSpeed = 180f;

    [Header("質量の範囲")]
    [SerializeField, Min(0.01f)]
    private float minMass = 0.5f;

    [SerializeField, Min(0.01f)]
    private float maxMass = 3f;

    [Header("体力")]
    [SerializeField, Min(1)]
    private int maximumHealth = 100;

    [SerializeField]
    private int currentHealth;

    [Header("部位ごとのダメージ倍率")]
    [SerializeField, Min(0f)]
    private float partADamageMultiplier = 1f;

    [SerializeField, Min(0f)]
    private float partBDamageMultiplier = 2f;

    [SerializeField, Min(0f)]
    private float partCDamageMultiplier = 1.5f;

    [Header("ダメージを受けた弾の管理番号")]
    [SerializeField]
    private List<int> damagedBulletNumbers = new List<int>();

    [Header("現在の値・確認用")]
    [SerializeField]
    private float moveSpeed;

    [SerializeField]
    private float rotationSpeed;

    [SerializeField]
    private Vector3 moveDirection;

    [SerializeField]
    private Vector3 rotationAxis;

    [SerializeField]
    private bool isInitialized;

    [SerializeField]
    private bool isDestroyed;


    [Header("スコア")]
    [SerializeField]
    private ScoreManager scoreManager;
 
    [SerializeField, Min(0)]
    private int scoreValue = 1000;

    private Rigidbody enemyRigidbody;

    public int CurrentHealth => currentHealth;
    public int MaximumHealth => maximumHealth;

    private void Awake()
    {
        enemyRigidbody = GetComponent<Rigidbody>();
        enemyRigidbody.useGravity = false;
        enemyRigidbody.isKinematic = false;

        currentHealth = maximumHealth;

        if (gameManager == null)
        {
            gameManager = FindFirstObjectByType<GameManager>();
        }

        if (gameManager == null)
        {
            Debug.LogWarning(
                "シーン内にGameManagerが見つかりません。",
                this
            );
        }

        if (soundManager == null)
        {
            soundManager = FindFirstObjectByType<SoundManager>();
        }

        if (soundManager == null)
        {
            Debug.LogWarning(
                "シーン内にSoundManagerが見つかりません。",
                this
            );
        }
        if (scoreManager == null)  
        {
            scoreManager = FindFirstObjectByType<ScoreManager>();
        }

        if (scoreManager == null)
        {
            Debug.LogWarning(
                "シーン内にScoreManagerが見つかりません。",
                this
            );
        }
    }

    private void FixedUpdate()
    {
        if (!isInitialized || isDestroyed)
        {
            return;
        }

        // 衝突しても初期の進行方向と速度を維持する
        enemyRigidbody.linearVelocity =
            moveDirection * moveSpeed;

        // 衝突しても初期の自転軸と自転速度を維持する
        enemyRigidbody.angularVelocity =
            rotationAxis *
            rotationSpeed *
            Mathf.Deg2Rad;
    }

    /// <summary>
    /// EnemySpawnerから開始座標・移動方向・移動速度を受け取って初期化します。
    /// </summary>
    public void Initialize(
        Vector3 initialPosition,
        Vector3 initialMoveDirection,
        float initialMoveSpeed)
    {
        transform.position = initialPosition;

        currentHealth = maximumHealth;
        damagedBulletNumbers.Clear();
        isDestroyed = false;

        if (initialMoveDirection.sqrMagnitude > 0f)
        {
            moveDirection = initialMoveDirection.normalized;
        }
        else
        {
            moveDirection = Vector3.back;
        }

        moveSpeed = Mathf.Max(0f, initialMoveSpeed);

        float minimumRotationSpeed = Mathf.Min(
            minRotationSpeed,
            maxRotationSpeed
        );

        float maximumRotationSpeed = Mathf.Max(
            minRotationSpeed,
            maxRotationSpeed
        );

        rotationSpeed = Random.Range(
            minimumRotationSpeed,
            maximumRotationSpeed
        );

        rotationAxis = Random.onUnitSphere.normalized;

        float minimumMass = Mathf.Min(minMass, maxMass);
        float maximumMass = Mathf.Max(minMass, maxMass);

        enemyRigidbody.mass = Random.Range(
            minimumMass,
            maximumMass
        );

        enemyRigidbody.linearVelocity =
            moveDirection * moveSpeed;

        enemyRigidbody.angularVelocity =
            rotationAxis *
            rotationSpeed *
            Mathf.Deg2Rad;

        isInitialized = true;

        Debug.Log(
            $"{name}を初期化しました。" +
            $" 位置: {initialPosition}," +
            $" 移動方向: {moveDirection}," +
            $" 移動速度: {moveSpeed}," +
            $" 自転速度: {rotationSpeed}," +
            $" 質量: {enemyRigidbody.mass}," +
            $" HP: {currentHealth}/{maximumHealth}",
            this
        );
    }

    /// <summary>
    /// Bullet1から基本ダメージ・管理番号・命中部位を受け取ります。
    /// 最終ダメージの計算はBoss側で行います。
    /// </summary>
    public void ReceiveBulletDamage(
        int baseDamage,
        int sourceBulletNumber,
        EnemyPartType hitPart)
    {
        if (isDestroyed || baseDamage <= 0)
        {
            return;
        }

        if (damagedBulletNumbers.Contains(sourceBulletNumber))
        {
            Debug.Log(
                $"{name}は管理番号{sourceBulletNumber}から" +
                "すでにダメージを受けています。",
                this
            );
            return;
        }

        damagedBulletNumbers.Add(sourceBulletNumber);

        float damageMultiplier = GetDamageMultiplier(hitPart);
        int finalDamage = Mathf.RoundToInt(
            baseDamage * damageMultiplier
        );

        if (damageMultiplier > 0f && finalDamage < 1)
        {
            finalDamage = 1;
        }

        currentHealth = Mathf.Max(0, currentHealth - finalDamage);

        Debug.Log(
            $"{name}の{hitPart}に命中しました。" +
            $" 管理番号: {sourceBulletNumber}," +
            $" 基本ダメージ: {baseDamage}," +
            $" 倍率: {damageMultiplier}," +
            $" 最終ダメージ: {finalDamage}," +
            $" 残りHP: {currentHealth}/{maximumHealth}",
            this
        );

        if (currentHealth <= 0)
        {
            DestroyEnemy();
        }
    }

    private float GetDamageMultiplier(EnemyPartType hitPart)
    {
        switch (hitPart)
        {
            case EnemyPartType.b:
                return partBDamageMultiplier;

            case EnemyPartType.c:
                return partCDamageMultiplier;

            case EnemyPartType.a:
            default:
                return partADamageMultiplier;
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!isInitialized || isDestroyed)
        {
            return;
        }

        Debug.Log(
            $"{name}が{collision.gameObject.name}と衝突しました。" +
            $" 現在速度: {enemyRigidbody.linearVelocity}",
            this
        );
    }

    private void DestroyEnemy()
    {
        if (isDestroyed)
        {
            return;
        }

        isDestroyed = true;
        isInitialized = false;

        enemyRigidbody.linearVelocity = Vector3.zero;
        enemyRigidbody.angularVelocity = Vector3.zero;

        Debug.Log(
            $"{name}の体力が0になりました。",
            this
        );

        if (soundManager != null)
        {
            soundManager.PlayEnemyDestroyedSE();
        }
        else
        {
            Debug.LogWarning(
                "SoundManagerを取得できなかったため、" +
                "敵撃破SEを再生できません。",
                this
            );
        }

        if (scoreManager != null)
        {
            scoreManager.AddScore(scoreValue);
        }
        else
        {
            Debug.LogWarning(
                "ScoreManagerを取得できなかったため、" +
                "スコアを加算できません。",
                this
            );
        }

        if (gameManager != null)
        {
            gameManager.CompletePhase3Successfully();
        }
        else
        {
            Debug.LogError(
                "GameManagerを取得できなかったため、" +
                "フェーズ4へ移行できません。",
                this
            );
        }

        Destroy(gameObject);
    }
}
