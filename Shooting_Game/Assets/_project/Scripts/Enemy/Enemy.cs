using UnityEngine;
[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Enemy : MonoBehaviour
{
    [SerializeField, Min(1)] private int maxHealth = 10;
    [SerializeField, Min(0)] private int scoreValue = 100;
    private int currentHealth;
    private bool isDead;
    private void Awake() => currentHealth = maxHealth;
    private void OnCollisionEnter(Collision collision)
    {
        Bullet bullet = collision.gameObject.GetComponentInParent<Bullet>();
        if (bullet == null) return;
        TakeDamage(bullet.Damage, bullet.Owner);
        bullet.DestroyBullet();
    }
    private void TakeDamage(int damage, PlayerScore attacker)
    {
        if (isDead) return;
        currentHealth -= damage;
        if (currentHealth <= 0) Die(attacker);
    }
    private void Die(PlayerScore attacker)
    {
        if (isDead) return;
        isDead = true;
        currentHealth = 0;
        if (attacker != null) attacker.AddScore(scoreValue);
        Destroy(gameObject);
    }
}
