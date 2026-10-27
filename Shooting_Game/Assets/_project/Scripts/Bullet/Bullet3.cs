using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet3 : Bullet
{
    private readonly HashSet<int> hitEnemyInstanceIds =
        new HashSet<int>();

    private Rigidbody cachedRigidbody;
    private Vector3 travelVelocity;
    private bool hasTravelVelocity;

    protected override void Awake()
    {
        base.Awake();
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

        if (!hitEnemyInstanceIds.Add(enemy.GetInstanceID()))
            return;

        SpawnImpactObjects();
        enemy.ReceiveDamage(Damage, this);
        RestoreTravelVelocity();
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
