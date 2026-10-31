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

    [Header("軌跡")]
    [Tooltip("設定すると、弾の通った跡に光る軌跡を描きます。色は弾のマテリアルの発光色(なければ基本色)から取ります。")]
    [SerializeField] private Material trailMaterial;
    [Tooltip("軌跡が消えるまでの秒数。長いほど尾が伸びます。")]
    [SerializeField, Min(0f)] private float trailTime = 0.25f;
    [Tooltip("軌跡の根元の太さ。弾のスケールに掛けます(1で弾の直径と同じ)。")]
    [SerializeField, Min(0f)] private float trailWidth = 0.8f;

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
        SetupTrail();
    }

    private void SetupTrail()
    {
        if (trailMaterial == null || trailTime <= 0f)
            return;

        TrailRenderer trail = GetComponent<TrailRenderer>();
        if (trail == null)
            trail = gameObject.AddComponent<TrailRenderer>();

        Color color = GetTrailColor();
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });

        trail.sharedMaterial = trailMaterial;
        trail.time = trailTime;
        trail.widthMultiplier = trailWidth * transform.lossyScale.x;
        trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        trail.colorGradient = gradient;
        trail.minVertexDistance = 0.1f;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
    }

    // 弾の色に合わせる。頂点色は1を超えられないので、明るさはtrailMaterial側(加算合成・HDRの基本色)で出す
    private Color GetTrailColor()
    {
        Renderer ownRenderer = GetComponent<MeshRenderer>();
        Material material = ownRenderer != null ? ownRenderer.sharedMaterial : null;
        if (material == null)
            return Color.white;

        Color color = material.IsKeywordEnabled("_EMISSION") && material.HasProperty("_EmissionColor")
            ? material.GetColor("_EmissionColor")
            : material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
        float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        if (max > 1f)
            color /= max;
        color.a = 1f;
        return color;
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
        trailTime = Mathf.Max(0f, trailTime);
        trailWidth = Mathf.Max(0f, trailWidth);
        lifetimeFrames = Mathf.Max(0, lifetimeFrames);
    }
}
