using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet2 : MonoBehaviour
{
    private GameManager gameManager;
    private int ownerPlayerIndex = -1;
    private bool isDestroyed;

    public int OwnerPlayerIndex => ownerPlayerIndex;

    public void Initialize(GameManager manager, int playerIndex)
    {
        gameManager = manager;
        ownerPlayerIndex = playerIndex;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (isDestroyed)
            return;

        Enemy enemy = collision.gameObject.GetComponentInParent<Enemy>();

        if (enemy != null)
            enemy.TryMark(gameManager, ownerPlayerIndex);

        DestroyBullet();
    }

    public void DestroyBullet()
    {
        if (isDestroyed)
            return;

        isDestroyed = true;
        Destroy(gameObject);
    }
}
