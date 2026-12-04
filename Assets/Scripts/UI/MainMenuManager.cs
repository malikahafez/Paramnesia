using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string firstGameSceneName = "Level1"; // Match your gameplay scene name

    public void SelectEasyMode() => GameProgressManager.Instance?.SetDifficulty(DifficultyMode.Easy);
    public void SelectHardMode() => GameProgressManager.Instance?.SetDifficulty(DifficultyMode.Hard);

    public void StartGame()
    {
        GameProgressManager.Instance?.ResetAllProgress();
        SceneManager.LoadScene(firstGameSceneName);
    }

    public void OpenOptions()
    {
        Debug.Log("Options menu clicked.");
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }
}