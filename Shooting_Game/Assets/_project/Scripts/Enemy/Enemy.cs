using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Enemy : MonoBehaviour
{
    [Header("基本設定")]
    [Tooltip("この敵を破壊したShooterへ設定する効果ID。0ならShooterのIDを変更しません。")]
    [SerializeField, Min(0)] protected int effectId;

    [SerializeField, Min(1)] protected int maxHealth = 10;
    [SerializeField, Min(0)] protected int scoreValue = 100;

    [Header("現在の状態")]
    [Tooltip("現在のHP。実行中にInspectorで確認できます。")]
    [SerializeField] protected int currentHealth;

    [Tooltip("撃破済みかどうか。実行中にInspectorで確認できます。")]
    [SerializeField] protected bool isDead;

    public int EffectId => effectId;
    public int ScoreValue => scoreValue;
    public bool IsDead => isDead;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    protected virtual void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;
    }

    protected virtual void OnCollisionEnter(Collision collision)
    {
        Bullet bullet =
            collision.gameObject.GetComponentInParent<Bullet>();

        if (bullet != null)
            bullet.HitEnemy(this);
    }

    protected virtual void OnTriggerEnter(Collider other)
    {
        Bullet bullet = other.GetComponentInParent<Bullet>();

        if (bullet != null)
            bullet.HitEnemy(this);
    }

    public virtual void ReceiveDamage(
        int damage,
        Bullet attackerBullet)
    {
        if (isDead || damage <= 0)
            return;

        currentHealth = Mathf.Max(0, currentHealth - damage);

        if (currentHealth <= 0)
            Die(attackerBullet);
    }

    protected virtual void Die(Bullet attackerBullet)
    {
        if (isDead)
            return;

        isDead = true;
        currentHealth = 0;

        if (attackerBullet != null)
        {
            attackerBullet.AddScoreToOwner(scoreValue);
            attackerBullet.ApplyDefeatedEnemyEffect(effectId);
        }

        Debug.Log($"撃破された敵プレハブ: {gameObject.name}", gameObject);

        Destroy(gameObject);
    }

    protected virtual void OnValidate()
    {
        effectId = Mathf.Max(0, effectId);
        maxHealth = Mathf.Max(1, maxHealth);
        scoreValue = Mathf.Max(0, scoreValue);

        if (!Application.isPlaying)
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }
}
