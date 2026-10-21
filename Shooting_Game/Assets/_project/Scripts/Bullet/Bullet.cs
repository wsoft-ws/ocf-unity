using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Bullet : MonoBehaviour
{
    private const int BuffCount = 4;

    [Header("弾の設定")]
    [SerializeField, Min(0)] private int damage = 1;

    [Header("Enemy撃破時のバフ")]
    [Tooltip("EnemyTypeId 1～4に対応するバフの効果時間。配列0がバフ1、配列1がバフ2、配列2がバフ3、配列3がバフ4")]
    [SerializeField]
    private float[] buffDurations = new float[BuffCount]
    {
        10f, 10f, 10f, 10f
    };

    private GameManager gameManager;
    private int ownerPlayerIndex = -1;
    private bool isDestroyed;

    public int Damage => damage;
    public GameManager GameManager => gameManager;
    public int OwnerPlayerIndex => ownerPlayerIndex;
    public bool HasOwner => gameManager != null && ownerPlayerIndex >= 0;

    public void Initialize(GameManager manager, int playerIndex)
    {
        gameManager = manager;
        ownerPlayerIndex = playerIndex;
    }

    public void SetDamageMultiplier(float multiplier)
    {
        damage = Mathf.RoundToInt(damage * Mathf.Max(0f, multiplier));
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

        enemy.ReceiveDamage(damage, this);
        DestroyBullet();
    }

    public void AddScoreToOwner(int amount)
    {
        if (HasOwner)
            gameManager.AddScore(ownerPlayerIndex, amount);
    }

    public void OnEnemyDefeated(int enemyTypeId)
    {
        int buffIndex = enemyTypeId - 1;
        if (buffIndex < 0 || buffIndex >= BuffCount)
            return;

        EnsureBuffDurationArray();
        float duration = Mathf.Max(0f, buffDurations[buffIndex]);
        if (duration <= 0f)
            return;

        Shooter[] shooters = FindObjectsByType<Shooter>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None);

        foreach (Shooter shooter in shooters)
        {
            if (shooter != null)
                shooter.AddBuff(buffIndex, duration);
        }
    }

    private void EnsureBuffDurationArray()
    {
        if (buffDurations != null && buffDurations.Length == BuffCount)
            return;

        float[] newDurations = { 10f, 10f, 10f, 10f };
        if (buffDurations != null)
        {
            int count = Mathf.Min(buffDurations.Length, newDurations.Length);
            for (int i = 0; i < count; i++)
                newDurations[i] = Mathf.Max(0f, buffDurations[i]);
        }
        buffDurations = newDurations;
    }

    private void OnValidate()
    {
        EnsureBuffDurationArray();
        for (int i = 0; i < buffDurations.Length; i++)
            buffDurations[i] = Mathf.Max(0f, buffDurations[i]);
    }

    public void DestroyBullet()
    {
        if (isDestroyed)
            return;

        isDestroyed = true;
        Destroy(gameObject);
    }
}
