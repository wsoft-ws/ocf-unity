using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour
{
    private const int BuffCount = 4;

    private const int AttackPowerBuffIndex = 0;
    private const int FireRateBuffIndex = 1;
    private const int PiercingBulletBuffIndex = 2;
    private const int ScatterBulletBuffIndex = 3;

    private const float AttackPowerMultiplier = 1.5f;

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Camera shooterCamera;
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private Bullet2 markingBulletPrefab;

    [Header("特殊弾プレハブ")]
    [Tooltip("貫通弾バフ発動中に、一定確率で発射される弾")]
    [SerializeField] private Bullet piercingBulletPrefab;

    [Tooltip("飛散弾バフ発動中に発射される弾")]
    [SerializeField] private Bullet scatterBulletPrefab;

    [Header("貫通弾設定")]
    [Tooltip("貫通弾が発射される確率。0.2なら20%")]
    [SerializeField, Range(0f, 1f)]
    private float piercingBulletProbability = 0.2f;

    [Header("プレイヤー")]
    [Tooltip("プレイヤーA=0、B=1、C=2")]
    [SerializeField, Range(0, 2)] private int playerIndex;

    [Header("通常弾")]
    [SerializeField, Min(0f)] private float bulletSpeed = 30f;
    [SerializeField] private Vector3 spawnOffset = Vector3.down;

    [Header("マーキング弾")]
    [SerializeField, Min(0f)] private float markingBulletSpeed = 30f;

    [Header("発射間隔カウント")]
    [Tooltip("1秒間に減少するカウント数")]
    [SerializeField, Min(0.0001f)]
    private float countDecreasePerSecond = 1f;

    [Tooltip("通常時に1発撃つと加算されるカウント")]
    [SerializeField, Min(0f)]
    private float addedCountPattern1 = 1f;

    [Tooltip("発射速度上昇バフ中に1発撃つと加算されるカウント")]
    [SerializeField, Min(0f)]
    private float addedCountPattern2 = 0.5f;

    [Header("現在の発射待ち状態")]
    [SerializeField, Min(0f)] private float currentShotCount;

    [Header("バフ残り時間")]
    [Tooltip("0=攻撃力上昇、1=発射速度上昇、2=貫通弾、3=飛散弾")]
    [SerializeField]
    private float[] buffRemainingTimes = new float[BuffCount];

    private Vector3 previousParentPosition;
    private Vector3 parentVelocity;
    private bool hasPreviousPosition;

    public float CurrentShotCount => currentShotCount;
    public bool CanFire => currentShotCount <= 0f;
    public float[] BuffRemainingTimes => buffRemainingTimes;
    public bool IsAttackPowerBuffActive => IsBuffActive(AttackPowerBuffIndex);
    public bool IsFireRateBuffActive => IsBuffActive(FireRateBuffIndex);
    public bool IsPiercingBulletBuffActive => IsBuffActive(PiercingBulletBuffIndex);
    public bool IsScatterBulletBuffActive => IsBuffActive(ScatterBulletBuffIndex);
    public float CurrentAttackPowerMultiplier =>
        IsAttackPowerBuffActive ? AttackPowerMultiplier : 1f;

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        if (shooterCamera == null)
            shooterCamera = GetComponentInChildren<Camera>();

        EnsureBuffArray();

        if (gameManager != null && gameManager.CameraParent != null)
        {
            previousParentPosition = gameManager.CameraParent.position;
            hasPreviousPosition = true;
        }
    }

    private void OnValidate()
    {
        EnsureBuffArray();
    }

    private void Update()
    {
        UpdateParentVelocity();
        UpdateShotCount();
        UpdateBuffTimes();

        if (gameManager == null ||
            !gameManager.CanShoot ||
            shooterCamera == null ||
            !shooterCamera.isActiveAndEnabled ||
            !CanFire)
        {
            return;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            ShootNormalBullet();
            return;
        }

        if (Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame ||
             Keyboard.current.numpadEnterKey.wasPressedThisFrame))
        {
            ShootMarkingBullet();
        }
    }

    private void EnsureBuffArray()
    {
        if (buffRemainingTimes != null &&
            buffRemainingTimes.Length == BuffCount)
        {
            return;
        }

        float[] newBuffRemainingTimes = new float[BuffCount];

        if (buffRemainingTimes != null)
        {
            int copyCount = Mathf.Min(
                buffRemainingTimes.Length,
                newBuffRemainingTimes.Length);

            for (int i = 0; i < copyCount; i++)
            {
                newBuffRemainingTimes[i] =
                    Mathf.Max(0f, buffRemainingTimes[i]);
            }
        }

        buffRemainingTimes = newBuffRemainingTimes;
    }

    private void UpdateBuffTimes()
    {
        EnsureBuffArray();

        for (int i = 0; i < buffRemainingTimes.Length; i++)
        {
            if (buffRemainingTimes[i] <= 0f)
            {
                buffRemainingTimes[i] = 0f;
                continue;
            }

            buffRemainingTimes[i] = Mathf.Max(
                0f,
                buffRemainingTimes[i] - Time.deltaTime);
        }
    }

    private void UpdateShotCount()
    {
        if (currentShotCount <= 0f)
        {
            currentShotCount = 0f;
            return;
        }

        currentShotCount = Mathf.Max(
            0f,
            currentShotCount - countDecreasePerSecond * Time.deltaTime);
    }

    private void AddShotCount()
    {
        float addedCount = IsFireRateBuffActive
            ? addedCountPattern2
            : addedCountPattern1;

        currentShotCount += Mathf.Max(0f, addedCount);
    }

    public void AddBuff(int buffIndex, float duration)
    {
        EnsureBuffArray();

        if (buffIndex < 0 || buffIndex >= BuffCount)
        {
            Debug.LogWarning($"存在しないバフ番号です: {buffIndex}", this);
            return;
        }

        duration = Mathf.Max(0f, duration);

        if (buffIndex == PiercingBulletBuffIndex)
        {
            buffRemainingTimes[ScatterBulletBuffIndex] = 0f;
        }
        else if (buffIndex == ScatterBulletBuffIndex)
        {
            buffRemainingTimes[PiercingBulletBuffIndex] = 0f;
        }

        buffRemainingTimes[buffIndex] = duration;
    }

    public void AddBuffTime(int buffIndex, float addedDuration)
    {
        EnsureBuffArray();

        if (buffIndex < 0 || buffIndex >= BuffCount)
        {
            Debug.LogWarning($"存在しないバフ番号です: {buffIndex}", this);
            return;
        }

        float newDuration =
            buffRemainingTimes[buffIndex] + Mathf.Max(0f, addedDuration);

        AddBuff(buffIndex, newDuration);
    }

    public void RemoveBuff(int buffIndex)
    {
        EnsureBuffArray();

        if (buffIndex < 0 || buffIndex >= BuffCount)
            return;

        buffRemainingTimes[buffIndex] = 0f;
    }

    public void RemoveAllBuffs()
    {
        EnsureBuffArray();

        for (int i = 0; i < buffRemainingTimes.Length; i++)
            buffRemainingTimes[i] = 0f;
    }

    public bool IsBuffActive(int buffIndex)
    {
        EnsureBuffArray();

        return buffIndex >= 0 &&
               buffIndex < BuffCount &&
               buffRemainingTimes[buffIndex] > 0f;
    }

    public float GetBuffRemainingTime(int buffIndex)
    {
        EnsureBuffArray();

        if (buffIndex < 0 || buffIndex >= BuffCount)
            return 0f;

        return buffRemainingTimes[buffIndex];
    }

    public void ResetShotCount()
    {
        currentShotCount = 0f;
    }

    private void UpdateParentVelocity()
    {
        if (gameManager == null || gameManager.CameraParent == null)
        {
            parentVelocity = Vector3.zero;
            hasPreviousPosition = false;
            return;
        }

        Vector3 currentPosition = gameManager.CameraParent.position;

        if (!hasPreviousPosition || Time.deltaTime <= 0f)
        {
            previousParentPosition = currentPosition;
            parentVelocity = Vector3.zero;
            hasPreviousPosition = true;
            return;
        }

        parentVelocity =
            (currentPosition - previousParentPosition) / Time.deltaTime;
        previousParentPosition = currentPosition;
    }

    private void ShootNormalBullet()
    {
        Bullet selectedPrefab = SelectNormalBulletPrefab();

        if (selectedPrefab == null)
            return;

        Ray ray = shooterCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue());
        Vector3 direction = ray.direction.normalized;

        Bullet bullet = Instantiate(
            selectedPrefab,
            shooterCamera.transform.position + spawnOffset,
            Quaternion.LookRotation(direction));

        bullet.Initialize(gameManager, playerIndex);
        bullet.SendMessage(
            "SetDamageMultiplier",
            CurrentAttackPowerMultiplier,
            SendMessageOptions.DontRequireReceiver);

        SetBulletVelocity(
            bullet.GetComponent<Rigidbody>(),
            direction,
            bulletSpeed);

        AddShotCount();
    }

    private Bullet SelectNormalBulletPrefab()
    {
        if (IsScatterBulletBuffActive && scatterBulletPrefab != null)
            return scatterBulletPrefab;

        if (IsPiercingBulletBuffActive &&
            piercingBulletPrefab != null &&
            Random.value < piercingBulletProbability)
        {
            return piercingBulletPrefab;
        }

        return bulletPrefab;
    }

    private void ShootMarkingBullet()
    {
        if (markingBulletPrefab == null)
            return;

        Vector2 screenPosition = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        Ray ray = shooterCamera.ScreenPointToRay(screenPosition);
        Vector3 direction = ray.direction.normalized;

        Bullet2 bullet = Instantiate(
            markingBulletPrefab,
            shooterCamera.transform.position + spawnOffset,
            Quaternion.LookRotation(direction));

        bullet.Initialize(gameManager, playerIndex);
        SetBulletVelocity(
            bullet.GetComponent<Rigidbody>(),
            direction,
            markingBulletSpeed);

        AddShotCount();
    }

    private void SetBulletVelocity(
        Rigidbody body,
        Vector3 direction,
        float speed)
    {
        if (body == null)
            return;

        Vector3 velocity = direction * speed + parentVelocity;

        Bullet bullet = body.GetComponent<Bullet>();
        if (bullet != null)
            bullet.SetTravelVelocity(velocity);
        else
            body.linearVelocity = velocity;
    }
}
