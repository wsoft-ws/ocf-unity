using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField, Min(0)] private int damage = 1;

    [Header("衝突時に生成する見た目用プレハブ")]
    [SerializeField] private GameObject impactEffectPrefab;

    [Header("衝突時に生成する音声用プレハブ")]
    [Tooltip("AudioSourceとImpactSoundPlayerが付いた、見た目と当たり判定のないプレハブ")]
    [SerializeField] private GameObject impactSoundPrefab;

    [Header("寿命")]
    [SerializeField, Min(0)] private int lifetimeFrames = 300;

    [Header("現在の残り寿命")]
    [SerializeField] private int remainingLifetimeFrames;

    private Transform impactEffectsParent;
    private Transform impactSoundsParent;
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
    public Transform ImpactSoundsParent => impactSoundsParent;

    protected virtual void Awake()
    {
        remainingLifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }

    protected virtual void Update()
    {
        if (isDestroyed)
            return;

        remainingLifetimeFrames--;

        if (remainingLifetimeFrames < 0)
            DestroyBullet();
    }

    public void Initialize(
        GameManager manager,
        int playerIndex,
        Shooter shooter)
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
        damage = Mathf.RoundToInt(
            damage * Mathf.Max(0f, multiplier));
    }

    public virtual void SetTravelVelocity(Vector3 velocity)
    {
        Rigidbody body = GetComponent<Rigidbody>();

        if (body != null)
            body.linearVelocity = velocity;
    }

    public virtual void HitEnemy(Enemy enemy)
    {
        if (enemy == null || isDestroyed)
            return;

        SpawnImpactObjects();
        enemy.ReceiveDamage(damage, this);
        DestroyBullet();
    }

    public void SetImpactEffectsParent(Transform parent)
    {
        impactEffectsParent = parent;
    }

    public void SetImpactSoundsParent(Transform parent)
    {
        impactSoundsParent = parent;
    }

    protected void SpawnImpactObjects()
    {
        SpawnImpactEffect();
        SpawnImpactSound();
    }

    protected void SpawnImpactEffect()
    {
        if (impactEffectPrefab == null)
            return;

        Instantiate(
            impactEffectPrefab,
            transform.position,
            transform.rotation,
            impactEffectsParent);
    }

    protected void SpawnImpactSound()
    {
        if (impactSoundPrefab == null)
            return;

        Instantiate(
            impactSoundPrefab,
            transform.position,
            Quaternion.identity,
            impactSoundsParent);
    }

    public void AddScoreToOwner(int amount)
    {
        if (HasOwner)
            gameManager.AddScore(ownerPlayerIndex, amount);
    }

    public void ApplyDefeatedEnemyEffect(int enemyEffectId)
    {
        if (enemyEffectId <= 0 || ownerShooter == null)
            return;

        ownerShooter.SetExternalEffectMode(enemyEffectId - 1);
    }

    public void DestroyBullet()
    {
        if (isDestroyed)
            return;

        isDestroyed = true;
        Destroy(gameObject);
    }

    protected virtual void OnValidate()
    {
        damage = Mathf.Max(0, damage);
        lifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }
}
