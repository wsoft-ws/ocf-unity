using UnityEngine;
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet : MonoBehaviour
{
    [SerializeField, Min(0)] private int damage = 1;
    private PlayerScore owner;
    private bool isDestroyed;
    public int Damage => damage;
    public PlayerScore Owner => owner;
    public void Initialize(PlayerScore bulletOwner) => owner = bulletOwner;
    public void DestroyBullet()
    {
        if (isDestroyed) return;
        isDestroyed = true;
        Destroy(gameObject);
    }
}
