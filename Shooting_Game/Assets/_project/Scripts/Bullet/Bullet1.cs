using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
public class Bullet1 : MonoBehaviour
{
    [Header("弾の設定")]
    [SerializeField, Min(0f)]
    private float speed = 20f;

    [SerializeField, Min(0.1f)]
    private float lifeTime = 5f;

    [Header("基本ダメージ")]
    [SerializeField, Min(0)]
    private int attack = 10;

    [Header("命中時に生成する演出Prefab")]
    [SerializeField]
    private Bullet0 collisionPrefab;

    [Header("管理情報・確認用")]
    [SerializeField]
    private int bulletNumber;

    [SerializeField]
    private Vector3 currentVelocity;

    private Rigidbody bulletRigidbody;
    private bool hasCollided;

    public int BulletNumber => bulletNumber;
    public int Attack => attack;

    private void Awake()
    {
        bulletRigidbody =
            GetComponent<Rigidbody>();

        bulletRigidbody.useGravity = false;
        bulletRigidbody.isKinematic = false;
    }

    public void Initialize(
        Vector3 direction,
        Vector3 inheritedVelocity,
        int inheritedBulletNumber)
    {
        direction.Normalize();

        bulletNumber =
            inheritedBulletNumber;

        transform.forward =
            direction;

        currentVelocity =
            direction * speed +
            inheritedVelocity;

        bulletRigidbody.linearVelocity =
            currentVelocity;

        Debug.Log(
            $"Bullet1を初期化しました。" +
            $" 管理番号: {bulletNumber}," +
            $" 基本ダメージ: {attack}," +
            $" 速度: {currentVelocity}",
            this
        );

        Destroy(gameObject, lifeTime);
    }

    private void OnCollisionEnter(
        Collision collision)
    {
        if (hasCollided)
        {
            return;
        }

        // 実際に衝突したColliderから
        // 部位情報を取得する
        EnemyHitPart hitPart =
            collision.collider
                .GetComponent<EnemyHitPart>();

        // EnemyまたはBossの部位でなければ何もしない
        if (hitPart == null)
        {
            return;
        }

        Vector3 hitPosition =
            transform.position;

        if (collision.contactCount > 0)
        {
            ContactPoint contact =
                collision.GetContact(0);

            hitPosition =
                contact.point;
        }

        bool isBoss =
            collision.collider.CompareTag("Boss") ||
            collision.collider.transform.root.CompareTag("Boss");

        if (isBoss)
        {
            Boss boss =
                hitPart.GetComponentInParent<Boss>();

            if (boss == null)
            {
                Debug.LogWarning(
                    $"{hitPart.name}はBossタグですが、" +
                    "親にBossコンポーネントがありません。",
                    hitPart
                );

                return;
            }

            hasCollided = true;

            // Bullet1ではダメージ計算をせず、
            // 基本ダメージ・管理番号・部位をBossへ渡す
            boss.ReceiveBulletDamage(
                attack,
                bulletNumber,
                hitPart.PartType
            );

            Debug.Log(
                $"管理番号{bulletNumber}の弾が" +
                $"{boss.name}の{hitPart.PartType}に命中しました。" +
                $" 基本ダメージ: {attack}",
                boss
            );
        }
        else
        {
            // 部位の親からEnemy本体を取得する
            Enemy enemy =
                hitPart.GetComponentInParent<Enemy>();

            if (enemy == null)
            {
                Debug.LogWarning(
                    $"{hitPart.name}にEnemyHitPartがありますが、" +
                    "親にEnemyコンポーネントがありません。",
                    hitPart
                );

                return;
            }

            hasCollided = true;

            // Bullet1ではダメージ計算をせず、
            // 基本ダメージ・管理番号・部位をEnemyへ渡す
            enemy.ReceiveBulletDamage(
                attack,
                bulletNumber,
                hitPart.PartType
            );

            Debug.Log(
                $"管理番号{bulletNumber}の弾が" +
                $"{enemy.name}の{hitPart.PartType}に命中しました。" +
                $" 基本ダメージ: {attack}",
                enemy
            );
        }

        SpawnCollisionEffect(
            hitPosition
        );

        Destroy(gameObject);
    }

    private void SpawnCollisionEffect(
        Vector3 spawnPosition)
    {
        if (collisionPrefab == null)
        {
            return;
        }

        Bullet0 spawnedEffect =
            Instantiate(
                collisionPrefab,
                spawnPosition,
                Quaternion.identity
            );

        spawnedEffect.Initialize(
            bulletNumber
        );
    }
}
