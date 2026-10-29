using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Owns one arcade run. All timers use seconds, and all run-owned objects are
// tracked so replay never depends on reloading the scene or disconnecting Shuttle.
public sealed class MissionDirector : MonoBehaviour
{
    public const int TeamGoal = 60;
    public const float ComboWindow = 4f;
    public static readonly Color Cyan = new Color(0.24f, 0.9f, 1f);
    public static readonly Color Gold = new Color(1f, 0.76f, 0.3f);
    public static readonly Color[] PlayerColors = { Cyan, Gold, new Color(1f, 0.45f, 0.69f) };
    public static readonly string[] WeaponNames = { "POWER", "SPLIT", "RAPID", "HOMING", "STANDARD" };

    public GameManager Manager { get; private set; }
    public bool Running { get; private set; }
    public bool BossDefeated { get; private set; }
    public bool BossEscaped { get; private set; }
    public MissionTarget BossTarget { get; private set; }
    public int BossHealth { get; private set; }
    public int BossMaxHealth { get; private set; }
    public int TeamKills { get; private set; }
    public int TeamScore => Manager.GetScore(0) + Manager.GetScore(1) + Manager.GetScore(2);
    public int PreviousBest { get; private set; }
    public bool NewBest { get; private set; }
    public bool PersistBest { get; set; } = true;
    public string Rank => BossDefeated && TeamKills >= TeamGoal ? "S" : BossDefeated ? "A" : TeamKills >= TeamGoal ? "B" : "C";
    public readonly int[] Kills = new int[3];
    public readonly int[] Combos = new int[3];
    public readonly int[] BestCombos = new int[3];
    public readonly int[] Shots = new int[3];
    public readonly int[] Hits = new int[3];
    public readonly float[] ComboExpires = new float[3];
    public readonly Shooter[] Shooters = new Shooter[3];
    public Transform EffectsRoot { get; private set; }
    public IReadOnlyList<MissionTarget> Targets => targets;

    private readonly List<MissionTarget> targets = new List<MissionTarget>();
    private readonly List<MissionHud> huds = new List<MissionHud>();
    private readonly AudioClip[] cues = new AudioClip[4];
    private EnemySpawner spawner;
    private AudioSource audioSource;
    private GameManager.GameState previousState;
    private float nextFormation;
    private float nextElement;
    private float nextHitSound;
    private float bossLastDamage;
    private int formation;
    private bool bossSpawned;
    private bool goalCelebrated;
    private bool ending;
    private bool fieldSeeded;

    public void Initialize(GameManager manager)
    {
        Manager = manager;
        EffectsRoot = new GameObject("Mission effects and projectiles").transform;
        EffectsRoot.SetParent(transform, false);
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 0;
        audioSource.volume = 0.3f;
        audioSource.playOnAwake = false;
        for (int i = 0; i < cues.Length; i++) cues[i] = CreateCue(i);
    }

    private void Start()
    {
        spawner = FindFirstObjectByType<EnemySpawner>();
        foreach (Shooter shooter in FindObjectsByType<Shooter>(FindObjectsSortMode.None))
        {
            int index = shooter.PlayerIndex;
            if (index < 0 || index >= 3) continue;
            Shooters[index] = shooter;
            shooter.ConfigureArcade();
        }
        for (int i = 0; i < 3; i++)
        {
            Camera camera = Manager.GetPlayerCamera(i);
            if (camera == null) continue;
            MissionHud hud = new GameObject($"Mission HUD {i + 1}").AddComponent<MissionHud>();
            hud.transform.SetParent(transform, false);
            hud.Initialize(this, i, camera.targetDisplay);
            huds.Add(hud);
        }
        if (spawner == null) Debug.LogError("Arcade mission requires an EnemySpawner.", this);
    }

    public void BeginMission()
    {
        ClearMission();
        Running = true;
        PreviousBest = PersistBest ? PlayerPrefs.GetInt("Elementario.Arcade.TeamBest.v1", 0) : 0;
        NewBest = false;
        TeamKills = 0;
        BossTarget = null;
        fieldSeeded = false;
        BossHealth = 0;
        BossDefeated = BossEscaped = bossSpawned = goalCelebrated = ending = false;
        previousState = GameManager.GameState.None;
        formation = 0;
        nextFormation = Time.time + 0.5f;
        nextElement = Time.time + 6f;
        for (int i = 0; i < 3; i++)
        {
            Kills[i] = Combos[i] = BestCombos[i] = Shots[i] = Hits[i] = 0;
            ComboExpires[i] = 0;
            if (Shooters[i] != null) Shooters[i].ResetArcadeRun();
        }
        PlayCue(2);
    }

    public void ClearMission()
    {
        Running = false;
        foreach (MissionTarget target in targets)
            if (target != null) { target.gameObject.SetActive(false); Destroy(target.gameObject); }
        targets.Clear();
        if (EffectsRoot != null)
            foreach (Transform child in EffectsRoot) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
        foreach (MissionHud hud in huds) if (hud != null) hud.ClearTransient();
    }

    private void Update()
    {
        if (Manager == null) return;
        if (Manager.CurrentScreen == GameManager.GameScreen.Result &&
            Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            Manager.ResetGame();
            return;
        }
        for (int i = 0; i < 3; i++)
            if (Time.time > ComboExpires[i]) Combos[i] = 0;
        if (!Running) return;

        targets.RemoveAll(target => target == null);
        GameManager.GameState state = Manager.CurrentState;
        if (state != previousState)
        {
            previousState = state;
            OnStageChanged(state);
        }
        if (!Manager.CanShoot || state == GameManager.GameState.ReturningToResult) return;
        if (!fieldSeeded)
        {
            fieldSeeded = true;
            for (int i = 0; i < 6; i++) SpawnFormation(false, true);
        }
        if (state == GameManager.GameState.Wave4)
        {
            if (!bossSpawned) SpawnBoss();
            if (Time.time >= nextFormation && !BossDefeated)
            {
                SpawnFormation(true);
                nextFormation = Time.time + 1.4f;
            }
            return;
        }
        if (Time.time >= nextFormation)
        {
            SpawnFormation(false);
            nextFormation = Time.time + 0.8f;
        }
        if (Time.time >= nextElement)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 local = new Vector3(i == 0 ? -65f : i == 2 ? 65f : Random.Range(-25f, 25f),
                    Random.Range(-18f, 25f), Random.Range(80f, 160f));
                SpawnTarget(i, Manager.CameraParent.TransformPoint(local), true, false, false);
            }
            nextElement = Time.time + 10f;
        }
    }

    private void OnStageChanged(GameManager.GameState state)
    {
        string title = null, subtitle = null;
        switch (state)
        {
            case GameManager.GameState.BeforeStart: title = "SYSTEM ONLINE"; subtitle = "狙って撃つ。連続撃破でスコアアップ。"; break;
            case GameManager.GameState.Wave1: title = "01 / FIRST CONTACT"; subtitle = "デブリを撃破して、宇宙航路を切り拓こう"; break;
            case GameManager.GameState.Wave2: title = "02 / ELEMENT SHIFT"; subtitle = "光るエレメンタリオを撃つと武器が変化"; nextElement = Time.time + 1f; break;
            case GameManager.GameState.Wave3: title = "03 / CHAIN REACTION"; subtitle = "4秒以内の連続撃破でコンボをつなごう"; break;
            case GameManager.GameState.TurningToWave4: title = "WARNING / UFO APPROACHING"; subtitle = "次は決戦。3人の火力をひとつに。"; break;
            case GameManager.GameState.Wave4:
                foreach (MissionTarget target in targets)
                    if (target != null) { target.gameObject.SetActive(false); Destroy(target.gameObject); }
                targets.Clear();
                title = "04 / THE LAST SIGNAL"; subtitle = "全画面でHP共有。UFOを集中攻撃！";
                break;
            case GameManager.GameState.ReturningToResult:
                BossEscaped = bossSpawned && !BossDefeated;
                foreach (MissionTarget target in targets)
                    if (target != null) { target.gameObject.SetActive(false); Destroy(target.gameObject); }
                targets.Clear();
                title = BossDefeated ? "MISSION COMPLETE" : "FLIGHT COMPLETE";
                subtitle = BossDefeated ? "UFO撃破。航路の安全を確保しました。" : "UFOは離脱。次の挑戦で撃破を目指そう。";
                break;
        }
        if (title != null)
        {
            foreach (MissionHud hud in huds) hud.Announce(title, subtitle, 3.2f);
            PlayCue(state == GameManager.GameState.TurningToWave4 ? 3 : 2);
        }
    }

    private void SpawnFormation(bool escort, bool initial = false)
    {
        formation++;
        // Scatter in a volume ahead of the ship, not a grid in a viewport.
        // Port/starboard objects are the same world objects the ship overtakes.
        for (int lane = 0; lane < 3; lane++)
        {
            for (int i = 0; i < (escort ? 1 : 2); i++)
            {
                Vector3 position = Vector3.zero;
                bool spaced = false;
                for (int attempt = 0; attempt < 12 && !spaced; attempt++)
                {
                    float x = lane == 1 ? Random.Range(-58f, 58f) :
                        (lane == 0 ? -1 : 1) * Random.Range(38f, 135f);
                    float z = initial ? Random.Range(-30f, 240f) : Random.Range(120f, 270f);
                    Vector3 local = new Vector3(x, Random.Range(-42f, 48f), z);
                    position = Manager.CameraParent.TransformPoint(local);
                    spaced = true;
                    foreach (MissionTarget existing in targets)
                        if (existing != null && Vector3.SqrMagnitude(existing.Center - position) < 16f * 16f)
                        { spaced = false; break; }
                }
                if (!spaced) continue;
                bool armored = Manager.CurrentState == GameManager.GameState.Wave3 && Random.value < 0.18f;
                SpawnTarget(lane, position, false, false, armored);
            }
        }
    }

    private Enemy SpawnTarget(int screen, Vector3 position, bool elemental, bool boss, bool armored,
        Vector3 velocity = default, bool threat = false)
    {
        Camera camera = Manager.GetPlayerCamera(screen);
        if (spawner == null || camera == null || (!boss && targets.Count >= 180)) return null;
        Enemy enemy = spawner.CreateMissionEnemy(Manager.CurrentState, position, elemental, boss);
        if (enemy == null) return null;
        MissionTarget target = enemy.gameObject.AddComponent<MissionTarget>();
        target.Initialize(this, enemy, camera, boss, elemental, armored, velocity, threat);
        enemy.ConfigureEncounter(boss ? BossMaxHealth : armored ? 120 : threat ? 20 : 40,
            armored ? 250 : elemental || threat ? 150 : 100, target);
        targets.Add(target);
        return enemy;
    }

    private void SpawnBoss()
    {
        bossSpawned = true;
        int players = 0;
        foreach (Shooter shooter in Shooters) if (shooter != null && shooter.HasShuttlePod) players++;
        BossMaxHealth = BossHealth = 1400 + Mathf.Max(0, players - 1) * 700;
        bossLastDamage = Time.time;
        Enemy boss = SpawnTarget(1, Manager.CameraParent.position + Manager.CameraParent.forward * 160f, false, true, false);
        BossTarget = boss != null ? boss.Encounter : null;
        nextFormation = Time.time + 4f;
    }

    public void RecordShot(int player)
    {
        if (Running && ValidPlayer(player)) Shots[player]++;
    }

    public void RecordHit(int player)
    {
        if (!Running || !ValidPlayer(player)) return;
        Hits[player]++;
        foreach (MissionHud hud in huds) hud.HitMarker(player);
        if (Time.time >= nextHitSound) { PlayCue(0); nextHitSound = Time.time + 0.07f; }
    }

    public void RecordKill(int player, Vector3 position, bool elemental)
    {
        if (!Running || !ValidPlayer(player)) return;
        TeamKills++;
        Kills[player]++;
        Combos[player] = Time.time <= ComboExpires[player] ? Combos[player] + 1 : 1;
        BestCombos[player] = Mathf.Max(BestCombos[player], Combos[player]);
        ComboExpires[player] = Time.time + ComboWindow;
        MissionBurst.Create(position, elemental ? Gold : PlayerColors[player], elemental ? 5f : 3f);
        if (TeamKills >= TeamGoal && !goalCelebrated)
        {
            goalCelebrated = true;
            foreach (MissionHud hud in huds) hud.Announce("TEAM OBJECTIVE CLEAR", "全員で60体撃破！ 決戦に向けてさらにスコアを伸ばそう。", 3f);
            PlayCue(2);
        }
    }

    public int ComboMultiplier(int player) => ValidPlayer(player) ? 1 + Mathf.Min(3, Combos[player] / 5) : 1;

    public void WeaponChanged(int player, int mode, bool scoreBoost = false)
    {
        if (!ValidPlayer(player)) return;
        foreach (MissionHud hud in huds)
            if (hud.Player == player)
                hud.Announce(scoreBoost ? "SCORE BOOST +1" : WeaponNames[Mathf.Clamp(mode, 0, 4)] + " ONLINE",
                    scoreBoost ? "このプレイ中の獲得スコア倍率がアップ" :
                    mode == 0 ? "高威力弾で硬い敵を突破" : mode == 1 ? "着弾すると弾が分裂" :
                    mode == 2 ? "連射速度アップ。まとめて撃破！" : "弾が敵を追尾。狙いをサポート", 2.4f);
        PlayCue(1);
    }

    public void DamageBoss(int damage, Bullet bullet)
    {
        if (!Running || BossDefeated || BossEscaped || damage <= 0) return;
        BossHealth = Mathf.Max(0, BossHealth - damage);
        bossLastDamage = Time.time;
        if (BossHealth > 0) return;
        BossDefeated = true;
        int player = bullet != null ? bullet.OwnerPlayerIndex : -1;
        if (ValidPlayer(player))
        {
            RecordKill(player, Manager.CameraParent.position, false);
            bullet.AddScoreToOwner(1500);
        }
        foreach (MissionTarget target in targets)
            if (target != null && target.IsBoss)
            {
                MissionBurst.Create(target.transform.position, Gold, 18f);
                target.gameObject.SetActive(false);
                Destroy(target.gameObject);
            }
        foreach (MissionHud hud in huds) hud.Announce("UFO DESTROYED", "決戦ボーナス獲得！ チームの勝利です。", 4f);
        PlayCue(2);
    }

    public string BossHint => BossTarget == null ? "UFO APPROACHING" :
        (BossTarget.BossBearing < -40 ? "左舷" : BossTarget.BossBearing > 40 ? "右舷" : "正面") +
        " / " + BossTarget.BossPhase + " / 狙いを合わせて連続ヒット";

    public void EndMission()
    {
        if (ending) return;
        ending = true;
        Running = false;
        NewBest = TeamScore > PreviousBest;
        if (NewBest && PersistBest)
        {
            PlayerPrefs.SetInt("Elementario.Arcade.TeamBest.v1", TeamScore);
            PlayerPrefs.Save();
        }
        PlayCue(2);
    }

    private static bool ValidPlayer(int player) => player >= 0 && player < 3;
    private void PlayCue(int cue) { if (audioSource != null && cues[cue] != null) audioSource.PlayOneShot(cues[cue]); }

    private static AudioClip CreateCue(int kind)
    {
        const int sampleRate = 22050;
        float duration = kind == 0 ? 0.07f : kind == 3 ? 0.5f : 0.36f;
        float[] samples = new float[(int)(sampleRate * duration)];
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)sampleRate;
            float envelope = Mathf.Sin(Mathf.PI * t / duration) * Mathf.Exp(-t * 6f);
            float frequency = kind == 0 ? 800f - t * 3500f : kind == 3 ? 180f : kind == 1 ? 660f : 440f;
            samples[i] = envelope * (Mathf.Sin(2f * Mathf.PI * frequency * t) +
                (kind == 0 ? 0f : 0.4f * Mathf.Sin(2f * Mathf.PI * frequency * 1.5f * t))) * 0.24f;
        }
        AudioClip clip = AudioClip.Create("Arcade cue " + kind, samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnDestroy()
    {
        foreach (AudioClip clip in cues) if (clip != null) Destroy(clip);
    }
}
