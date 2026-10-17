using UnityEngine;

public class PlayerScore : MonoBehaviour
{
    [SerializeField] private int score;

    public int Score => score;

    public void AddScore(int amount)
    {
        score += amount;
    }

    public void ResetScore()
    {
        score = 0;
    }
}
