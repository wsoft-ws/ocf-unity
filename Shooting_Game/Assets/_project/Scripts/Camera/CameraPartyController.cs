using UnityEngine;
using UnityEngine.InputSystem;

public class CameraPartyController : MonoBehaviour
{
    [Header("参照")]
    [SerializeField]
    private GameManager gameManager;

    [Header("PlayerA、PlayerB、PlayerCの順に登録")]
    [SerializeField]
    private Transform[] players = new Transform[3];

    [Header("CameraA、CameraB、CameraCの順に登録")]
    [SerializeField]
    private Camera[] playerCameras = new Camera[3];

    [Header("ゲーム中の通常移動")]
    [SerializeField]
    private float moveSpeed = 5f;

    [Header("開始・終了演出")]
    [SerializeField, Min(0f)]
    private float performanceDistance = 300f;

    [SerializeField, Min(0.01f)]
    private float performanceDuration = 5f;

    [Header("現在表示しているカメラ")]
    [SerializeField]
    private int currentCameraIndex;

    private Vector3[] initialPlayerPositions;
    private Vector3[] performanceStartPositions;
    private Vector3[] performanceTargetPositions;

    private float performanceElapsedTime;
    private bool isPerformancePlaying;
    private bool isEndingPerformance;

    public Vector3 PlayerVelocity =>
        Vector3.right * moveSpeed;

    // 既存のShooterとの互換性を維持する。
    public Vector3 CameraVelocity => PlayerVelocity;

    public Transform CameraATransform =>
        playerCameras != null &&
        playerCameras.Length > 0 &&
        playerCameras[0] != null
            ? playerCameras[0].transform
            : null;

    // 下降時の加速度。距離 = 1/2 * 加速度 * 時間^2
    private float PerformanceAcceleration =>
        2f * performanceDistance /
        (performanceDuration * performanceDuration);

    // 上昇時の初速度。下降演出の逆再生なので、終了時速度から開始する。
    private float StartPerformanceInitialSpeed =>
        PerformanceAcceleration * performanceDuration;

    private void Awake()
    {
        SaveInitialPlayerPositions();
    }

    private void Start()
    {
        ResetPlayers();
    }

    private void Update()
    {
        UpdateCurrentCamera();

        if (isPerformancePlaying)
        {
            UpdatePerformance();
            return;
        }

        if (gameManager != null &&
            IsWave(gameManager.CurrentState))
        {
            MovePlayersDuringGame();
        }
    }

    private void SaveInitialPlayerPositions()
    {
        int count = players != null ? players.Length : 0;
        initialPlayerPositions = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            if (players[i] != null)
            {
                initialPlayerPositions[i] = players[i].position;
            }
        }
    }

    public void BeginStartPerformance()
    {
        if (!HasRegisteredPlayer())
        {
            gameManager?.CompleteStartPerformance();
            return;
        }

        int count = players.Length;
        performanceStartPositions = new Vector3[count];
        performanceTargetPositions = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            Transform player = players[i];

            if (player == null)
            {
                continue;
            }

            Vector3 targetPosition = initialPlayerPositions[i];
            Vector3 startPosition =
                targetPosition + Vector3.down * performanceDistance;

            performanceStartPositions[i] = startPosition;
            performanceTargetPositions[i] = targetPosition;
            player.position = startPosition;
        }

        performanceElapsedTime = 0f;
        isEndingPerformance = false;
        isPerformancePlaying = true;
    }

    public void BeginEndDescent()
    {
        if (!HasRegisteredPlayer())
        {
            gameManager?.CompleteCameraDescent();
            return;
        }

        int count = players.Length;
        performanceStartPositions = new Vector3[count];
        performanceTargetPositions = new Vector3[count];

        for (int i = 0; i < count; i++)
        {
            Transform player = players[i];

            if (player == null)
            {
                continue;
            }

            Vector3 startPosition = player.position;
            Vector3 targetPosition =
                startPosition + Vector3.down * performanceDistance;

            performanceStartPositions[i] = startPosition;
            performanceTargetPositions[i] = targetPosition;
        }

        performanceElapsedTime = 0f;
        isEndingPerformance = true;
        isPerformancePlaying = true;
    }

    private void UpdatePerformance()
    {
        performanceElapsedTime = Mathf.Min(
            performanceElapsedTime + Time.deltaTime,
            performanceDuration
        );

        float movedDistance = isEndingPerformance
            ? CalculateDescendingDistance(performanceElapsedTime)
            : CalculateAscendingDistance(performanceElapsedTime);

        movedDistance = Mathf.Clamp(
            movedDistance,
            0f,
            performanceDistance
        );

        Vector3 direction = isEndingPerformance
            ? Vector3.down
            : Vector3.up;

        for (int i = 0; i < players.Length; i++)
        {
            Transform player = players[i];

            if (player == null)
            {
                continue;
            }

            player.position =
                performanceStartPositions[i] +
                direction * movedDistance;
        }

        if (performanceElapsedTime < performanceDuration)
        {
            return;
        }

        // 浮動小数点誤差を避け、終了時に指定座標へ固定する。
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null)
            {
                players[i].position =
                    performanceTargetPositions[i];
            }
        }

        isPerformancePlaying = false;

        if (isEndingPerformance)
        {
            gameManager?.CompleteCameraDescent();
        }
        else
        {
            gameManager?.CompleteStartPerformance();
        }
    }

    // 初速度0で下向きに加速する。
    // s = 1/2 * a * t^2
    private float CalculateDescendingDistance(float time)
    {
        return 0.5f * PerformanceAcceleration * time * time;
    }

    // 下降演出の逆再生。
    // 初速度 = aT で上昇し、加速度-aで減速してT秒後に速度0になる。
    // s = v0 * t - 1/2 * a * t^2
    private float CalculateAscendingDistance(float time)
    {
        return StartPerformanceInitialSpeed * time -
               0.5f * PerformanceAcceleration * time * time;
    }

    private void MovePlayersDuringGame()
    {
        Vector3 movement =
            PlayerVelocity * Time.deltaTime;

        foreach (Transform player in players)
        {
            if (player != null)
            {
                player.position += movement;
            }
        }
    }

    public void ResetCameras()
    {
        ResetPlayers();
    }

    public void ResetPlayers()
    {
        isPerformancePlaying = false;
        isEndingPerformance = false;
        performanceElapsedTime = 0f;
        currentCameraIndex = 0;

        if (players != null &&
            initialPlayerPositions != null)
        {
            int count = Mathf.Min(
                players.Length,
                initialPlayerPositions.Length
            );

            for (int i = 0; i < count; i++)
            {
                if (players[i] != null)
                {
                    players[i].position =
                        initialPlayerPositions[i];
                }
            }
        }

        ApplyCurrentCamera();
    }

    private void UpdateCurrentCamera()
    {
        if (Keyboard.current == null ||
            playerCameras == null ||
            playerCameras.Length == 0)
        {
            return;
        }

        int previousIndex = currentCameraIndex;

        if (Keyboard.current.leftArrowKey.wasPressedThisFrame)
        {
            currentCameraIndex = Mathf.Max(
                0,
                currentCameraIndex - 1
            );
        }

        if (Keyboard.current.rightArrowKey.wasPressedThisFrame)
        {
            currentCameraIndex = Mathf.Min(
                playerCameras.Length - 1,
                currentCameraIndex + 1
            );
        }

        if (previousIndex != currentCameraIndex)
        {
            ApplyCurrentCamera();
        }
    }

    private void ApplyCurrentCamera()
    {
        if (playerCameras == null ||
            playerCameras.Length == 0)
        {
            return;
        }

        currentCameraIndex = Mathf.Clamp(
            currentCameraIndex,
            0,
            playerCameras.Length - 1
        );

        for (int i = 0; i < playerCameras.Length; i++)
        {
            Camera playerCamera = playerCameras[i];

            if (playerCamera == null)
            {
                continue;
            }

            bool isCurrent = i == currentCameraIndex;
            playerCamera.enabled = isCurrent;

            AudioListener audioListener =
                playerCamera.GetComponent<AudioListener>();

            if (audioListener != null)
            {
                audioListener.enabled = isCurrent;
            }
        }
    }

    private bool HasRegisteredPlayer()
    {
        if (players == null || players.Length == 0)
        {
            return false;
        }

        foreach (Transform player in players)
        {
            if (player != null)
            {
                return true;
            }
        }

        return false;
    }

    private bool IsWave(GameManager.GameState state)
    {
        return state == GameManager.GameState.Wave1 ||
               state == GameManager.GameState.Wave2 ||
               state == GameManager.GameState.Wave3 ||
               state == GameManager.GameState.Wave4;
    }
}
