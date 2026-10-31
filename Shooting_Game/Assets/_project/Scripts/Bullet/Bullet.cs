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
    public bool HasOwner => ownerShooter != null ||
                            (gameManager != null && ownerPlayerIndex >= 0);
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
        if (amount <= 0)
            return;

        // 通常経路。Shooter内でスコア倍率を適用する。
        if (ownerShooter != null)
        {
            ownerShooter.AddScore(amount);
            return;
        }

        // 古いInitialize(manager, playerIndex)を使う弾との互換用。
        // Shooterがないため、この経路では倍率を適用できない。
        if (gameManager != null && ownerPlayerIndex >= 0)
            gameManager.AddScore(ownerPlayerIndex, amount);
    }

    // mantle側のelementarioKinds(apps/mantle/missions.go)と対応する並び。
    private static readonly string[] ElementarioHitKinds =
    {
        "elementario_red",
        "elementario_green",
        "elementario_blue",
        "elementario_yellow",
        "elementario_purple"
    };

    public void ApplyDefeatedEnemyEffect(int enemyEffectId, string hitKind)
    {
        if (ownerShooter == null)
            return;

        // shuttleへ撃破報告。sniperミッション(命中率)の集計にもここが必要。
        // エレメンタリオ(1〜5)はEnemy.hitKindを無視してID由来の名前を優先する。
        ownerShooter.RecordShotHit(
            enemyEffectId >= 1 && enemyEffectId <= 5
                ? ElementarioHitKinds[enemyEffectId - 1]
                : string.IsNullOrWhiteSpace(hitKind) ? "asteroid" : hitKind.Trim());

        if (enemyEffectId <= 0)
            return;

        // ID 5は弾頭変更ではなく、次回以降のスコア倍率を+1する。
        if (enemyEffectId == 5)
        {
            ownerShooter.IncreaseScoreMultiplier(1);
            return;
        }

        // ID 1～4は従来どおり外部モード0～3へ変換する。
        if (enemyEffectId >= 1 && enemyEffectId <= 4)
            ownerShooter.ApplyElementarioWarhead(enemyEffectId - 1);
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
