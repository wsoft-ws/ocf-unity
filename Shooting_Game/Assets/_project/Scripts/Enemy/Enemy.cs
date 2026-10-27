using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Enemy : MonoBehaviour
{
    [Header("基本設定")]
    [Tooltip("この敵を破壊したShooterへ設定する効果ID。0ならShooterのIDを変更しません。")]
    [SerializeField, Min(0)] private int effectId;

    [SerializeField, Min(1)] private int maxHealth = 10;
    [SerializeField, Min(0)] private int scoreValue = 100;

    private int currentHealth;
    private bool isDead;

    public int EffectId => effectId;
    public int ScoreValue => scoreValue;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    private void OnCollisionEnter(Collision collision)
    {
        Bullet bullet = collision.gameObject.GetComponentInParent<Bullet>();
        if (bullet != null) bullet.HitEnemy(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        Bullet bullet = other.GetComponentInParent<Bullet>();
        if (bullet != null) bullet.HitEnemy(this);
    }

    public void ReceiveDamage(int damage, Bullet attackerBullet)
    {
        if (isDead || damage <= 0) return;

        currentHealth -= damage;
        if (currentHealth <= 0) Die(attackerBullet);
    }

    private void Die(Bullet attackerBullet)
    {
        if (isDead) return;

        isDead = true;
        currentHealth = 0;

        if (attackerBullet != null)
        {
            attackerBullet.AddScoreToOwner(scoreValue);
            attackerBullet.ApplyDefeatedEnemyEffect(effectId);
        }

        Destroy(gameObject);
    }

    private void OnValidate()
    {
        effectId = Mathf.Max(0, effectId);
        maxHealth = Mathf.Max(1, maxHealth);
        scoreValue = Mathf.Max(0, scoreValue);
    }
}
