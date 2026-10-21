using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet4 : Bullet
{
    [Header("着弾時の分裂設定")]
    [Tooltip("着弾時に生成するBullet4の数")]
    [SerializeField, Min(0)] private int splitBulletCount = 2;

    [Tooltip("分裂後の弾の速度。0の場合は着弾直前の速度を使用する")]
    [SerializeField, Min(0f)] private float splitBulletSpeed = 20f;

    [Tooltip("分裂できる世代数。1なら最初の弾だけが分裂し、生成された弾は分裂しない")]
    [SerializeField, Min(0)] private int maxSplitGeneration = 1;

    [Tooltip("生成直後に同じ敵へ接触しにくくするための生成位置のずらし幅")]
    [SerializeField, Min(0f)] private float spawnOffset = 0.2f;

    private Rigidbody cachedRigidbody;
    private int currentSplitGeneration;
    private bool hasImpacted;

    private void Awake()
    {
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    public override void HitEnemy(Enemy enemy)
    {
        if (enemy == null || hasImpacted)
            return;

        hasImpacted = true;

        Vector3 inheritedVelocity = cachedRigidbody != null
            ? cachedRigidbody.linearVelocity
            : Vector3.zero;

        enemy.ReceiveDamage(Damage, this);

        if (currentSplitGeneration < maxSplitGeneration)
            SpawnSplitBullets(inheritedVelocity);

        DestroyBullet();
    }

    private void SpawnSplitBullets(Vector3 inheritedVelocity)
    {
        float speed = splitBulletSpeed > 0f
            ? splitBulletSpeed
            : inheritedVelocity.magnitude;

        for (int i = 0; i < splitBulletCount; i++)
        {
            Vector3 randomDirection = Random.onUnitSphere.normalized;
            Vector3 spawnPosition =
                transform.position + randomDirection * spawnOffset;

            Bullet4 splitBullet = Instantiate(
                this,
                spawnPosition,
                Quaternion.LookRotation(randomDirection));

            splitBullet.PrepareAsSplitBullet(
                GameManager,
                OwnerPlayerIndex,
                currentSplitGeneration + 1,
                randomDirection * speed);
        }
    }

    private void PrepareAsSplitBullet(
        GameManager manager,
        int playerIndex,
        int generation,
        Vector3 velocity)
    {
        currentSplitGeneration = generation;
        hasImpacted = false;
        Initialize(manager, playerIndex);
        SetTravelVelocity(velocity);
    }

    private void OnValidate()
    {
        splitBulletCount = Mathf.Max(0, splitBulletCount);
        splitBulletSpeed = Mathf.Max(0f, splitBulletSpeed);
        maxSplitGeneration = Mathf.Max(0, maxSplitGeneration);
        spawnOffset = Mathf.Max(0f, spawnOffset);
    }
}
