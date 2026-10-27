using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Camera shooterCamera;
    [SerializeField] private Bullet bulletPrefab;

    [Tooltip("生成した弾を子オブジェクトにする親。未設定の場合はこのShooterを親にします。")]
    [SerializeField] private Transform bulletsParent;

    [Tooltip("衝突時に生成したエフェクトを格納するシーン上の親オブジェクト")]
    [SerializeField] private Transform impactEffectsParent;

    [Header("特殊弾プレハブ")]
    [Tooltip("外部IDが1のときに発射する分裂元弾。Bullet4を設定してください。")]
    [SerializeField] private Bullet splitBulletSourcePrefab;

    [Tooltip("外部IDが2のときに発射する弾")]
    [SerializeField] private Bullet mode2BulletPrefab;

    [Tooltip("外部IDが3のときに発射するホーミング弾。HBulletを設定してください。")]
    [SerializeField] private Bullet homingBulletPrefab;

    [Tooltip("ホーミング弾の速度を割る定数。2なら通常速度の1/2になります。")]
    [SerializeField, Min(0.0001f)] private float homingBulletSpeedDivisor = 2f;

    [Header("外部値による発射変更")]
    [Tooltip("外部から受信した値を保存します。-1なら通常処理です。")]
    [SerializeField] private int externalEffectMode = -1;

    [Tooltip("外部値が0のときに適用するダメージ倍率")]
    [SerializeField, Min(0f)] private float mode0DamageMultiplier = 2f;

    [Tooltip("外部値が1のときに適用するダメージ倍率")]
    [SerializeField, Min(0f)] private float mode1DamageMultiplier = 0.5f;

    [Tooltip("外部値が2のとき、通常のクールダウン加算値に掛ける倍率。1/3ならクールダウン時間が1/3になります。")]
    [SerializeField, Min(0f)] private float mode2CooldownMultiplier = 1f / 3f;

    [Header("プレイヤー")]
    [Tooltip("プレイヤーA=0、B=1、C=2")]
    [SerializeField, Range(0, 2)] private int playerIndex;

    [Header("通常弾")]
    [SerializeField, Min(0f)] private float bulletSpeed = 30f;
    [SerializeField] private Vector3 spawnOffset = Vector3.down;

    [Header("発射音")]
    [Tooltip("弾を発射するたびに再生する効果音")]
    [SerializeField] private AudioClip shotSound;

    [Tooltip("発射音の再生に使用するAudioSource。未設定の場合はShooterに自動追加します。")]
    [SerializeField] private AudioSource shotAudioSource;

    [SerializeField, Range(0f, 1f)] private float shotSoundVolume = 1f;

    [Tooltip("この距離以内では最大音量で聞こえます。")]
    [SerializeField, Min(0f)] private float shotSoundMinimumDistance = 1f;

    [Tooltip("この距離以上では聞こえなくなります。")]
    [SerializeField, Min(0.01f)] private float shotSoundMaximumDistance = 100f;

    [Header("発射間隔カウント")]
    [Tooltip("1秒間に減少するカウント数")]
    [SerializeField, Min(0.0001f)] private float countDecreasePerSecond = 1f;

    [Tooltip("通常時に1発撃つと加算されるカウント")]
    [SerializeField, Min(0f)] private float addedCountPattern1 = 1f;

    [Header("現在の発射待ち状態")]
    [SerializeField, Min(0f)] private float currentShotCount;

    public int PlayerIndex => playerIndex;
    public float CurrentShotCount => currentShotCount;
    public bool CanFire => currentShotCount <= 0f;
    public int ExternalEffectMode => externalEffectMode;

    /// <summary>
    /// 外部通信処理で受信した効果IDを保存します。
    /// -1または0～3以外の値では通常弾を発射します。
    /// </summary>
    public void SetExternalEffectMode(int value)
    {
        externalEffectMode = value;
    }

    public bool SetExternalPlayerId(int externalId)
    {
        int convertedIndex = externalId - 1;

        if (convertedIndex < 0 || convertedIndex > 2)
            return false;

        playerIndex = convertedIndex;
        return true;
    }

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        if (shooterCamera == null)
            shooterCamera = GetComponentInChildren<Camera>();

        if (bulletsParent == null)
            bulletsParent = transform;

        SetupShotAudioSource();
    }

    private void Update()
    {
        UpdateShotCount();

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
        float addedCount = addedCountPattern1;

        if (externalEffectMode == 2)
            addedCount *= Mathf.Max(0f, mode2CooldownMultiplier);

        currentShotCount += Mathf.Max(0f, addedCount);
    }

    public void ResetShotCount()
    {
        currentShotCount = 0f;
    }

    private void ShootNormalBullet()
    {
        Bullet selectedPrefab = SelectNormalBulletPrefab();

        if (selectedPrefab == null)
            return;

        Ray ray = shooterCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue());
        Vector3 direction = ray.direction.normalized;

        float damageMultiplier = 1f;

        if (externalEffectMode == 0)
            damageMultiplier = Mathf.Max(0f, mode0DamageMultiplier);
        else if (externalEffectMode == 1)
            damageMultiplier = Mathf.Max(0f, mode1DamageMultiplier);

        Bullet bullet = Instantiate(
            selectedPrefab,
            shooterCamera.transform.position + spawnOffset,
            Quaternion.LookRotation(direction),
            bulletsParent);

        bullet.Initialize(gameManager, playerIndex, this);
        bullet.SetImpactEffectsParent(impactEffectsParent);
        bullet.SetDamageMultiplier(damageMultiplier);

        if (bullet is Bullet4 splitSourceBullet)
        {
            splitSourceBullet.SetSplitVelocitySettings(
                bulletSpeed,
                Vector3.zero);
        }

        float selectedBulletSpeed = bulletSpeed;

        if (externalEffectMode == 3)
        {
            selectedBulletSpeed =
                bulletSpeed / Mathf.Max(
                    0.0001f,
                    homingBulletSpeedDivisor);
        }

        SetBulletVelocity(
            bullet.GetComponent<Rigidbody>(),
            direction,
            selectedBulletSpeed);

        PlayShotSound();
        AddShotCount();
    }

    private Bullet SelectNormalBulletPrefab()
    {
        if (externalEffectMode == 1 && splitBulletSourcePrefab != null)
            return splitBulletSourcePrefab;

        if (externalEffectMode == 2 && mode2BulletPrefab != null)
            return mode2BulletPrefab;

        if (externalEffectMode == 3 && homingBulletPrefab != null)
            return homingBulletPrefab;

        return bulletPrefab;
    }

    private void SetupShotAudioSource()
    {
        if (shotAudioSource == null)
        {
            shotAudioSource = GetComponent<AudioSource>();

            if (shotAudioSource == null)
                shotAudioSource = gameObject.AddComponent<AudioSource>();
        }

        shotAudioSource.playOnAwake = false;
        shotAudioSource.loop = false;
        shotAudioSource.spatialBlend = 1f;
        shotAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        shotAudioSource.minDistance = Mathf.Max(
            0f,
            shotSoundMinimumDistance);
        shotAudioSource.maxDistance = Mathf.Max(
            shotAudioSource.minDistance + 0.01f,
            shotSoundMaximumDistance);
    }

    private void PlayShotSound()
    {
        if (shotSound == null)
            return;

        SetupShotAudioSource();

        if (shotAudioSource != null)
            shotAudioSource.PlayOneShot(shotSound, shotSoundVolume);
    }

    private static void SetBulletVelocity(
        Rigidbody body,
        Vector3 direction,
        float speed)
    {
        if (body == null)
            return;

        Vector3 velocity = direction * speed;
        Bullet bullet = body.GetComponent<Bullet>();

        if (bullet != null)
            bullet.SetTravelVelocity(velocity);
        else
            body.linearVelocity = velocity;
    }

    private void OnValidate()
    {
        mode0DamageMultiplier = Mathf.Max(0f, mode0DamageMultiplier);
        mode1DamageMultiplier = Mathf.Max(0f, mode1DamageMultiplier);
        mode2CooldownMultiplier = Mathf.Max(0f, mode2CooldownMultiplier);
        homingBulletSpeedDivisor = Mathf.Max(
            0.0001f,
            homingBulletSpeedDivisor);
        countDecreasePerSecond = Mathf.Max(
            0.0001f,
            countDecreasePerSecond);
        addedCountPattern1 = Mathf.Max(0f, addedCountPattern1);
        currentShotCount = Mathf.Max(0f, currentShotCount);
        bulletSpeed = Mathf.Max(0f, bulletSpeed);
        shotSoundVolume = Mathf.Clamp01(shotSoundVolume);
        shotSoundMinimumDistance = Mathf.Max(
            0f,
            shotSoundMinimumDistance);
        shotSoundMaximumDistance = Mathf.Max(
            shotSoundMinimumDistance + 0.01f,
            shotSoundMaximumDistance);

        if (shotAudioSource != null)
            SetupShotAudioSource();
    }
}
