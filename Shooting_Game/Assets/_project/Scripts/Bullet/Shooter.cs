using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Shooter : MonoBehaviour
{
    public enum InspectorDebugScreen
    {
        Left,
        Center,
        Right
    }

    [Header("参照")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private ShuttleSessionController shuttleSessionController;
    [SerializeField] private Camera shooterCamera;

    [Header("画面別Camera")]
    [Tooltip("left画面に対応するCamera")]
    [SerializeField] private Camera leftCamera;
    [Tooltip("center画面に対応するCamera")]
    [SerializeField] private Camera centerCamera;
    [Tooltip("right画面に対応するCamera")]
    [SerializeField] private Camera rightCamera;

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
    [SerializeField, Min(0f)] private float mode2CooldownMultiplier = 1f / 3f;

    [Header("スコア倍率")]
    [SerializeField, Min(0)] private int scoreMultiplier = 10;

    [Header("プレイヤー")]
    [SerializeField, Range(0, 2)] private int playerIndex;

    [Header("Shuttleから割り当てられた状態")]
    [SerializeField] private int podId = -1;
    [SerializeField] private bool shuttleAimValid;
    [SerializeField, Range(0f, 1f)] private float shuttleAimX = 0.5f;
    [SerializeField, Range(0f, 1f)] private float shuttleAimY = 0.5f;
    [SerializeField] private string shuttleScreen = "center";

    [Header("Aimポインタ表示")]
    [Tooltip("このShooter専用のポインタ。Shooterごとに別オブジェクトを設定してください。")]
    [SerializeField] private RectTransform aimPointer;
    [Tooltip("Aim Pointerに付いているImage。未設定の場合は自動取得します。")]
    [SerializeField] private Image aimPointerImage;
    [Tooltip("externalEffectModeが範囲外、または対応画像が未設定の場合のカーソル画像")]
    [SerializeField] private Sprite defaultPointerSprite;
    [Tooltip("添字がexternalEffectMode（warheadId）に対応します。Element 0がID 0です。")]
    [SerializeField] private Sprite[] pointerSpritesByWarheadId = new Sprite[4];
    [SerializeField] private RectTransform leftPointerContainer;
    [SerializeField] private RectTransform centerPointerContainer;
    [SerializeField] private RectTransform rightPointerContainer;
    [SerializeField] private bool invertAimY;
    [SerializeField] private bool hidePointerWhenInvalid = false;
    [Tooltip("準備画面とゲーム開始演出中もカーソルを表示します。外部Aimが未受信の場合は保存中の位置（初期値は中央）を使います。")]
    [SerializeField] private bool showPointerBeforeGame = true;
    [Tooltip("カーソルの元の大きさに掛ける倍率。1で等倍、2で2倍です。")]
    [SerializeField, Min(0f)] private float pointerSizeMultiplier = 1f;
    [Tooltip("照準Canvasの描画順。HUD(100)や上昇演出の背景(50)より大きくして、照準が隠れないようにします。")]
    [SerializeField] private int pointerCanvasSortingOrder = 200;

    private Vector3 originalPointerScale = Vector3.one;
    private bool hasOriginalPointerScale;
    private MovingFrame cameraFrame;

    [Header("Inspector Aimデバッグ")]
    [Tooltip("外部入力なしでInspectorの値をポインタへ反映します。")]
    [SerializeField] private bool useInspectorAimDebug;
    [SerializeField] private InspectorDebugScreen inspectorDebugScreen = InspectorDebugScreen.Center;
    [SerializeField, Range(0f, 1f)] private float inspectorDebugAimX = 0.5f;
    [SerializeField, Range(0f, 1f)] private float inspectorDebugAimY = 0.5f;
    [SerializeField] private bool inspectorDebugAimValid = true;
    [Tooltip("実行中にオンにすると1発だけ発射し、自動でオフへ戻ります。")]
    [SerializeField] private bool inspectorDebugFireOnce;

    [Header("デバッグ入力")]
    [SerializeField] private bool allowMouseFire = true;

    [Header("通常弾")]
    [SerializeField, Min(0f)] private float bulletSpeed = 30f;
    [SerializeField] private Vector3 spawnOffset = Vector3.down;
    [Tooltip("旋回中の発射時に、カメラの移動速度と旋回速度を弾の初速へ一度だけ加えます。弾は発射後にカメラへ追従しません。")]
    [SerializeField] private bool inheritCameraMomentumWhileTurning = true;
    [Tooltip("この角速度以上なら旋回中と判定します。単位は度/秒です。")]
    [SerializeField, Min(0f)] private float turningThresholdDegreesPerSecond = 0.5f;
    [SerializeField, Min(0f)] private float bulletHitRadiusMultiplier = 1.5f;
    [SerializeField, Min(0f)] private float bulletMaxDistance = 600f;

    [Header("発射音")]
    [SerializeField] private AudioClip shotSound;
    [SerializeField] private AudioSource shotAudioSource;
    [SerializeField, Range(0f, 1f)] private float shotSoundVolume = 1f;
    [SerializeField, Min(0f)] private float shotSoundMinimumDistance = 1f;
    [SerializeField, Min(0.01f)] private float shotSoundMaximumDistance = 100f;

    [System.Serializable]
    private class ShotSoundEffect
    {
        [Min(0f)] public float volume = 1f;
        [Range(0.3f, 2f)] public float pitch = 1f;
        [Min(0f)] public float lowPassCutoff;
        [Range(1f, 10f)] public float lowPassResonance = 1f;
        [Range(0f, 1f)] public float distortionLevel;
        public bool echo;
        [Min(10f)] public float echoDelayMs = 120f;
        [Range(0f, 1f)] public float echoDecay = 0.4f;
        [Range(0f, 1f)] public float echoWetMix = 0.5f;
        public bool reverb;
        public AudioReverbPreset reverbPreset = AudioReverbPreset.Hallway;

        public bool HasAny => !Mathf.Approximately(pitch, 1f) || lowPassCutoff > 0f || distortionLevel > 0f || echo || reverb;
    }

    [Header("発射音のエフェクト(弾頭ごと)")]
    [SerializeField] private ShotSoundEffect[] shotSoundEffectsByWarheadId =
    {
        new ShotSoundEffect { volume = 2f, pitch = 0.7f, lowPassCutoff = 450f, lowPassResonance = 2f },
        new ShotSoundEffect { volume = 0.3f, pitch = 1.1f, distortionLevel = 0.95f },
        new ShotSoundEffect(),
        new ShotSoundEffect { volume = 0.7f, echo = true, reverb = true },
    };

    private readonly System.Collections.Generic.Dictionary<int, AudioSource> shotAudioSourcesByWarheadId =
        new System.Collections.Generic.Dictionary<int, AudioSource>();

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
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (shuttleSessionController == null) shuttleSessionController = FindFirstObjectByType<ShuttleSessionController>();
        if (shooterCamera == null) shooterCamera = GetComponentInChildren<Camera>();
        if (bulletsParent == null) bulletsParent = transform;
        if (inheritCameraMomentumWhileTurning) GetCameraFrame();
        ResolveAimPointerImage();
        UpdateAimPointerSprite();
        UpdateAimPointerSize();
        SetupShotAudioSource();
    }

    private void Start()
    {
        UpdateAimPointerBeforeGame();
    }

    private void Update()
    {
        UpdateShotCount();
        UpdateInspectorAimDebug();
        UpdateAimPointerBeforeGame();

        if (!allowMouseFire || !CanShootNow() || Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        ShootAtScreenPosition(shooterCamera, Mouse.current.position.ReadValue());
    }

    public void AddScore(int baseScore)
    {
        if (baseScore <= 0 || gameManager == null) return;
        long multiplied = (long)baseScore * scoreMultiplier;
        int finalScore = multiplied > int.MaxValue ? int.MaxValue : (int)multiplied;
        gameManager.AddScore(playerIndex, finalScore);
        int total = gameManager.GetScore(playerIndex);
        Debug.Log($"スコア加算: Player={playerIndex}, 基本スコア={baseScore}, 倍率={scoreMultiplier}, 加算スコア={finalScore}, 現在の合計スコア={total}", this);
    }

    public void IncreaseScoreMultiplier(int amount)
    {
        if (amount <= 0) return;
        scoreMultiplier = Mathf.Max(0, scoreMultiplier + amount);
        Debug.Log($"Player {playerIndex}のスコア倍率が{scoreMultiplier}になりました。", this);
    }

    public void ResetScoreMultiplier() => scoreMultiplier = 10;

    public void ConfigureShuttlePod(ShuttleSessionController controller, int assignedPodId, int warheadId)
    {
        shuttleSessionController = controller;
        podId = assignedPodId;
        externalEffectMode = warheadId;
        UpdateAimPointerSprite();
        shuttleAimValid = false;
        shuttleAimX = 0.5f;
        shuttleAimY = 0.5f;
        shuttleScreen = GetScreenNameForPlayer(playerIndex);
        if (ShouldShowPointerBeforeGame())
            UpdateAimPointer(shuttleScreen, shuttleAimX, shuttleAimY);
        else
            HideAimPointer();
        ResetShotCount();
        ResetScoreMultiplier();
    }

    public void ClearShuttlePod()
    {
        podId = -1;
        externalEffectMode = -1;
        shuttleAimValid = false;
        shuttleAimX = 0.5f;
        shuttleAimY = 0.5f;
        shuttleScreen = GetScreenNameForPlayer(playerIndex);
        UpdateAimPointerSprite();
        HideAimPointer();
        ResetShotCount();
        ResetScoreMultiplier();
    }

    private bool ShouldShowPointerBeforeGame()
    {
        if (!showPointerBeforeGame || gameManager == null)
            return false;

        return gameManager.CurrentState == GameManager.GameState.None ||
               gameManager.CurrentState == GameManager.GameState.BeforeStart;
    }

    private void UpdateAimPointerBeforeGame()
    {
        if (useInspectorAimDebug || !ShouldShowPointerBeforeGame())
            return;

        string screen = NormalizeScreenName(shuttleScreen);
        if (podId < 0)
            screen = GetScreenNameForPlayer(playerIndex);

        UpdateAimPointer(screen, shuttleAimX, shuttleAimY);
    }

    private void UpdateInspectorAimDebug()
    {
        if (!useInspectorAimDebug) return;

        string screen = GetInspectorDebugScreenName();
        shuttleScreen = screen;
        shuttleAimValid = inspectorDebugAimValid;
        shuttleAimX = Mathf.Clamp01(inspectorDebugAimX);
        shuttleAimY = Mathf.Clamp01(inspectorDebugAimY);

        if (inspectorDebugAimValid)
            UpdateAimPointer(screen, shuttleAimX, shuttleAimY);
        else if (hidePointerWhenInvalid)
            HideAimPointer();

        if (!inspectorDebugFireOnce) return;
        inspectorDebugFireOnce = false;
        if (!inspectorDebugAimValid || !CanShootNow()) return;

        Camera firingCamera = GetCameraForScreen(screen);
        ShootAtNormalizedPosition(firingCamera, shuttleAimX, shuttleAimY);
    }

    private string GetInspectorDebugScreenName()
    {
        switch (inspectorDebugScreen)
        {
            case InspectorDebugScreen.Left: return "left";
            case InspectorDebugScreen.Right: return "right";
            default: return "center";
        }
    }

    public void ReceiveShuttleAim(ShuttleSessionController.AimEventData data)
    {
        if (data == null || data.podId != podId) return;
        shuttleAimValid = data.valid;
        if (!data.valid)
        {
            // 無効なAimでは画面名も信用せず、最後に有効だった位置・画面に照準を残す。
            if (hidePointerWhenInvalid) HideAimPointer();
            return;
        }

        shuttleScreen = ResolveScreenName(data.screen);

        shuttleAimX = Mathf.Clamp01(data.x);
        shuttleAimY = Mathf.Clamp01(data.y);
        UpdateAimPointer(shuttleScreen, shuttleAimX, shuttleAimY);
    }

    public void ReceiveShuttleShot(ShuttleSessionController.ShotEventData data, bool updatePointer = true)
    {
        if (data == null || data.podId != podId || !data.valid || !CanShootNow()) return;
        externalEffectMode = data.warheadId;
        UpdateAimPointerSprite();
        float shotX = Mathf.Clamp01(data.x);
        float shotY = Mathf.Clamp01(data.y);
        string shotScreen = ResolveScreenName(data.screen);
        if (updatePointer)
        {
            shuttleAimValid = true;
            shuttleAimX = shotX;
            shuttleAimY = shotY;
            shuttleScreen = shotScreen;
            UpdateAimPointer(shotScreen, shotX, shotY);
        }

        Camera firingCamera = GetCameraForScreen(shotScreen);
        ShootAtNormalizedPosition(firingCamera, shotX, shotY);
    }

    private void ResolveAimPointerImage()
    {
        if (aimPointerImage == null && aimPointer != null)
            aimPointerImage = aimPointer.GetComponentInChildren<Image>(true);
    }

    private void UpdateAimPointerSprite()
    {
        ResolveAimPointerImage();
        if (aimPointerImage == null)
        {
            Debug.LogWarning($"Player {playerIndex}のAim PointerにImageがありません。", this);
            return;
        }

        Sprite selectedSprite = defaultPointerSprite;
        if (pointerSpritesByWarheadId != null &&
            externalEffectMode >= 0 &&
            externalEffectMode < pointerSpritesByWarheadId.Length &&
            pointerSpritesByWarheadId[externalEffectMode] != null)
        {
            selectedSprite = pointerSpritesByWarheadId[externalEffectMode];
        }

        aimPointerImage.sprite = selectedSprite;
    }

    private void UpdateAimPointerSize()
    {
        if (aimPointer == null || !Application.isPlaying)
            return;

        if (!hasOriginalPointerScale)
        {
            originalPointerScale = aimPointer.localScale;
            hasOriginalPointerScale = true;
        }

        aimPointer.localScale = originalPointerScale * Mathf.Max(0f, pointerSizeMultiplier);
    }

    private void UpdateAimPointer(string screen, float x, float y)
    {
        if (aimPointer == null) return;
        RectTransform container = GetPointerContainer(screen);
        if (container == null)
        {
            Debug.LogWarning($"{screen}画面のPointer Containerが設定されていません。", this);
            return;
        }

        if (aimPointer.parent != container)
        {
            aimPointer.SetParent(container, false);
            // 同じCanvas内の他のUIより手前に描画する。
            aimPointer.SetAsLastSibling();
        }
        PreparePointerCanvas(container, screen);
        UpdateAimPointerSize();
        x = Mathf.Clamp01(x);
        y = Mathf.Clamp01(y);
        if (invertAimY) y = 1f - y;
        Vector2 anchor = new Vector2(x, y);
        aimPointer.anchorMin = anchor;
        aimPointer.anchorMax = anchor;
        // Zや回転が残っているとCanvas面から外れて描画されないことがあるため、常にCanvas面上へ戻す。
        aimPointer.anchoredPosition3D = Vector3.zero;
        aimPointer.localRotation = Quaternion.identity;
        aimPointer.gameObject.SetActive(true);
    }

    /// <summary>
    /// 照準を載せるCanvasを、その画面のCameraと同じDisplayに出し、HUDより手前に描画させます。
    /// GameManagerはsettings.jsonでCameraの出力Displayを変えるため、Canvas側の固定値のままだと
    /// 照準だけ別のDisplayへ描画されて見えなくなります。
    /// </summary>
    private void PreparePointerCanvas(RectTransform container, string screen)
    {
        Canvas canvas = container.GetComponentInParent<Canvas>(true);
        if (canvas == null) return;
        canvas = canvas.rootCanvas;

        Camera screenCamera = GetCameraForScreen(screen);
        if (screenCamera != null)
        {
            if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                canvas.targetDisplay = screenCamera.targetDisplay;
            else if (canvas.renderMode == RenderMode.ScreenSpaceCamera)
                canvas.worldCamera = screenCamera;
        }

        if (canvas.sortingOrder < pointerCanvasSortingOrder)
            canvas.sortingOrder = pointerCanvasSortingOrder;
    }

    private Camera GetCameraForScreen(string screen)
    {
        switch (NormalizeScreenName(screen))
        {
            case "left": return leftCamera != null ? leftCamera : shooterCamera;
            case "right": return rightCamera != null ? rightCamera : shooterCamera;
            default: return centerCamera != null ? centerCamera : shooterCamera;
        }
    }

    private RectTransform GetPointerContainer(string screen)
    {
        switch (NormalizeScreenName(screen))
        {
            case "left": return leftPointerContainer;
            case "right": return rightPointerContainer;
            default: return centerPointerContainer;
        }
    }

    private void HideAimPointer()
    {
        if (aimPointer != null) aimPointer.gameObject.SetActive(false);
    }

    private static string NormalizeScreenName(string screen)
    {
        return screen == "left" || screen == "right" || screen == "center" ? screen : "center";
    }

    /// <summary>
    /// Shuttleから届いた画面名を解釈します。大文字小文字や前後の空白は無視し、
    /// 解釈できない値の場合は"center"ではなくこのプレイヤー自身の画面を使います
    /// (左右のプレイヤーの照準が中央画面へ飛んで消えたように見えるのを防ぐため)。
    /// </summary>
    private string ResolveScreenName(string screen)
    {
        string value = string.IsNullOrWhiteSpace(screen) ? string.Empty : screen.Trim().ToLowerInvariant();
        switch (value)
        {
            case "left":
            case "l":
                return "left";
            case "center":
            case "centre":
            case "c":
                return "center";
            case "right":
            case "r":
                return "right";
            default:
                return GetScreenNameForPlayer(playerIndex);
        }
    }

    public void SetExternalEffectMode(int value)
    {
        externalEffectMode = value;
        UpdateAimPointerSprite();
    }

    public void ApplyElementarioWarhead(int warheadId)
    {
        externalEffectMode = warheadId;
        UpdateAimPointerSprite();
        if (shuttleSessionController != null && podId >= 0)
            shuttleSessionController.SendElementario(podId, warheadId);
    }

    public void RecordShotHit(string hitKind)
    {
        if (shuttleSessionController != null && podId >= 0)
            shuttleSessionController.RecordShotHit(podId, hitKind);
    }

    public bool SetExternalPlayerId(int externalId)
    {
        int index = externalId - 1;
        if (index < 0 || index > 2) return false;
        playerIndex = index;
        return true;
    }

    public void ResetShotCount() => currentShotCount = 0f;

    private bool CanShootNow()
    {
        return gameManager != null && gameManager.CanShoot && shooterCamera != null &&
               shooterCamera.isActiveAndEnabled && CanFire;
    }

    private void ShootAtNormalizedPosition(Camera firingCamera, float x, float y)
    {
        if (firingCamera == null) return;
        Rect rect = firingCamera.pixelRect;
        ShootAtScreenPosition(
            firingCamera,
            new Vector2(
                rect.xMin + Mathf.Clamp01(x) * rect.width,
                rect.yMin + Mathf.Clamp01(y) * rect.height));
    }

    private void ShootAtScreenPosition(Camera firingCamera, Vector2 screenPosition)
    {
        if (!CanShootNow() || firingCamera == null) return;

        Bullet prefab = SelectBulletPrefab();
        if (prefab == null) return;

        Vector3 direction = firingCamera.ScreenPointToRay(screenPosition).direction.normalized;
        Bullet bullet = Instantiate(
            prefab,
            firingCamera.transform.position + spawnOffset,
            Quaternion.LookRotation(direction),
            bulletsParent);
        bullet.Initialize(gameManager, playerIndex, this);
        bullet.SetImpactEffectsParent(impactEffectsParent);
        bullet.SetHitRadiusMultiplier(bulletHitRadiusMultiplier);
        bullet.SetMaxDistance(bulletMaxDistance, firingCamera.transform);
        bullet.SetDamageMultiplier(1f);
        if (bullet is Bullet4 split) split.SetSplitVelocitySettings(bulletSpeed, Vector3.zero);

        float speed = externalEffectMode == 3
            ? bulletSpeed / Mathf.Max(0.0001f, homingBulletSpeedDivisor)
            : bulletSpeed;

        Vector3 bulletVelocity = direction * speed;

        // 旋回中だけ、発射時点のカメラ側の慣性を弾の初速へ一度だけ加える。
        // FollowMovingFrameは追加しないため、発射後の弾はカメラへ追従しない。
        if (inheritCameraMomentumWhileTurning && GetCameraFrame() is MovingFrame frame)
        {
            float angularSpeedDegrees = frame.AngularVelocity.magnitude * Mathf.Rad2Deg;
            if (angularSpeedDegrees >= turningThresholdDegreesPerSecond)
            {
                Vector3 offsetFromFrame = bullet.transform.position - frame.Position;
                Vector3 rotationalVelocity = Vector3.Cross(frame.AngularVelocity, offsetFromFrame);
                bulletVelocity += frame.Velocity + rotationalVelocity;
            }
        }

        SetBulletVelocity(bullet.GetComponent<Rigidbody>(), bulletVelocity);
        PlayShotSound();
        AddShotCount();
    }

    private Bullet SelectBulletPrefab()
    {
        switch (externalEffectMode)
        {
            case 0:
                return bulletPrefab;
            case 1:
                return splitBulletSourcePrefab;
            case 2:
                return mode2BulletPrefab;
            case 3:
                return homingBulletPrefab;
            default:
                return null;
        }
    }

    private void UpdateShotCount()
    {
        currentShotCount = Mathf.Max(0f, currentShotCount - countDecreasePerSecond * Time.deltaTime);
    }

    private void AddShotCount()
    {
        float amount = addedCountPattern1;
        if (externalEffectMode == 2) amount *= Mathf.Max(0f, mode2CooldownMultiplier);
        currentShotCount += Mathf.Max(0f, amount);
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
            if (shotAudioSource == null) shotAudioSource = gameObject.AddComponent<AudioSource>();
        }
        shotAudioSource.playOnAwake = false;
        shotAudioSource.loop = false;
        shotAudioSource.spatialBlend = 1f;
        shotAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
        shotAudioSource.minDistance = Mathf.Max(0f, shotSoundMinimumDistance);
        shotAudioSource.maxDistance = Mathf.Max(shotAudioSource.minDistance + 0.01f, shotSoundMaximumDistance);
    }

    private void PlayShotSound()
    {
        if (shotSound == null) return;
        SetupShotAudioSource();
        GetShotAudioSource(externalEffectMode).PlayOneShot(shotSound, shotSoundVolume * GetShotVolumeScale(externalEffectMode));
    }

    private float GetShotVolumeScale(int warheadId)
    {
        if (shotSoundEffectsByWarheadId == null || warheadId < 0 || warheadId >= shotSoundEffectsByWarheadId.Length)
            return 1f;
        ShotSoundEffect effect = shotSoundEffectsByWarheadId[warheadId];
        return effect != null ? Mathf.Max(0f, effect.volume) : 1f;
    }

    private AudioSource GetShotAudioSource(int warheadId)
    {
        if (shotSoundEffectsByWarheadId == null || warheadId < 0 || warheadId >= shotSoundEffectsByWarheadId.Length)
            return shotAudioSource;
        ShotSoundEffect effect = shotSoundEffectsByWarheadId[warheadId];
        if (effect == null || !effect.HasAny)
            return shotAudioSource;
        if (shotAudioSourcesByWarheadId.TryGetValue(warheadId, out AudioSource cached) && cached != null)
            return cached;

        GameObject child = new GameObject($"ShotSound_Warhead{warheadId}");
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = shotAudioSource.spatialBlend;
        source.rolloffMode = shotAudioSource.rolloffMode;
        source.minDistance = shotAudioSource.minDistance;
        source.maxDistance = shotAudioSource.maxDistance;
        source.outputAudioMixerGroup = shotAudioSource.outputAudioMixerGroup;
        source.pitch = effect.pitch;

        if (effect.lowPassCutoff > 0f)
        {
            AudioLowPassFilter lowPass = child.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = effect.lowPassCutoff;
            lowPass.lowpassResonanceQ = effect.lowPassResonance;
        }
        if (effect.distortionLevel > 0f)
            child.AddComponent<AudioDistortionFilter>().distortionLevel = effect.distortionLevel;
        if (effect.echo)
        {
            AudioEchoFilter echo = child.AddComponent<AudioEchoFilter>();
            echo.delay = effect.echoDelayMs;
            echo.decayRatio = effect.echoDecay;
            echo.wetMix = effect.echoWetMix;
            echo.dryMix = 1f;
        }
        if (effect.reverb)
            child.AddComponent<AudioReverbFilter>().reverbPreset = effect.reverbPreset;

        shotAudioSourcesByWarheadId[warheadId] = source;
        return source;
    }

    private MovingFrame GetCameraFrame()
    {
        if (cameraFrame != null) return cameraFrame;
        Transform root = gameManager != null ? gameManager.CameraParent : null;
        if (root == null) return null;
        cameraFrame = root.GetComponent<MovingFrame>();
        if (cameraFrame == null) cameraFrame = root.gameObject.AddComponent<MovingFrame>();
        return cameraFrame;
    }

    private static void SetBulletVelocity(Rigidbody body, Vector3 velocity)
    {
        if (body == null) return;
        Bullet bullet = body.GetComponent<Bullet>();
        if (bullet != null) bullet.SetTravelVelocity(velocity);
        else body.linearVelocity = velocity;
    }

    private void OnValidate()
    {
        playerIndex = Mathf.Clamp(playerIndex, 0, 2);
        inspectorDebugAimX = Mathf.Clamp01(inspectorDebugAimX);
        inspectorDebugAimY = Mathf.Clamp01(inspectorDebugAimY);
        scoreMultiplier = Mathf.Max(0, scoreMultiplier);
        mode2CooldownMultiplier = Mathf.Max(0f, mode2CooldownMultiplier);
        homingBulletSpeedDivisor = Mathf.Max(0.0001f, homingBulletSpeedDivisor);
        countDecreasePerSecond = Mathf.Max(0.0001f, countDecreasePerSecond);
        addedCountPattern1 = Mathf.Max(0f, addedCountPattern1);
        currentShotCount = Mathf.Max(0f, currentShotCount);
        bulletSpeed = Mathf.Max(0f, bulletSpeed);
        turningThresholdDegreesPerSecond = Mathf.Max(0f, turningThresholdDegreesPerSecond);
        bulletHitRadiusMultiplier = Mathf.Max(0f, bulletHitRadiusMultiplier);
        bulletMaxDistance = Mathf.Max(0f, bulletMaxDistance);
        shotSoundVolume = Mathf.Clamp01(shotSoundVolume);
        shotSoundMinimumDistance = Mathf.Max(0f, shotSoundMinimumDistance);
        shotSoundMaximumDistance = Mathf.Max(shotSoundMinimumDistance + 0.01f, shotSoundMaximumDistance);
        pointerSizeMultiplier = Mathf.Max(0f, pointerSizeMultiplier);
        ResolveAimPointerImage();
        UpdateAimPointerSprite();
        UpdateAimPointerSize();
        if (shotAudioSource != null) SetupShotAudioSource();
    }
}
