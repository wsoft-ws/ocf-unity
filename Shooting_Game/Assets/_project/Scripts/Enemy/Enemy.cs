using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class Enemy : MonoBehaviour
{
    [Header("基本設定")]
    [Tooltip("Enemyプレハブの種類を判定するID")]
    [SerializeField, Min(0)] private int enemyTypeId;
    [SerializeField, Min(1)] private int maxHealth = 10;
    [SerializeField, Min(0)] private int scoreValue = 100;

    [Header("マーキング時の見た目")]
    [SerializeField] private Color playerAColor = Color.red;
    [SerializeField] private Color playerBColor = Color.blue;
    [SerializeField] private Color playerCColor = Color.green;
    [SerializeField, Min(0f)] private float emissionIntensity = 4f;

    private int currentHealth;
    private bool isDead;
    private bool isMarked;
    private int markedByPlayerIndex = -1;
    private long markingOrder = -1;
    private Enemy sourcePrefab;
    private GameManager registeredGameManager;
    private Renderer[] cachedRenderers;
    private MaterialPropertyBlock propertyBlock;

    public bool IsMarked => isMarked;
    public int MarkedByPlayerIndex => markedByPlayerIndex;
    public long MarkingOrder => markingOrder;
    public Enemy SourcePrefab => sourcePrefab;
    public int ScoreValue => scoreValue;
    public int EnemyTypeId => enemyTypeId;

    private void Awake()
    {
        currentHealth = maxHealth;
        cachedRenderers = GetComponentsInChildren<Renderer>(true);
        propertyBlock = new MaterialPropertyBlock();
    }

    public void InitializeEnemyType(Enemy prefab)
    {
        sourcePrefab = prefab;

        if (prefab != null)
            enemyTypeId = prefab.EnemyTypeId;
    }

    public bool TryMark(GameManager gameManager, int playerIndex)
    {
        if (isDead || isMarked || gameManager == null)
            return false;

        if (playerIndex < 0 || playerIndex > 2)
            return false;

        // 種類別IDが1以上のEnemyはマーキング対象外。
        if (enemyTypeId >= 1)
            return false;

        if (sourcePrefab == null)
        {
            Debug.LogWarning(
                $"{name}の生成元プレハブが設定されていないため、マーキングできません。",
                this);
            return false;
        }

        long order = gameManager.RegisterMarkedEnemy(
            this,
            sourcePrefab,
            playerIndex,
            scoreValue);

        if (order < 0)
            return false;

        isMarked = true;
        markedByPlayerIndex = playerIndex;
        markingOrder = order;
        registeredGameManager = gameManager;

        maxHealth *= 3;
        currentHealth = maxHealth;

        ApplyMarkedAppearance(GetPlayerMarkColor(playerIndex));
        return true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        Bullet bullet = collision.gameObject.GetComponentInParent<Bullet>();

        if (bullet != null)
            bullet.HitEnemy(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        Bullet bullet = other.GetComponentInParent<Bullet>();

        if (bullet != null)
            bullet.HitEnemy(this);
    }

    public void ReceiveDamage(int damage, Bullet attackerBullet)
    {
        if (isDead || damage <= 0)
            return;

        currentHealth -= damage;

        if (currentHealth <= 0)
            Die(attackerBullet);
    }

    private void Die(Bullet attackerBullet)
    {
        if (isDead)
            return;

        isDead = true;
        currentHealth = 0;

        UnregisterMark();

        if (attackerBullet != null)
        {
            attackerBullet.AddScoreToOwner(scoreValue);
            attackerBullet.OnEnemyDefeated(enemyTypeId);
        }

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        UnregisterMark();
    }

    private void UnregisterMark()
    {
        if (!isMarked)
            return;

        if (registeredGameManager != null)
            registeredGameManager.UnregisterMarkedEnemy(this);

        isMarked = false;
        registeredGameManager = null;
    }

    private Color GetPlayerMarkColor(int playerIndex)
    {
        switch (playerIndex)
        {
            case 0: return playerAColor;
            case 1: return playerBColor;
            case 2: return playerCColor;
            default: return Color.white;
        }
    }

    private void ApplyMarkedAppearance(Color color)
    {
        if (cachedRenderers == null)
            return;

        Color emissionColor = color * emissionIntensity;

        foreach (Renderer targetRenderer in cachedRenderers)
        {
            if (targetRenderer == null)
                continue;

            targetRenderer.GetPropertyBlock(propertyBlock);
            Material sharedMaterial = targetRenderer.sharedMaterial;

            if (sharedMaterial != null && sharedMaterial.HasProperty("_EmissionColor"))
                propertyBlock.SetColor("_EmissionColor", emissionColor);

            if (sharedMaterial != null && sharedMaterial.HasProperty("_BaseColor"))
                propertyBlock.SetColor("_BaseColor", color);
            else if (sharedMaterial != null && sharedMaterial.HasProperty("_Color"))
                propertyBlock.SetColor("_Color", color);

            targetRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
