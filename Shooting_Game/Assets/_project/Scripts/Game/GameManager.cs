using UnityEngine;

public class GameManager : MonoBehaviour
{
    [SerializeField] private bool isPlaying;

    private void Start()
    {
        StartGame();
    }

    private void StartGame()
    {
        isPlaying = true;

        Debug.Log("ゲーム開始");

        // ゲーム開始時の処理をここに書く
    }
}