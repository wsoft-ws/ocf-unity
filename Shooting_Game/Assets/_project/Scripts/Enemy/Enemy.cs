using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Enemy : MonoBehaviour
{
    [Header("基本設定")]
    [Tooltip("この敵を破壊したShooterへ設定する効果ID。0ならShooterのIDを変更しません。")]
    [SerializeField, Min(0)] protected int effectId;

    [Tooltip("撃破時にshuttleへ報告する種類名。コレクション対象のデブリならmantleのdebrisKinds(apps/mantle/collection.go)と同じ名前、" +
        "それ以外(撃ってほしくない小惑星など)は\"asteroid\"にします。effectIdが1以上(エレメンタリオ)の場合はこの値は使われません。")]
    [SerializeField] protected string hitKind = "asteroid";

    [SerializeField, Min(1)] protected int maxHealth = 10;
    [SerializeField, Min(0)] protected int scoreValue = 100;

    [Header("見た目")]
    [Tooltip("設定すると、このモデルを子として生成し、自分のRendererを非表示にします。当たり判定は自分のColliderのままです。")]
    [SerializeField] private GameObject visualModelPrefab;
    [Tooltip("設定すると、見た目のモデルのマテリアルをすべてこれに置き換えます。モデルのインポート設定のマテリアルに頼らず、発光などを確実に反映させるために使います。")]
    [SerializeField] private Material visualModelMaterial;
    [Tooltip("見た目のモデルに掛ける倍率。0.5で、2×2×2のモデルが直径1の球と同じ大きさになります。")]
    [SerializeField, Min(0f)] private float visualModelScale = 0.5f;

    [Header("被弾時の効果音")]
    [Tooltip("弾が当たったときに鳴らす音。未設定なら鳴らしません(弾の着弾音は別に鳴ります)。距離に関係なく聞こえるよう2Dで鳴らします。")]
    [SerializeField] private AudioClip hitSound;
    [SerializeField, Range(0f, 1f)] private float hitSoundVolume = 1f;

    [Header("WAVE管理")]
    [Tooltip("WAVE1中に生成された敵をWAVE3開始時に削除します。")]
    [SerializeField] private bool destroyWave1EnemyAtWave3 = true;

    [Header("現在の状態")]
    [Tooltip("現在のHP。実行中にInspectorで確認できます。")]
    [SerializeField] protected int currentHealth;

    [Tooltip("撃破済みかどうか。実行中にInspectorで確認できます。")]
    [SerializeField] protected bool isDead;

    [Tooltip("この敵がWAVE1中に生成されたかどうか。")]
    [SerializeField] private bool spawnedDuringWave1;

    public int EffectId => effectId;
    public string HitKind => hitKind;
    public int ScoreValue => scoreValue;
    public bool IsDead => isDead;
    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    private GameManager enemyGameManager;

    protected virtual void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;

        enemyGameManager = FindFirstObjectByType<GameManager>();

        spawnedDuringWave1 =
            enemyGameManager != null &&
            enemyGameManager.CurrentState == GameManager.GameState.Wave1;

        ApplyVisualModel();
    }

    private void ApplyVisualModel()
    {
        if (visualModelPrefab == null)
            return;

        foreach (Renderer ownRenderer in GetComponents<Renderer>())
            ownRenderer.enabled = false;

        GameObject model = Instantiate(visualModelPrefab, transform);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * visualModelScale;

        if (visualModelMaterial != null)
        {
            foreach (Renderer modelRenderer in model.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = modelRenderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = visualModelMaterial;
                modelRenderer.sharedMaterials = materials;
            }
        }

        // モデル側にColliderがあると、弾との当たり判定が変わってしまう
        foreach (Collider modelCollider in model.GetComponentsInChildren<Collider>())
            Destroy(modelCollider);
    }

    protected virtual void Update()
    {
        CheckWaveRemoval();
    }

    private void CheckWaveRemoval()
    {
        if (isDead ||
            !destroyWave1EnemyAtWave3 ||
            !spawnedDuringWave1 ||
            enemyGameManager == null)
        {
            return;
        }

        if (enemyGameManager.CurrentState != GameManager.GameState.Wave3)
            return;

        RemoveForWaveChange();
    }

    protected virtual void RemoveForWaveChange()
    {
        if (isDead)
            return;

        isDead = true;
        currentHealth = 0;

        Debug.Log(
            $"WAVE1で生成された敵をWAVE3開始時に削除しました: {gameObject.name}",
            gameObject);

        Destroy(gameObject);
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

        PlayHitSound();
        currentHealth = Mathf.Max(0, currentHealth - damage);

        if (currentHealth <= 0)
            Die(attackerBullet);
    }

    // 撃破されると自分はすぐ消えるので、鳴らし終わるまで残る別のオブジェクトで鳴らす
    private void PlayHitSound()
    {
        if (hitSound == null)
            return;

        GameObject soundObject = new GameObject($"{name}_HitSound");
        soundObject.transform.position = transform.position;
        AudioSource source = soundObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.PlayOneShot(hitSound, hitSoundVolume);
        Destroy(soundObject, hitSound.length + 0.1f);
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
            attackerBullet.ApplyDefeatedEnemyEffect(effectId, hitKind);
        }

        Debug.Log(
            $"撃破された敵プレハブ: {gameObject.name}",
            gameObject);

        Destroy(gameObject);
    }

    protected virtual void OnValidate()
    {
        effectId = Mathf.Max(0, effectId);
        maxHealth = Mathf.Max(1, maxHealth);
        scoreValue = Mathf.Max(0, scoreValue);
        visualModelScale = Mathf.Max(0f, visualModelScale);

        if (string.IsNullOrWhiteSpace(hitKind))
            hitKind = "asteroid";

        if (!Application.isPlaying)
            currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
    }
}
