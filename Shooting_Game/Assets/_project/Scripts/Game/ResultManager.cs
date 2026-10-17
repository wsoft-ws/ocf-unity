using TMPro;
using UnityEngine;

public class ResultManager : MonoBehaviour
{
    [System.Serializable]
    private class PlayerResult
    {
        [Header("スコア")]
        [SerializeField]
        private PlayerScore playerScore;

        [Header("Playerの子にあるResultBoard")]
        [SerializeField]
        private Transform resultBoard;

        [SerializeField]
        private TMP_Text scoreText;

        [Header("ResultBoardだけに適用する移動")]
        [SerializeField, Min(0f)]
        private float waitingOffsetY = 10f;

        [SerializeField]
        private float displayOffsetZ = 5f;

        [SerializeField, Min(0.01f)]
        private float slideSpeed = 5f;

        private Vector3 originalLocalPosition;
        private Vector3 displayLocalPosition;
        private Vector3 waitingLocalPosition;
        private bool initialized;
        private bool isSliding;

        public bool IsSliding => isSliding;

        public void Initialize()
        {
            if (initialized || resultBoard == null)
            {
                return;
            }

            originalLocalPosition = resultBoard.localPosition;

            displayLocalPosition =
                originalLocalPosition +
                new Vector3(0f, 0f, displayOffsetZ);

            waitingLocalPosition =
                displayLocalPosition +
                new Vector3(0f, -waitingOffsetY, 0f);

            initialized = true;
        }

        public void MoveToWaitingPosition()
        {
            Initialize();
            isSliding = false;

            if (!initialized || resultBoard == null)
            {
                return;
            }

            // Playerの子のうち、ResultBoardだけを動かす。
            resultBoard.localPosition = waitingLocalPosition;
        }

        public void BeginSlide()
        {
            Initialize();

            if (!initialized || resultBoard == null)
            {
                isSliding = false;
                return;
            }

            resultBoard.localPosition = waitingLocalPosition;
            UpdateResultText();
            isSliding = true;
        }

        public void UpdateSlide()
        {
            if (!isSliding || resultBoard == null)
            {
                isSliding = false;
                return;
            }

            resultBoard.localPosition = Vector3.MoveTowards(
                resultBoard.localPosition,
                displayLocalPosition,
                slideSpeed * Time.deltaTime
            );

            if (resultBoard.localPosition == displayLocalPosition)
            {
                isSliding = false;
            }
        }

        public void ResetScore()
        {
            playerScore?.ResetScore();
        }

        private void UpdateResultText()
        {
            if (scoreText == null)
            {
                return;
            }

            int score = playerScore != null
                ? playerScore.Score
                : 0;

            scoreText.text =
                $"SCORE\n" +
                $"{score:00000000}\n\n" +
                "Thank you for playing!";
        }
    }

    [Header("参照")]
    [SerializeField]
    private GameManager gameManager;

    [Header("PlayerA、PlayerB、PlayerCの順に登録")]
    [SerializeField]
    private PlayerResult[] playerResults =
        new PlayerResult[3];

    private bool isSlidePlaying;

    private void Awake()
    {
        foreach (PlayerResult playerResult in playerResults)
        {
            playerResult?.Initialize();
        }
    }

    private void Start()
    {
        ResetResultBoards();
    }

    private void Update()
    {
        if (!isSlidePlaying)
        {
            return;
        }

        bool allCompleted = true;

        foreach (PlayerResult playerResult in playerResults)
        {
            if (playerResult == null)
            {
                continue;
            }

            playerResult.UpdateSlide();

            if (playerResult.IsSliding)
            {
                allCompleted = false;
            }
        }

        if (!allCompleted)
        {
            return;
        }

        isSlidePlaying = false;
        gameManager?.CompleteResultBoardSlide();
    }

    public void BeginResultBoardSlide()
    {
        foreach (PlayerResult playerResult in playerResults)
        {
            playerResult?.BeginSlide();
        }

        isSlidePlaying = true;
    }

    public void ResetResultBoards()
    {
        isSlidePlaying = false;

        foreach (PlayerResult playerResult in playerResults)
        {
            playerResult?.MoveToWaitingPosition();
        }
    }

    public void ResetScores()
    {
        foreach (PlayerResult playerResult in playerResults)
        {
            playerResult?.ResetScore();
        }
    }
}
