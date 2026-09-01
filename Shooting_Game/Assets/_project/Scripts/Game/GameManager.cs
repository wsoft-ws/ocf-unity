using TMPro;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    public enum GamePhase
    {
        None,
        Phase1,
        Phase2,
        Phase3,
        Phase4,
        Finished
    }

    [Header("各フェーズの制限時間")]
    [SerializeField, Min(1f)]
    private float phase1Duration = 60f;

    [SerializeField, Min(1f)]
    private float phase2Duration = 120f;

    [SerializeField, Min(1f)]
    private float phase3Duration = 90f;

    [SerializeField, Min(1f)]
    private float phase4Duration = 30f;

    [Header("画面表示")]
    [SerializeField]
    private TMP_Text remainingTimeText;

    [SerializeField]
    private TMP_Text phaseText;

    [Header("Enemy生成")]
    [SerializeField]
    private EnemySpawner enemySpawner;

    [Header("サウンド")]
    [SerializeField]
    private SoundManager soundManager;

    [Header("現在の状態・確認用")]
    [SerializeField]
    private GamePhase currentPhase = GamePhase.None;

    [SerializeField]
    private bool isPlaying;

    [SerializeField]
    private float remainingTime;

    [SerializeField]
    private bool phase3Succeeded;

    public GamePhase CurrentPhase => currentPhase;
    public bool IsPlaying => isPlaying;
    public float RemainingTime => remainingTime;
    public bool Phase3Succeeded => phase3Succeeded;

    private void Awake()
    {
        if (soundManager == null)
        {
            soundManager = GetComponent<SoundManager>();
        }

        if (soundManager == null)
        {
            Debug.LogError(
                "GameManagerにSoundManagerがアタッチされていません。",
                this
            );
        }
    }

    private void Start()
    {
        StartGame();
    }

    private void Update()
    {
        if (!isPlaying)
        {
            return;
        }

        UpdateTimer();
    }

    private void StartGame()
    {
        isPlaying = true;
        phase3Succeeded = false;

        if (soundManager != null)
        {
            soundManager.PlayBGM();
        }

        StartPhase(GamePhase.Phase1);

        Debug.Log("ゲームを開始しました。", this);
    }

    private void StartPhase(GamePhase nextPhase)
    {
        currentPhase = nextPhase;

        switch (currentPhase)
        {
            case GamePhase.Phase1:
                remainingTime = phase1Duration;
                break;

            case GamePhase.Phase2:
                remainingTime = phase2Duration;
                break;

            case GamePhase.Phase3:
                remainingTime = phase3Duration;
                phase3Succeeded = false;
                break;

            case GamePhase.Phase4:
                remainingTime = phase4Duration;
                break;

            default:
                Debug.LogError(
                    $"開始できないフェーズです: {currentPhase}",
                    this
                );
                return;
        }

        // フェーズに合わせてEnemySpawnerを変更する
        if (enemySpawner != null)
        {
            enemySpawner.ApplyPhaseSettings(currentPhase);
        }
        else
        {
            Debug.LogWarning(
                "EnemySpawnerがGameManagerに登録されていません。",
                this
            );
        }

        UpdatePhaseText();
        UpdateTimerText();

        Debug.Log(
            $"{GetPhaseDisplayName(currentPhase)}を開始しました。" +
            $" 制限時間: {remainingTime}秒",
            this
        );
    }

    private void UpdateTimer()
    {
        remainingTime -= Time.deltaTime;

        if (remainingTime <= 0f)
        {
            remainingTime = 0f;

            UpdateTimerText();
            HandlePhaseTimeUp();

            return;
        }

        UpdateTimerText();
    }

    private void HandlePhaseTimeUp()
    {
        switch (currentPhase)
        {
            case GamePhase.Phase1:
                StartPhase(GamePhase.Phase2);
                break;

            case GamePhase.Phase2:
                StartPhase(GamePhase.Phase3);
                break;

            case GamePhase.Phase3:
                HandlePhase3TimeUp();
                break;

            case GamePhase.Phase4:
                FinishGame(true);
                break;
        }
    }

    private void HandlePhase3TimeUp()
    {
        if (phase3Succeeded)
        {
            StartPhase(GamePhase.Phase4);
        }
        else
        {
            Debug.Log(
                "フェーズ3に成功しなかったため、" +
                "フェーズ4へ進まずゲームを終了します。",
                this
            );

            FinishGame(false);
        }
    }

    /// <summary>
    /// フェーズ3に成功したとき、外部スクリプトから呼び出します。
    /// 成功した時点でフェーズ3を終了し、即座にフェーズ4へ進みます。
    /// </summary>
    public void CompletePhase3Successfully()
    {
        if (!isPlaying ||
            currentPhase != GamePhase.Phase3)
        {
            return;
        }

        phase3Succeeded = true;

        Debug.Log(
            "フェーズ3に成功しました。" +
            "フェーズ4へ移行します。",
            this
        );

        StartPhase(GamePhase.Phase4);
    }

    /// <summary>
    /// フェーズ3の失敗が確定したとき、
    /// 外部スクリプトから呼び出します。
    /// </summary>
    public void FailPhase3()
    {
        if (!isPlaying ||
            currentPhase != GamePhase.Phase3)
        {
            return;
        }

        phase3Succeeded = false;

        Debug.Log(
            "フェーズ3に失敗しました。" +
            "フェーズ4へ進まずゲームを終了します。",
            this
        );

        FinishGame(false);
    }

    private void FinishGame(bool gameCompleted)
    {
        if (!isPlaying)
        {
            return;
        }

        isPlaying = false;
        remainingTime = 0f;
        currentPhase = GamePhase.Finished;

        if (soundManager != null)
        {
            soundManager.StopBGM();
        }

        if (enemySpawner != null)
        {
            enemySpawner.StopSpawning();
        }

        UpdatePhaseText();
        UpdateTimerText();

        if (gameCompleted)
        {
            Debug.Log(
                "フェーズ4が終了しました。" +
                "ゲームクリアです。",
                this
            );
        }
        else
        {
            Debug.Log(
                "ゲームは未達成で終了しました。",
                this
            );
        }

        // 後でここにリザルト画面への遷移処理を書く
        // SceneManager.LoadScene("Result");
    }

    private void UpdateTimerText()
    {
        if (remainingTimeText == null)
        {
            return;
        }

        int totalSeconds = Mathf.CeilToInt(remainingTime);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;

        remainingTimeText.text =
            $"残り時間 {minutes:00}:{seconds:00}";
    }

    private void UpdatePhaseText()
    {
        if (phaseText == null)
        {
            return;
        }

        phaseText.text = GetPhaseDisplayName(currentPhase);
    }

    private string GetPhaseDisplayName(GamePhase phase)
    {
        switch (phase)
        {
            case GamePhase.Phase1:
                return "フェーズ 1";

            case GamePhase.Phase2:
                return "フェーズ 2";

            case GamePhase.Phase3:
                return "フェーズ 3";

            case GamePhase.Phase4:
                return "フェーズ 4";

            case GamePhase.Finished:
                return "ゲーム終了";

            default:
                return "";
        }
    }
}
