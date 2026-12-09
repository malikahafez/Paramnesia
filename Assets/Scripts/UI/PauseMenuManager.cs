using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenuManager : MonoBehaviour
{
    [Header("UI Reference")]
    [SerializeField] private GameObject pauseMenuCanvas;

    [Header("Scene Names")]
    [SerializeField] private string firstGameSceneName = "Level 1 Hub"; // Match Build Settings scene name
    [SerializeField] private string mainMenuSceneName = "MainMenuScene";
    [Header("Options Menu")]
    [SerializeField] private OptionsMenuUI optionsMenuUI;
    private bool isPaused = false;

    private void Start()
    {
        if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(false);
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused) ResumeGame();
            else PauseGame();
        }
    }
    public void OpenOptions()
    {
        if (optionsMenuUI != null)
        {
            optionsMenuUI.OpenOptionsMenu();
        }
        Debug.Log("Options menu clicked.");
    }

    public void ResumeGame()
    {
        if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(false);
        Time.timeScale = 1f;
        isPaused = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void PauseGame()
    {
        if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(true);
        Time.timeScale = 0f;
        isPaused = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // Use this for "New Game" to start completely fresh from the top
    public void StartNewGame()
    {
        Time.timeScale = 1f;
        // Wipe story, rooms, inventory and carried player state; the chosen difficulty is kept.
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.ResetAllProgress();
        SceneManager.LoadScene(firstGameSceneName);
    }

    // Use this if you want a separate "Restart Room" button
    public void RestartCurrentScene()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void QuitToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }
}