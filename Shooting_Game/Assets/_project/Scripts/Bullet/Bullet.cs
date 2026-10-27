using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField, Min(0)] private int damage = 1;

    private GameManager gameManager;
    private Shooter ownerShooter;
    private int ownerPlayerIndex = -1;
    private bool isDestroyed;

    public int Damage => damage;
    public GameManager GameManager => gameManager;
    public Shooter OwnerShooter => ownerShooter;
    public int OwnerPlayerIndex => ownerPlayerIndex;
    public bool HasOwner => gameManager != null && ownerPlayerIndex >= 0;

    public void Initialize(
        GameManager manager,
        int playerIndex,
        Shooter shooter)
    {
        gameManager = manager;
        ownerPlayerIndex = playerIndex;
        ownerShooter = shooter;
    }

    // 既存コードとの互換用。Shooterを渡せる場所では3引数版を使用する。
    public void Initialize(GameManager manager, int playerIndex)
    {
        Initialize(manager, playerIndex, null);
    }

    public void SetDamageMultiplier(float multiplier)
    {
        damage = Mathf.RoundToInt(damage * Mathf.Max(0f, multiplier));
    }

    public virtual void SetTravelVelocity(Vector3 velocity)
    {
        Rigidbody body = GetComponent<Rigidbody>();
        if (body != null) body.linearVelocity = velocity;
    }

    public virtual void HitEnemy(Enemy enemy)
    {
        if (enemy == null || isDestroyed) return;
        enemy.ReceiveDamage(damage, this);
        DestroyBullet();
    }

    public void AddScoreToOwner(int amount)
    {
        if (HasOwner) gameManager.AddScore(ownerPlayerIndex, amount);
    }

    public void ApplyDefeatedEnemyEffect(int enemyEffectId)
    {
        if (enemyEffectId <= 0 || ownerShooter == null)
            return;

        ownerShooter.SetExternalEffectMode(enemyEffectId - 1);
    }

    public void DestroyBullet()
    {
        if (isDestroyed) return;
        isDestroyed = true;
        Destroy(gameObject);
    }
}
