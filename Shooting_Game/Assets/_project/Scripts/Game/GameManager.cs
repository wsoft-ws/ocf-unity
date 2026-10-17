using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class GameManager : MonoBehaviour
{
    public enum GameScreen { Preparation, Game, Result }
    public enum GameState { None, BeforeStart, Wave1, Wave2, Wave3, Wave4, CameraDescending, ResultBoardSliding, Result }

    [Header("画面")]
    [SerializeField] private GameObject preparationScreen;
    [SerializeField] private GameObject gameScreen;
    [SerializeField] private GameObject resultScreen;
    [Header("WAVE時間")]
    [SerializeField] private float wave1Duration = 60f, wave2Duration = 120f, wave3Duration = 90f, wave4Duration = 30f;
    [Header("参照")]
    [SerializeField] private CameraPartyController cameraController;
    [SerializeField] private ResultManager resultManager;
    [Header("各カメラの残り時間表示")]
    [SerializeField] private TMP_Text[] remainingTimeTexts = new TMP_Text[3];

    [SerializeField] private GameScreen currentScreen;
    [SerializeField] private GameState currentState;
    [SerializeField] private float totalRemainingTime, waveRemainingTime;

    public GameState CurrentState => currentState;
    public bool CanShoot => currentState == GameState.BeforeStart || IsWave(currentState);
    private float TotalDuration => wave1Duration + wave2Duration + wave3Duration + wave4Duration;

    private void Start() => ShowPreparation();
    private void Update()
    {
        CheckReset();
        if (currentScreen == GameScreen.Preparation) CheckStart();
        else if (currentScreen == GameScreen.Game) UpdateGame();
    }

    private void CheckStart()
    {
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            currentState = GameState.BeforeStart;
            totalRemainingTime = TotalDuration;
            ChangeScreen(GameScreen.Game);
            UpdateTimerText();
            if (cameraController != null) cameraController.BeginStartPerformance();
            else CompleteStartPerformance();
        }
    }

    private void CheckReset()
    {
        if (Keyboard.current == null) return;
        bool shift = Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed;
        if (shift && Keyboard.current.escapeKey.wasPressedThisFrame) ResetGame();
    }

    public void CompleteStartPerformance()
    {
        if (currentState != GameState.BeforeStart) return;
        StartWave(GameState.Wave1);
    }

    private void UpdateGame()
    {
        if (!IsWave(currentState)) return;
        totalRemainingTime = Mathf.Max(0f, totalRemainingTime - Time.deltaTime);
        waveRemainingTime = Mathf.Max(0f, waveRemainingTime - Time.deltaTime);
        UpdateTimerText();
        if (totalRemainingTime <= 0f) { BeginCameraDescent(); return; }
        if (waveRemainingTime <= 0f) NextWave();
    }

    private void StartWave(GameState state)
    {
        currentState = state;
        waveRemainingTime = state == GameState.Wave1 ? wave1Duration : state == GameState.Wave2 ? wave2Duration : state == GameState.Wave3 ? wave3Duration : wave4Duration;
    }

    private void NextWave()
    {
        if (currentState == GameState.Wave1) StartWave(GameState.Wave2);
        else if (currentState == GameState.Wave2) StartWave(GameState.Wave3);
        else if (currentState == GameState.Wave3) StartWave(GameState.Wave4);
        else BeginCameraDescent();
    }

    private bool IsWave(GameState state) => state >= GameState.Wave1 && state <= GameState.Wave4;

    private void BeginCameraDescent()
    {
        currentState = GameState.CameraDescending;
        totalRemainingTime = waveRemainingTime = 0f;
        UpdateTimerText();
        if (cameraController != null) cameraController.BeginEndDescent();
        else CompleteCameraDescent();
    }

    public void CompleteCameraDescent()
    {
        if (currentState != GameState.CameraDescending) return;
        currentState = GameState.ResultBoardSliding;
        if (resultManager != null) resultManager.BeginResultBoardSlide();
        else CompleteResultBoardSlide();
    }

    public void CompleteResultBoardSlide()
    {
        if (currentState != GameState.ResultBoardSliding) return;
        currentState = GameState.Result;
        ChangeScreen(GameScreen.Result);
    }

    private void ResetGame()
    {
        foreach (Bullet b in FindObjectsByType<Bullet>(FindObjectsSortMode.None)) if (b != null) Destroy(b.gameObject);
        foreach (Enemy e in FindObjectsByType<Enemy>(FindObjectsSortMode.None)) if (e != null) Destroy(e.gameObject);
        cameraController?.ResetPlayers();
        resultManager?.ResetResultBoards();
        resultManager?.ResetScores();
        ShowPreparation();
    }

    private void ShowPreparation()
    {
        currentState = GameState.None;
        totalRemainingTime = TotalDuration;
        waveRemainingTime = 0f;
        ChangeScreen(GameScreen.Preparation);
        UpdateTimerText();
    }

    private void ChangeScreen(GameScreen screen)
    {
        currentScreen = screen;
        if (preparationScreen != null) preparationScreen.SetActive(screen == GameScreen.Preparation);
        if (gameScreen != null) gameScreen.SetActive(screen == GameScreen.Game);
        if (resultScreen != null) resultScreen.SetActive(screen == GameScreen.Result);
    }

    private void UpdateTimerText()
    {
        int secondsTotal = Mathf.CeilToInt(totalRemainingTime);
        string value = $"残り時間 {secondsTotal / 60:00}:{secondsTotal % 60:00}";
        if (remainingTimeTexts == null) return;
        foreach (TMP_Text text in remainingTimeTexts) if (text != null) text.text = value;
    }
}
