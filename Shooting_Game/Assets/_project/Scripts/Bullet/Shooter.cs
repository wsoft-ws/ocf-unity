using UnityEngine;
using UnityEngine.InputSystem;

public class Shooter : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private ShuttleSessionController shuttleSessionController;
    [SerializeField] private Camera shooterCamera;
    [SerializeField] private Bullet bulletPrefab;

    [SerializeField] private Transform bulletsParent;
    [SerializeField] private Transform impactEffectsParent;

    [Header("特殊弾プレハブ")]
    [SerializeField] private Bullet splitBulletSourcePrefab;
    [SerializeField] private Bullet mode2BulletPrefab;
    [SerializeField] private Bullet homingBulletPrefab;
    [SerializeField, Min(0.0001f)] private float homingBulletSpeedDivisor = 2f;

    [Header("外部値による発射変更")]
    [SerializeField] private int externalEffectMode = -1;
    [SerializeField, Min(0f)] private float mode0DamageMultiplier = 2f;
    [SerializeField, Min(0f)] private float mode1DamageMultiplier = 0.5f;
    [SerializeField, Min(0f)] private float mode2CooldownMultiplier = 1f / 3f;

    [Header("スコア倍率")]
    [Tooltip("獲得する基本スコアに掛ける値。初期値は10です。")]
    [SerializeField, Min(0)] private int scoreMultiplier = 10;

    [Header("プレイヤー")]
    [SerializeField, Range(0, 2)] private int playerIndex;

    [Header("Shuttleから割り当てられた状態")]
    [SerializeField] private int podId = -1;
    [SerializeField] private bool shuttleAimValid;
    [SerializeField, Range(0f, 1f)] private float shuttleAimX = 0.5f;
    [SerializeField, Range(0f, 1f)] private float shuttleAimY = 0.5f;
    [SerializeField] private string shuttleScreen = "center";

    [Header("デバッグ入力")]
    [SerializeField] private bool allowMouseFire = true;

    [Header("通常弾")]
    [SerializeField, Min(0f)] private float bulletSpeed = 30f;
    [SerializeField] private Vector3 spawnOffset = Vector3.down;

    [Header("発射音")]
    [SerializeField] private AudioClip shotSound;
    [SerializeField] private AudioSource shotAudioSource;
    [SerializeField, Range(0f, 1f)] private float shotSoundVolume = 1f;
    [SerializeField, Min(0f)] private float shotSoundMinimumDistance = 1f;
    [SerializeField, Min(0.01f)] private float shotSoundMaximumDistance = 100f;

    [Header("発射間隔カウント")]
    [SerializeField, Min(0.0001f)] private float countDecreasePerSecond = 1f;
    [SerializeField, Min(0f)] private float addedCountPattern1 = 1f;

    [Header("現在の発射待ち状態")]
    [SerializeField, Min(0f)] private float currentShotCount;

    public int PlayerIndex => playerIndex;
    public int PodId => podId;
    public float CurrentShotCount => currentShotCount;
    public bool CanFire => currentShotCount <= 0f;
    public int ExternalEffectMode => externalEffectMode;
    public int ScoreMultiplier => scoreMultiplier;

    private void Awake()
    {
        if (gameManager == null)
            gameManager = FindFirstObjectByType<GameManager>();

        if (shuttleSessionController == null)
            shuttleSessionController = FindFirstObjectByType<ShuttleSessionController>();

        if (shooterCamera == null)
            shooterCamera = GetComponentInChildren<Camera>();

        if (bulletsParent == null)
            bulletsParent = transform;

        SetupShotAudioSource();
    }

    private void Update()
    {
        UpdateShotCount();

        if (!allowMouseFire || !CanShootNow() || Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        ShootAtScreenPosition(Mouse.current.position.ReadValue());
    }

    public void AddScore(int baseScore)
    {
        if (baseScore <= 0 || gameManager == null)
            return;

        long multipliedScore = (long)baseScore * scoreMultiplier;
        int finalScore = multipliedScore > int.MaxValue
            ? int.MaxValue
            : (int)multipliedScore;

        gameManager.AddScore(playerIndex, finalScore);

        int currentTotalScore = gameManager.GetScore(playerIndex);

        Debug.Log(
            $"スコア加算: Player={playerIndex}, " +
            $"基本スコア={baseScore}, " +
            $"倍率={scoreMultiplier}, " +
            $"加算スコア={finalScore}, " +
            $"現在の合計スコア={currentTotalScore}",
            this);
    }

    public void IncreaseScoreMultiplier(int amount)
    {
        if (amount <= 0)
            return;

        scoreMultiplier = Mathf.Max(0, scoreMultiplier + amount);

        Debug.Log(
            $"Player {playerIndex}のスコア倍率が{scoreMultiplier}になりました。",
            this);
    }

    public void ResetScoreMultiplier()
    {
        scoreMultiplier = 10;
    }

    public void ConfigureShuttlePod(
        ShuttleSessionController controller,
        int assignedPodId,
        int warheadId)
    {
        shuttleSessionController = controller;
        podId = assignedPodId;
        externalEffectMode = warheadId;
        shuttleAimValid = false;
        shuttleAimX = 0.5f;
        shuttleAimY = 0.5f;
        shuttleScreen = GetScreenNameForPlayer(playerIndex);
        ResetShotCount();
        ResetScoreMultiplier();
    }

    public void ReceiveShuttleAim(ShuttleSessionController.AimEventData data)
    {
        if (data == null || data.podId != podId)
            return;

        shuttleAimValid = data.valid;
        if (!data.valid) return;

        shuttleAimX = Mathf.Clamp01(data.x);
        shuttleAimY = Mathf.Clamp01(data.y);
        shuttleScreen = data.screen;
    }

    public void ReceiveShuttleShot(ShuttleSessionController.ShotEventData data)
    {
        if (data == null || data.podId != podId || !data.valid ||
            !IsScreenAssignedToThisShooter(data.screen) || !CanShootNow())
            return;

        externalEffectMode = data.warheadId;
        shuttleAimValid = true;
        shuttleAimX = Mathf.Clamp01(data.x);
        shuttleAimY = Mathf.Clamp01(data.y);
        shuttleScreen = data.screen;
        ShootAtNormalizedPosition(shuttleAimX, shuttleAimY);
    }

    public void SetExternalEffectMode(int value)
    {
        externalEffectMode = value;
    }

    public void ApplyElementarioWarhead(int warheadId)
    {
        externalEffectMode = warheadId;

        if (shuttleSessionController != null && podId >= 0)
            shuttleSessionController.SendElementario(podId, warheadId);
    }

    public bool SetExternalPlayerId(int externalId)
    {
        int convertedIndex = externalId - 1;
        if (convertedIndex < 0 || convertedIndex > 2) return false;
        playerIndex = convertedIndex;
        return true;
    }

    public void ResetShotCount()
    {
        currentShotCount = 0f;
    }

    private bool CanShootNow()
    {
        return gameManager != null && gameManager.CanShoot &&
               shooterCamera != null && shooterCamera.isActiveAndEnabled && CanFire;
    }

    private void ShootAtNormalizedPosition(float x, float y)
    {
        if (shooterCamera == null) return;

        Rect rect = shooterCamera.pixelRect;
        ShootAtScreenPosition(new Vector2(
            rect.xMin + Mathf.Clamp01(x) * rect.width,
            rect.yMin + Mathf.Clamp01(y) * rect.height));
    }

    private void ShootAtScreenPosition(Vector2 screenPosition)
    {
        if (!CanShootNow()) return;

        Bullet selectedPrefab = SelectNormalBulletPrefab();
        if (selectedPrefab == null) return;

        Vector3 direction = shooterCamera.ScreenPointToRay(screenPosition).direction.normalized;
        Bullet bullet = Instantiate(
            selectedPrefab,
            shooterCamera.transform.position + spawnOffset,
            Quaternion.LookRotation(direction),
            bulletsParent);

        bullet.Initialize(gameManager, playerIndex, this);
        bullet.SetImpactEffectsParent(impactEffectsParent);
        bullet.SetDamageMultiplier(GetDamageMultiplier());

        if (bullet is Bullet4 splitSourceBullet)
            splitSourceBullet.SetSplitVelocitySettings(bulletSpeed, Vector3.zero);

        float speed = externalEffectMode == 3
            ? bulletSpeed / Mathf.Max(0.0001f, homingBulletSpeedDivisor)
            : bulletSpeed;

        SetBulletVelocity(bullet.GetComponent<Rigidbody>(), direction, speed);
        PlayShotSound();
        AddShotCount();
    }

    private float GetDamageMultiplier()
    {
        if (externalEffectMode == 0) return Mathf.Max(0f, mode0DamageMultiplier);
        if (externalEffectMode == 1) return Mathf.Max(0f, mode1DamageMultiplier);
        return 1f;
    }

    private Bullet SelectNormalBulletPrefab()
    {
        if (externalEffectMode == 1 && splitBulletSourcePrefab != null) return splitBulletSourcePrefab;
        if (externalEffectMode == 2 && mode2BulletPrefab != null) return mode2BulletPrefab;
        if (externalEffectMode == 3 && homingBulletPrefab != null) return homingBulletPrefab;
        return bulletPrefab;
    }

    private void UpdateShotCount()
    {
        currentShotCount = Mathf.Max(
            0f,
            currentShotCount - countDecreasePerSecond * Time.deltaTime);
    }

    private void AddShotCount()
    {
        float amount = addedCountPattern1;
        if (externalEffectMode == 2)
            amount *= Mathf.Max(0f, mode2CooldownMultiplier);
        currentShotCount += Mathf.Max(0f, amount);
    }

    private bool IsScreenAssignedToThisShooter(string screen)
    {
        return string.Equals(
            GetScreenNameForPlayer(playerIndex),
            screen,
            System.StringComparison.OrdinalIgnoreCase);
    }

    private static string GetScreenNameForPlayer(int index)
    {
        switch (index)
        {
            case 0: return "left";
            case 1: return "center";
            case 2: return "right";
            default: return "center";
        }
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
        shotAudioSource.minDistance = Mathf.Max(0f, shotSoundMinimumDistance);
        shotAudioSource.maxDistance = Mathf.Max(
            shotAudioSource.minDistance + 0.01f,
            shotSoundMaximumDistance);
    }

    private void PlayShotSound()
    {
        if (shotSound == null) return;
        SetupShotAudioSource();
        shotAudioSource.PlayOneShot(shotSound, shotSoundVolume);
    }

    private static void SetBulletVelocity(Rigidbody body, Vector3 direction, float speed)
    {
        if (body == null) return;
        Vector3 velocity = direction * speed;
        Bullet bullet = body.GetComponent<Bullet>();
        if (bullet != null) bullet.SetTravelVelocity(velocity);
        else body.linearVelocity = velocity;
    }

    private void OnValidate()
    {
        playerIndex = Mathf.Clamp(playerIndex, 0, 2);
        scoreMultiplier = Mathf.Max(0, scoreMultiplier);
        mode0DamageMultiplier = Mathf.Max(0f, mode0DamageMultiplier);
        mode1DamageMultiplier = Mathf.Max(0f, mode1DamageMultiplier);
        mode2CooldownMultiplier = Mathf.Max(0f, mode2CooldownMultiplier);
        homingBulletSpeedDivisor = Mathf.Max(0.0001f, homingBulletSpeedDivisor);
        countDecreasePerSecond = Mathf.Max(0.0001f, countDecreasePerSecond);
        addedCountPattern1 = Mathf.Max(0f, addedCountPattern1);
        currentShotCount = Mathf.Max(0f, currentShotCount);
        bulletSpeed = Mathf.Max(0f, bulletSpeed);
        shotSoundVolume = Mathf.Clamp01(shotSoundVolume);
        shotSoundMinimumDistance = Mathf.Max(0f, shotSoundMinimumDistance);
        shotSoundMaximumDistance = Mathf.Max(
            shotSoundMinimumDistance + 0.01f,
            shotSoundMaximumDistance);

        if (shotAudioSource != null)
            SetupShotAudioSource();
    }
}
