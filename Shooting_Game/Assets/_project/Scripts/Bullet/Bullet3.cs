using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet3 : Bullet
{
    private readonly HashSet<int> hitEnemyInstanceIds = new HashSet<int>();
    private Rigidbody cachedRigidbody;
    private Vector3 travelVelocity;
    private bool hasTravelVelocity;

    private void Awake()
    {
        cachedRigidbody = GetComponent<Rigidbody>();
    }

    public override void SetTravelVelocity(Vector3 velocity)
    {
        if (cachedRigidbody == null)
            cachedRigidbody = GetComponent<Rigidbody>();

        travelVelocity = velocity;
        hasTravelVelocity = velocity.sqrMagnitude > 0f;

        if (cachedRigidbody != null)
            cachedRigidbody.linearVelocity = velocity;
    }

    public override void HitEnemy(Enemy enemy)
    {
        if (enemy == null)
            return;

        int instanceId = enemy.GetInstanceID();

        // 同じEnemy個体には、この弾から二度以上ダメージを与えない。
        if (!hitEnemyInstanceIds.Add(instanceId))
            return;

        enemy.ReceiveDamage(Damage, this);
        RestoreTravelVelocity();
    }

    private void FixedUpdate()
    {
        // 衝突の反作用を受けても、指定された速度と軌道へ戻す。
        RestoreTravelVelocity();
    }

    private void RestoreTravelVelocity()
    {
        if (!hasTravelVelocity || cachedRigidbody == null)
            return;

        cachedRigidbody.linearVelocity = travelVelocity;
    }
}
