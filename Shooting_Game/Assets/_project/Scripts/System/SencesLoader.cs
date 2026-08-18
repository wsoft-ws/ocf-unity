using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    public void LoadHome()
    {
        SceneManager.LoadScene("Home");
    }

    public void LoadGame()
    {
        SceneManager.LoadScene("Game");
    }

    public void LoadResult()
    {
        SceneManager.LoadScene("Result");
    }
}
