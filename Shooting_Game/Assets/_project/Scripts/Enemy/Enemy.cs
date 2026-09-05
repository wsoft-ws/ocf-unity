using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Enemy : MonoBehaviour
{
    [Header("サウンド")]
    [SerializeField]
    private SoundManager soundManager;

    [Header("自転速度の範囲")]
    [SerializeField, Min(0f)]
    private float minRotationSpeed = 30f;

    [SerializeField, Min(0f)]
    private float maxRotationSpeed = 180f;

    [Header("質量の範囲")]
    [SerializeField, Min(0.01f)]
    private float minMass = 0.5f;

    [SerializeField, Min(0.01f)]
    private float maxMass = 3f;

    [Header("体力")]
    [SerializeField, Min(1)]
    private int maximumHealth = 100;

    [SerializeField]
    private int currentHealth;

    [Header("部位Aの装甲")]
    [SerializeField, Min(0f)]
    private float partAArmorValue = 30f;

    [SerializeField, Range(0f, 1f)]
    private float partADamageReductionRate = 0.2f;

    [Header("部位Bの装甲")]
    [SerializeField, Min(0f)]
    private float partBArmorValue = 50f;

    [SerializeField, Range(0f, 1f)]
    private float partBDamageReductionRate = 0.5f;

    [Header("部位Cの装甲")]
    [SerializeField, Min(0f)]
    private float partCArmorValue = 20f;

    [SerializeField, Range(0f, 1f)]
    private float partCDamageReductionRate = 0.3f;

    [Header("ダメージを受けた時の関数")]
    [Tooltip(
        "0: 何もしない\n" +
        "1: ダメージ関数1\n" +
        "2: ダメージ関数2"
    )]
    [SerializeField, Min(0)]
    private int damageFunctionNumber = 0;

    [Header("ダメージ関数1・分裂設定")]
    [SerializeField]
    private Enemy splitEnemyPrefab;

    [Tooltip("分裂時に外側へ加える速度")]
    [SerializeField, Min(0f)]
    private float splitOutwardSpeed = 1f;

    [Header("ダメージを受けた弾の管理番号")]
    [SerializeField]
    private List<int> damagedBulletNumbers = new List<int>();

    [Header("現在の値・確認用")]
    [SerializeField]
    private float moveSpeed;

    [SerializeField]
    private float rotationSpeed;

    [SerializeField]
    private Vector3 moveDirection;

    [SerializeField]
    private Vector3 rotationAxis;

    [SerializeField]
    private bool isInitialized;

    [SerializeField]
    private bool isDestroyed;

    [Header("スコア")]
    [SerializeField]
    private ScoreManager scoreManager;

    [SerializeField, Min(0)]
    private int scoreValue = 100;

    private Rigidbody enemyRigidbody;

    public int CurrentHealth => currentHealth;
    public int MaximumHealth => maximumHealth;
    public Vector3 Position => transform.position;
    public Vector3 MoveDirection => moveDirection;
    public float MoveSpeed => moveSpeed;

    public Vector3 Velocity
    {
        get
        {
            if (enemyRigidbody == null)
            {
                return Vector3.zero;
            }

            return enemyRigidbody.linearVelocity;
        }
    }

    public Vector3 AngularVelocity
    {
        get
        {
            if (enemyRigidbody == null)
            {
                return Vector3.zero;
            }

            return enemyRigidbody.angularVelocity;
        }
    }

    private void Awake()
    {
        enemyRigidbody = GetComponent<Rigidbody>();

        enemyRigidbody.useGravity = false;
        enemyRigidbody.isKinematic = false;

        currentHealth = maximumHealth;

        if (soundManager == null)
        {
            soundManager =
                FindFirstObjectByType<SoundManager>();
        }

        if (soundManager == null)
        {
            Debug.LogWarning(
                "シーン内にSoundManagerが見つかりません。",
                this
            );
        }

        if (scoreManager == null)
        {
            scoreManager =
                FindFirstObjectByType<ScoreManager>();
        }

        if (scoreManager == null)
        {
            Debug.LogWarning(
                "シーン内にScoreManagerが見つかりません。",
                this
            );
        }
    }

    private void FixedUpdate()
    {
        if (!isInitialized || isDestroyed)
        {
            return;
        }

        enemyRigidbody.linearVelocity =
            moveDirection * moveSpeed;

        enemyRigidbody.angularVelocity =
            rotationAxis *
            rotationSpeed *
            Mathf.Deg2Rad;
    }

    /// <summary>
    /// EnemySpawnerから開始座標、移動方向、
    /// 移動速度を受け取って初期化します。
    /// </summary>
    public void Initialize(
        Vector3 initialPosition,
        Vector3 initialMoveDirection,
        float initialMoveSpeed)
    {
        transform.position = initialPosition;

        currentHealth = maximumHealth;
        damagedBulletNumbers.Clear();

        isDestroyed = false;
        isInitialized = false;

        if (initialMoveDirection.sqrMagnitude > 0f)
        {
            moveDirection =
                initialMoveDirection.normalized;
        }
        else
        {
            moveDirection = Vector3.back;
        }

        moveSpeed = Mathf.Max(
            0f,
            initialMoveSpeed
        );

        float minimumRotationSpeed = Mathf.Min(
            minRotationSpeed,
            maxRotationSpeed
        );

        float maximumRotationSpeed = Mathf.Max(
            minRotationSpeed,
            maxRotationSpeed
        );

        rotationSpeed = Random.Range(
            minimumRotationSpeed,
            maximumRotationSpeed
        );

        rotationAxis =
            Random.onUnitSphere.normalized;

        float minimumMass = Mathf.Min(
            minMass,
            maxMass
        );

        float maximumMass = Mathf.Max(
            minMass,
            maxMass
        );

        enemyRigidbody.mass = Random.Range(
            minimumMass,
            maximumMass
        );

        enemyRigidbody.linearVelocity =
            moveDirection * moveSpeed;

        enemyRigidbody.angularVelocity =
            rotationAxis *
            rotationSpeed *
            Mathf.Deg2Rad;

        isInitialized = true;

        Debug.Log(
            $"{name}を初期化しました。" +
            $" 位置: {initialPosition}," +
            $" 移動方向: {moveDirection}," +
            $" 移動速度: {moveSpeed}," +
            $" 自転速度: {rotationSpeed}," +
            $" 質量: {enemyRigidbody.mass}," +
            $" HP: {currentHealth}/{maximumHealth}," +
            $" ダメージ関数番号: {damageFunctionNumber}",
            this
        );
    }

    /// <summary>
    /// Bullet1から基本ダメージ、管理番号、
    /// 命中部位を受け取ります。
    /// 命中した部位の装甲値とダメージ軽減割合を使用して、
    /// 最終ダメージを計算します。
    /// </summary>
    public void ReceiveBulletDamage(
        int baseDamage,
        int sourceBulletNumber,
        EnemyPartType hitPart)
    {
        if (isDestroyed || baseDamage <= 0)
        {
            return;
        }

        if (damagedBulletNumbers.Contains(
            sourceBulletNumber
        ))
        {
            Debug.Log(
                $"{name}は管理番号{sourceBulletNumber}から" +
                "すでにダメージを受けています。",
                this
            );

            return;
        }

        damagedBulletNumbers.Add(
            sourceBulletNumber
        );

        GetArmorSettings(
            hitPart,
            out float armorValue,
            out float damageReductionRate
        );

        float reducedDamagePortion = Mathf.Min(
            baseDamage,
            armorValue
        );

        float penetrationDamagePortion = Mathf.Max(
            0f,
            baseDamage - armorValue
        );

        float calculatedDamage =
            reducedDamagePortion *
            (1f - damageReductionRate) +
            penetrationDamagePortion;

        int finalDamage =
            Mathf.RoundToInt(calculatedDamage);

        currentHealth = Mathf.Max(
            0,
            currentHealth - finalDamage
        );

        Debug.Log(
            $"{name}の{hitPart}に命中しました。" +
            $" 管理番号: {sourceBulletNumber}," +
            $" 基本ダメージ: {baseDamage}," +
            $" 装甲値: {armorValue}," +
            $" 軽減割合: {damageReductionRate:P0}," +
            $" 装甲で軽減される部分: " +
            $"{reducedDamagePortion}," +
            $" 装甲を超えた部分: " +
            $"{penetrationDamagePortion}," +
            $" 最終ダメージ: {finalDamage}," +
            $" 残りHP: {currentHealth}/{maximumHealth}",
            this
        );

        /*
         * HPを減らした後、敵を破壊する前に実行します。
         * そのため、各関数ではダメージ適用後のHP、
         * 現在位置、現在の速度を参照できます。
         */
        ExecuteDamageFunction(finalDamage);

        if (currentHealth <= 0)
        {
            DestroyEnemy();
        }
    }

    /// <summary>
    /// 命中部位に対応する装甲値と
    /// ダメージ軽減割合を取得します。
    /// </summary>
    private void GetArmorSettings(
        EnemyPartType hitPart,
        out float armorValue,
        out float damageReductionRate)
    {
        switch (hitPart)
        {
            case EnemyPartType.b:
                armorValue =
                    partBArmorValue;

                damageReductionRate =
                    partBDamageReductionRate;
                break;

            case EnemyPartType.c:
                armorValue =
                    partCArmorValue;

                damageReductionRate =
                    partCDamageReductionRate;
                break;

            case EnemyPartType.a:
            default:
                armorValue =
                    partAArmorValue;

                damageReductionRate =
                    partADamageReductionRate;
                break;
        }

        armorValue = Mathf.Max(
            0f,
            armorValue
        );

        damageReductionRate = Mathf.Clamp01(
            damageReductionRate
        );
    }

    /// <summary>
    /// 関数ナンバーに応じて、
    /// ダメージを受けた時の関数を実行します。
    /// </summary>
    private void ExecuteDamageFunction(
        int finalDamage)
    {
        if (damageFunctionNumber == 0)
        {
            // 何も実行しません。
            return;
        }

        if (damageFunctionNumber == 1)
        {
            ExecuteDamageFunction1(finalDamage);
            return;
        }

        if (damageFunctionNumber == 2)
        {
            ExecuteDamageFunction2(finalDamage);
            return;
        }

        Debug.LogWarning(
            $"{name}に未定義のダメージ関数ナンバーが" +
            $"設定されています。" +
            $" 関数ナンバー: {damageFunctionNumber}",
            this
        );
    }

    /// <summary>
    /// ダメージを受けた時の関数1です。
    /// damageFunctionNumberが1の場合に実行されます。
    /// </summary>
    /// <summary>
    /// 現在HPに応じて、自身を最大8個の小型Enemyへ分裂させます。 
    /// </summary>
    private void ExecuteDamageFunction1(
    int finalDamage){
         // 撃破されている場合は、分裂処理を行いません。
        // この後、ReceiveBulletDamage側のDestroyEnemyが実行されます。
        if (currentHealth <= 0)
        {
            return;
        }

        if (splitEnemyPrefab == null)
        {
            Debug.LogWarning(
                $"{name}に分裂先のEnemyプレハブが" +
                "登録されていません。",
                this
            );

            return;
        }

        /*
         * HPが8以下なら現在HPと同じ数を生成します。
         * HPが9以上なら8個生成します。
         */
         int spawnCount;

        if (currentHealth <= 8)
        {
            spawnCount = currentHealth;
        }
        else
        {
            spawnCount = 8;
        }

        int inheritedHealth;
        int inheritedScore;

        if (currentHealth <= 8)
        {
            // HPが8以下の場合、子のHPはすべて1です。
            inheritedHealth = 1;

            // 子1体あたりのスコアです。
            inheritedScore = scoreValue / 8;
        }
        else
        {
            // HPとスコアを8で割った商を子へ継承します。
            inheritedHealth = currentHealth / 8;
            inheritedScore = scoreValue / 8;
        }

        Vector3 parentPosition =
            transform.position;

        Quaternion parentRotation =
            transform.rotation;   

        Vector3 parentScale =
            transform.lossyScale;

        Vector3 parentVelocity =
            enemyRigidbody != null
                ? enemyRigidbody.linearVelocity
                : Vector3.zero;

        /*
         * 8個の配置番号です。
         *
         * (-, -, -) から (+, +, +) までの
         * 立方体の8つの領域へ配置します。
         */
        Vector3[] localDirections =
        {
            new Vector3(-1f, -1f, -1f),
            new Vector3( 1f, -1f, -1f),
            new Vector3(-1f,  1f, -1f),
            new Vector3( 1f,  1f, -1f),
            new Vector3(-1f, -1f,  1f),
            new Vector3( 1f, -1f,  1f),
            new Vector3(-1f,  1f,  1f),
            new Vector3( 1f,  1f,  1f)
        };

        for (int i = 0; i < spawnCount; i++)
        {
            /*
             * 親の各辺を半分にした立方体の中心は、
             * 親の中心から各軸方向へ親サイズの1/4だけ
             * 移動した位置になります。
             */
            Vector3 localOffset = new Vector3(
                localDirections[i].x * parentScale.x * 0.25f,
                localDirections[i].y * parentScale.y * 0.25f,
                localDirections[i].z * parentScale.z * 0.25f
            );

            Vector3 worldOffset =
                parentRotation * localOffset;

            Vector3 spawnPosition =
                parentPosition + worldOffset;

            Vector3 outwardDirection; 

            if (worldOffset.sqrMagnitude > 0f)
            {
                outwardDirection =
                    worldOffset.normalized;
            }
            else
            {
                outwardDirection = Vector3.zero;
            }

            /*
             * 親の速度を引き継ぎながら、
             * 親の中心から子の生成位置へ向かう速度を加えます。
             */
            Vector3 childVelocity =
                parentVelocity +
                outwardDirection * splitOutwardSpeed;

            Enemy spawnedEnemy = Instantiate(
                splitEnemyPrefab,
                spawnPosition,
                parentRotation
            );

            /*
             * 子は親の半分の大きさにします。
             * これにより8個生成した場合、2×2×2で
             * 元の立方体と同じ大きさを形成します。
             */
            spawnedEnemy.transform.localScale =
                parentScale * 0.5f;

            /*
             * Initializeで子の移動方向と移動速度を設定します。
             */
            Vector3 childMoveDirection;

            if (childVelocity.sqrMagnitude > 0f)
            {
                childMoveDirection =
                    childVelocity.normalized;
            }
            else
            {
                childMoveDirection = Vector3.zero;
            }

            spawnedEnemy.Initialize(
                spawnPosition,
                childMoveDirection,
                childVelocity.magnitude
            );

             /*
             * Initialize後に親の角度を再設定します。
             */
            spawnedEnemy.transform.rotation =
                 parentRotation;

            /*
             * 子のHPとスコアを設定します。
             * 同じEnemyクラス内なのでprivateフィールドも
             * 別インスタンスに対して設定できます。
             */
            spawnedEnemy.maximumHealth =
                Mathf.Max(1, inheritedHealth);

            spawnedEnemy.currentHealth =
                spawnedEnemy.maximumHealth;

            spawnedEnemy.scoreValue =
                Mathf.Max(0, inheritedScore);

            Debug.Log(
                $"{name}から子Enemyを生成しました。" +
                $" 番号: {i + 1}/{spawnCount}," +
                $" HP: {spawnedEnemy.currentHealth}," +
                $" スコア: {spawnedEnemy.scoreValue}," +
                $" 位置: {spawnPosition}," +
                $" 速度: {childVelocity}",
                spawnedEnemy
            );
        }

        /*
         * HPが8以下の場合だけ、生成しなかった個数に応じて
         * スコアをその場で獲得します。
         *
         * (8 - 生成数) × 親のスコア / 8
         */
        if (currentHealth <= 8)
        {
            int immediateScore =
                (8 - spawnCount) * scoreValue / 8;

            if (immediateScore > 0)
            {
                if (scoreManager != null)
                {
                    scoreManager.AddScore(
                        immediateScore
                    );
                }
                else
                {
                    Debug.LogWarning(
                        "ScoreManagerを取得できなかったため、" +
                        $"分裂時のスコア{immediateScore}を" +
                        "加算できません。",
                        this
                    );
                }
            }

            Debug.Log(
                $"{name}が{spawnCount}個に分裂しました。" +
                $" 即時獲得スコア: {immediateScore}," +
                $" 子1体のスコア: {inheritedScore}",
                this
            );
        }
        else
        {
            Debug.Log(
                $"{name}が8個に分裂しました。" +
                $" 子1体のHP: {inheritedHealth}," +
                $" 子1体のスコア: {inheritedScore}",
                this
            );
        }    

        /*
         * 通常のDestroyEnemyは呼び出しません。
         * 呼び出すと親のscoreValueが丸ごと加算されるためです。
         */
        DestroyAfterSplit();
    }

    /// <summary>
    /// ダメージを受けた時の関数2です。
    /// damageFunctionNumberが2の場合に実行されます。
    /// </summary>
    private void ExecuteDamageFunction2(
        int finalDamage)
    {
        Vector3 currentPosition =
            transform.position;

        Vector3 currentVelocity =
            enemyRigidbody.linearVelocity;

        Debug.Log(
            $"ダメージ関数2を実行しました。" +
            $" 敵: {name}," +
            $" 最終ダメージ: {finalDamage}," +
            $" 現在HP: {currentHealth}/{maximumHealth}," +
            $" 現在位置: {currentPosition}," +
            $" 速度ベクトル: {currentVelocity}",
            this
        );

        /*
         * 関数2で実行したい処理を
         * ここに記述してください。
         *
         * 参照例:
         *
         * int health = currentHealth;
         * Vector3 position = transform.position;
         * Vector3 velocity =
         *     enemyRigidbody.linearVelocity;
         */
    }

    /// <summary>
    /// 分裂後の親Enemyを、スコアを加算せずに破壊します。
    /// </summary>
    private void DestroyAfterSplit()
    {
        if (isDestroyed)
        {
            return;
        }

        isDestroyed = true;
        isInitialized = false;

        if (enemyRigidbody != null)
        {
            enemyRigidbody.linearVelocity =
                Vector3.zero;

            enemyRigidbody.angularVelocity =
                Vector3.zero;
        }

        Debug.Log(
            $"{name}を分裂後に破壊します。",
            this
        );

        /*
         * 通常のDestroyEnemy()は呼びません。
         * 通常の破壊処理を使うと、
         * 親のscoreValueが追加で加算されるためです。
         */
        Destroy(gameObject);
    }


    private void OnCollisionEnter(
        Collision collision)
    {
        Enemy otherEnemy =
            collision.gameObject
                .GetComponentInParent<Enemy>();

        if (otherEnemy == null ||
            otherEnemy == this)
        {
            return;
        }

        Debug.Log(
            $"{name}が{otherEnemy.name}と衝突しました。" +
            $" 現在速度: " +
            $"{enemyRigidbody.linearVelocity}",
            this
        );
    }

    private void DestroyEnemy()
    {
        if (isDestroyed)
        {
            return;
        }

        isDestroyed = true;
        isInitialized = false;

        enemyRigidbody.linearVelocity =
            Vector3.zero;

        enemyRigidbody.angularVelocity =
            Vector3.zero;

        Debug.Log(
            $"{name}の体力が0になりました。",
            this
        );

        if (soundManager != null)
        {
            soundManager.PlayEnemyDestroyedSE();
        }
        else
        {
            Debug.LogWarning(
                "SoundManagerを取得できなかったため、" +
                "敵撃破SEを再生できません。",
                this
            );
        }

        if (scoreManager != null)
        {
            scoreManager.AddScore(scoreValue);
        }
        else
        {
            Debug.LogWarning(
                "ScoreManagerを取得できなかったため、" +
                "スコアを加算できません。",
                this
            );
        }

        Destroy(gameObject);
    }
}