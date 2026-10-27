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
        hasTravelVelocity = velocity.sqrMagnitude > 0f;

        if (cachedRigidbody != null)
            cachedRigidbody.linearVelocity = velocity;
    }

    private void FixedUpdate()
    {
        if (!hasTravelVelocity || cachedRigidbody == null)
            return;

        cachedRigidbody.linearVelocity = travelVelocity;
    }
}
