using TMPro;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    [Header("スコア表示")]
    [SerializeField]
    private TMP_Text scoreText;

    [Header("現在のスコア・確認用")]
    [SerializeField, Min(0)]
    private int currentScore;

    public int CurrentScore => currentScore;

    private void Start()
    {
        ResetScore();
    }

    /// <summary>
    /// 指定された値を現在のスコアに加算します。
    /// </summary>
    public void AddScore(int scoreValue)
    {
        if (scoreValue <= 0)
        {
            Debug.LogWarning(
                $"加算するスコアが0以下です: {scoreValue}",
                this
            );

            return;
        }

        currentScore += scoreValue;

        UpdateScoreText();

        Debug.Log(
            $"{scoreValue}点を加算しました。" +
            $" 現在のスコア: {currentScore}",
            this
        );
    }

    /// <summary>
    /// スコアを0に戻します。
    /// </summary>
    public void ResetScore()
    {
        currentScore = 0;
        UpdateScoreText();
    }

    private void UpdateScoreText()
    {
        if (scoreText == null)
        {
            return;
        }

        scoreText.text = $"スコア {currentScore}";
    }
}