using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField, Min(0)] private int damage = 1;

    [Header("衝突時に生成するプレハブ")]
    [Tooltip("敵との衝突時に、弾の現在位置へ生成するプレハブ")]
    [SerializeField] private GameObject impactEffectPrefab;
    [Tooltip("生成したプレハブを格納する親。未設定ならシーン直下へ生成します。")]
    [SerializeField] private Transform impactEffectsParent;

    [Header("寿命")]
    [SerializeField, Min(0)] private int lifetimeFrames = 300;
    [Header("現在の残り寿命")]
    [SerializeField] private int remainingLifetimeFrames;

    private GameManager gameManager;
    private Shooter ownerShooter;
    private int ownerPlayerIndex = -1;
    private bool isDestroyed;

    public int Damage => damage;
    public GameManager GameManager => gameManager;
    public Shooter OwnerShooter => ownerShooter;
    public int OwnerPlayerIndex => ownerPlayerIndex;
    public bool HasOwner => gameManager != null && ownerPlayerIndex >= 0;
    public int RemainingLifetimeFrames => remainingLifetimeFrames;
    public Transform ImpactEffectsParent => impactEffectsParent;

    protected virtual void Awake()
    {
        remainingLifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }

    protected virtual void Update()
    {
        if (isDestroyed) return;
        remainingLifetimeFrames--;
        if (remainingLifetimeFrames < 0) DestroyBullet();
    }

    public void Initialize(GameManager manager, int playerIndex, Shooter shooter)
    {
        gameManager = manager;
        ownerPlayerIndex = playerIndex;
        ownerShooter = shooter;
    }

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
        SpawnImpactEffect();
        enemy.ReceiveDamage(damage, this);
        DestroyBullet();
    }

    public void SetImpactEffectsParent(Transform parent)
    {
        impactEffectsParent = parent;
    }

    protected void SpawnImpactEffect()
    {
        if (impactEffectPrefab == null) return;
        Instantiate(impactEffectPrefab, transform.position, transform.rotation, impactEffectsParent);
    }

    public void AddScoreToOwner(int amount)
    {
        if (HasOwner) gameManager.AddScore(ownerPlayerIndex, amount);
    }

    public void ApplyDefeatedEnemyEffect(int enemyEffectId)
    {
        if (enemyEffectId <= 0 || ownerShooter == null) return;
        ownerShooter.SetExternalEffectMode(enemyEffectId - 1);
    }

    public void DestroyBullet()
    {
        if (isDestroyed) return;
        isDestroyed = true;
        Destroy(gameObject);
    }

    protected virtual void OnValidate()
    {
        damage = Mathf.Max(0, damage);
        lifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }
}
