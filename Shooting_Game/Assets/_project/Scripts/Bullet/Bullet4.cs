using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet4 : Bullet
{
    [Header("着弾時の分裂設定")]
    [SerializeField] private SplitBullet splitBulletPrefab;
    [SerializeField, Min(0)] private int splitBulletCount = 2;
    [SerializeField, Min(0f)] private float spawnOffset = 0.2f;

    private Rigidbody cachedRigidbody;
    private bool hasImpacted;
    private float splitBulletTravelSpeed;
    private Vector3 inheritedParentVelocity;
    private bool hasSplitVelocitySettings;

    protected override void Awake()
    {
        base.Awake();
        cachedRigidbody = GetComponent<Rigidbody>();
    }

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

        float speed = hasSplitVelocitySettings
            ? splitBulletTravelSpeed
            : cachedRigidbody != null
                ? cachedRigidbody.linearVelocity.magnitude
                : 0f;

        Vector3 parentVelocity = hasSplitVelocitySettings
            ? inheritedParentVelocity
            : Vector3.zero;

        Vector3 impactPosition = transform.position;

        SpawnImpactObjects();
        enemy.ReceiveDamage(Damage, this);
        SpawnSplitBullets(impactPosition, speed, parentVelocity);
        DestroyBullet();
    }

    private void SpawnSplitBullets(
        Vector3 impactPosition,
        float speed,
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

            SplitBullet splitBullet = Instantiate(
                splitBulletPrefab,
                impactPosition + direction * spawnOffset,
                Quaternion.LookRotation(direction),
                transform.parent);

            splitBullet.InitializeSplitBullet(
                GameManager,
                OwnerPlayerIndex,
                OwnerShooter,
                direction * speed + parentVelocity);

            splitBullet.SetImpactEffectsParent(
                ImpactEffectsParent);
            splitBullet.SetImpactSoundsParent(
                ImpactSoundsParent);
            splitBullet.SetHitRadiusMultiplier(
                HitRadiusMultiplier);
            splitBullet.SetMaxDistance(
                MaxDistance,
                DistanceOrigin);
        }
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        splitBulletCount = Mathf.Max(0, splitBulletCount);
        spawnOffset = Mathf.Max(0f, spawnOffset);
    }
}
