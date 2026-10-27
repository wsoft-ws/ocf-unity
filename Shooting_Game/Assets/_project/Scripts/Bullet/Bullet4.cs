using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet4 : Bullet
{
    [Header("着弾時の分裂設定")]
    [Tooltip("着弾地点に生成する分裂弾のプレハブ")]
    [SerializeField] private SplitBullet splitBulletPrefab;

    [Tooltip("着弾時に生成する分裂弾の数")]
    [SerializeField, Min(0)] private int splitBulletCount = 2;

    [Tooltip("生成直後に元の敵や壁へ重なりにくくするためのずらし幅")]
    [SerializeField, Min(0f)] private float spawnOffset = 0.2f;

    private Rigidbody cachedRigidbody;
    private bool hasImpacted;

    // 衝突による減速後のRigidbody速度を参照せず、
    // 発射時にShooterから渡された値を分裂弾用に保持する。
    private float splitBulletTravelSpeed;
    private Vector3 inheritedParentVelocity;
    private bool hasSplitVelocitySettings;

    private void Awake()
    {
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    /// <summary>
    /// Shooterから、分裂弾自体の基準速度と発射時のカメラ親速度を保存する。
    /// 分裂時の速度は「ランダム方向 × 基準速度 + カメラ親速度」となる。
    /// </summary>
    public void SetSplitVelocitySettings(
        float travelSpeed,
        Vector3 parentVelocity)
    {
        splitBulletTravelSpeed = Mathf.Max(0f, travelSpeed);
        inheritedParentVelocity = parentVelocity;
        hasSplitVelocitySettings = true;
    }

    public override void HitEnemy(Enemy enemy)
    {
        if (enemy == null || hasImpacted)
            return;

        hasImpacted = true;

        // Shooterから設定されていない場合だけ現在速度を代替値として使用する。
        // 通常はSetSplitVelocitySettingsで保存した基準速度を使用するため、
        // 衝突応答による減速の影響を受けない。
        float travelSpeed = hasSplitVelocitySettings
            ? splitBulletTravelSpeed
            : cachedRigidbody != null
                ? cachedRigidbody.linearVelocity.magnitude
                : 0f;

        Vector3 parentVelocity = hasSplitVelocitySettings
            ? inheritedParentVelocity
            : Vector3.zero;

        Vector3 impactPosition = transform.position;

        enemy.ReceiveDamage(Damage, this);
        SpawnSplitBullets(
            impactPosition,
            travelSpeed,
            parentVelocity);
        DestroyBullet();
    }

    private void SpawnSplitBullets(
        Vector3 impactPosition,
        float travelSpeed,
        Vector3 parentVelocity)
    {
        if (splitBulletPrefab == null || splitBulletCount <= 0)
            return;

        for (int i = 0; i < splitBulletCount; i++)
        {
            Vector3 direction = Random.onUnitSphere;

            if (direction.sqrMagnitude <= Mathf.Epsilon)
                direction = Vector3.forward;

            direction.Normalize();

            Vector3 spawnPosition =
                impactPosition + direction * spawnOffset;

            SplitBullet splitBullet = Instantiate(
                splitBulletPrefab,
                spawnPosition,
                Quaternion.LookRotation(direction));

            Vector3 splitVelocity =
                direction * travelSpeed + parentVelocity;

            splitBullet.InitializeSplitBullet(
                GameManager,
                OwnerPlayerIndex,
                OwnerShooter,
                splitVelocity);
        }
    }

    private void OnValidate()
    {
        splitBulletCount = Mathf.Max(0, splitBulletCount);
        spawnOffset = Mathf.Max(0f, spawnOffset);
    }
}
