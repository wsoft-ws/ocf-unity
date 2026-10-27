using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class SplitBullet : Bullet
{
    private Rigidbody cachedRigidbody;
    private Vector3 travelVelocity;
    private bool hasTravelVelocity;

    protected override void Awake()
    {
        base.Awake();
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    public void InitializeSplitBullet(
        GameManager manager,
        int playerIndex,
        Shooter ownerShooter,
        Vector3 velocity)
    {
        Initialize(manager, playerIndex, ownerShooter);
        SetTravelVelocity(velocity);
    }

    public override void SetTravelVelocity(Vector3 velocity)
    {
        if (cachedRigidbody == null)
            cachedRigidbody = GetComponent<Rigidbody>();

        travelVelocity = velocity;
        hasTravelVelocity = velocity.sqrMagnitude > Mathf.Epsilon;

        if (cachedRigidbody != null)
            cachedRigidbody.linearVelocity = velocity;
    }

    public override void HitEnemy(Enemy enemy)
    {
        if (enemy == null)
            return;

        // 効果IDが0以外の敵にはダメージを与えず、
        // 命中エフェクト・命中音も生成せず、そのまま飛び続ける。
        if (enemy.EffectId != 0)
        {
            RestoreTravelVelocity();
            return;
        }

        // 効果IDが0の敵には通常の命中処理を適用する。
        base.HitEnemy(enemy);
    }

    private void FixedUpdate()
    {
        RestoreTravelVelocity();
    }

    private void RestoreTravelVelocity()
    {
        if (!hasTravelVelocity || cachedRigidbody == null)
            return;

        cachedRigidbody.linearVelocity = travelVelocity;
    }
}
