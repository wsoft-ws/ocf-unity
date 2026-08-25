using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Enemy : MonoBehaviour
{
    [Header("移動速度の範囲")]
    [SerializeField, Min(0f)]
    private float minMoveSpeed = 1f;

    [SerializeField, Min(0f)]
    private float maxMoveSpeed = 5f;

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
    private float aDamageMultiplier = 1f;

    [SerializeField, Min(0f)]
    private float bDamageMultiplier = 2f;

    [SerializeField, Min(0f)]
    private float cDamageMultiplier = 1.5f;

    [Header("ダメージを受けた管理番号")]
    [SerializeField]
    private List<int> damagedBulletNumbers =
        new List<int>();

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

    private Rigidbody enemyRigidbody;

    public int CurrentHealth => currentHealth;
    public int MaximumHealth => maximumHealth;

    private void Awake()
    {
        enemyRigidbody =
            GetComponent<Rigidbody>();

        enemyRigidbody.useGravity = false;
        enemyRigidbody.isKinematic = false;

        currentHealth =
            maximumHealth;
    }

    public void Initialize(
        Vector3 initialPosition)
    {
        transform.position =
            initialPosition;

        currentHealth =
            maximumHealth;

        damagedBulletNumbers.Clear();

        isDestroyed = false;

        moveSpeed = Random.Range(
            minMoveSpeed,
            maxMoveSpeed
        );

        rotationSpeed = Random.Range(
            minRotationSpeed,
            maxRotationSpeed
        );

        moveDirection =
            Random.onUnitSphere.normalized;

        rotationAxis =
            Random.onUnitSphere.normalized;

        enemyRigidbody.mass = Random.Range(
            minMass,
            maxMass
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
            $" HP: {currentHealth}/{maximumHealth}",
            this
        );
    }

    public void ReceiveBulletDamage(
        int baseDamage,
        int sourceBulletNumber,
        EnemyPartType hitPart)
    {
        if (isDestroyed)
        {
            return;
        }

        if (baseDamage <= 0)
        {
            return;
        }

        // 同じ管理番号の弾から
        // すでにダメージを受けている場合
        if (damagedBulletNumbers.Contains(
            sourceBulletNumber))
        {
            Debug.Log(
                $"{name}は管理番号{sourceBulletNumber}から" +
                "すでにダメージを受けています。",
                this
            );

            return;
        }

        damagedBulletNumbers.Add(
            sourceBulletNumber
        );

        // 衝突した部位から倍率を決定する
        float damageMultiplier =
            GetDamageMultiplier(hitPart);

        // 最終ダメージはEnemy側で計算する
        int finalDamage =
            Mathf.RoundToInt(
                baseDamage *
                damageMultiplier
            );

        if (damageMultiplier > 0f &&
            finalDamage < 1)
        {
            finalDamage = 1;
        }

        currentHealth -=
            finalDamage;

        if (currentHealth < 0)
        {
            currentHealth = 0;
        }

        Debug.Log(
            $"{name}の{hitPart}に弾が命中しました。" +
            $" 管理番号: {sourceBulletNumber}," +
            $" 基本ダメージ: {baseDamage}," +
            $" 部位倍率: {damageMultiplier}," +
            $" 最終ダメージ: {finalDamage}," +
            $" 残りHP: {currentHealth}/{maximumHealth}",
            this
        );

        ApplyPartEffect(
            hitPart
        );

        if (currentHealth <= 0)
        {
            DestroyEnemy();
        }
    }

    private float GetDamageMultiplier(
        EnemyPartType hitPart)
    {
        switch (hitPart)
        {
            case EnemyPartType.a:
                return aDamageMultiplier;

            case EnemyPartType.b:
                return bDamageMultiplier;

            case EnemyPartType.c:
            default:
                return cDamageMultiplier;
        }
    }

    private void ApplyPartEffect(
        EnemyPartType hitPart)
    {
        switch (hitPart)
        {
            case EnemyPartType.a:
                Debug.Log(
                    $"{name}のエンジンに命中しました。",
                    this
                );
                break;

            case EnemyPartType.b:
                Debug.Log(
                    $"{name}の制御装置に命中しました。",
                    this
                );
                break;

            case EnemyPartType.c:
                Debug.Log(
                    $"{name}の本体に命中しました。",
                    this
                );
                break;
        }
    }

    private void OnCollisionEnter(
        Collision collision)
    {
        Enemy otherEnemy =
            collision.gameObject
                .GetComponentInParent<Enemy>();

        if (otherEnemy == null ||
            otherEnemy == this)
        {
            return;
        }

        Debug.Log(
            $"{name}が{otherEnemy.name}と衝突しました。",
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

        Debug.Log(
            $"{name}の体力が0になりました。",
            this
        );

        Destroy(gameObject);
    }
}