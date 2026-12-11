using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using StealthGame;

public class PauseMenuManager : MonoBehaviour
{
    [Header("UI Reference")]
    [SerializeField] private GameObject pauseMenuCanvas;

    [Header("Scene Names")]
    [SerializeField] private string firstGameSceneName = "Level 1 Hub"; // Match Build Settings scene name
    [SerializeField] private string mainMenuSceneName = "MainMenuScene";
    [Header("Options Menu")]
    [SerializeField] private OptionsMenuUI optionsMenuUI;
    // Add these fields to your PauseMenu script:
    [Header("Return to Level Hub")]
    [SerializeField] private Button backToHubButton;
    [SerializeField] private string level1HubSceneName = "Level 1 Hub"; // Exact scene name for Level 1 Hub
    [SerializeField] private string level2HubSceneName = "Level 2 Base";  // Exact scene name for Level 2 Hub
    private bool isPaused = false;

    private void Start()
    {
        if (backToHubButton != null)
        {
            backToHubButton.onClick.RemoveAllListeners();
            backToHubButton.onClick.AddListener(ReturnToLevelHub);
        }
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
        EnemyCombatTarget.HideAllHealthBars = false;
        Time.timeScale = 1f;
        isPaused = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void PauseGame()
    {
        if (pauseMenuCanvas != null) pauseMenuCanvas.SetActive(true);
        UpdateBackToHubButtonVisibility();
        EnemyCombatTarget.HideAllHealthBars = true;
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
    private void UpdateBackToHubButtonVisibility()
    {
        if (backToHubButton == null) return;

        // RoomController exists one-per-room scene, and is absent in Hubs and Main Menu
        bool isInRoom = FindFirstObjectByType<RoomController>() != null;
        backToHubButton.gameObject.SetActive(isInRoom);
    }
    public void ReturnToLevelHub()
    {
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);

        // Unpause time and reset cursor state before leaving the room
        Time.timeScale = 1f;

        int level = GameProgressManager.Instance != null ? GameProgressManager.Instance.currentLevel : 1;
        string targetHubScene = (level == 2) ? level2HubSceneName : level1HubSceneName;

        if (string.IsNullOrEmpty(targetHubScene))
        {
            Debug.LogWarning("[PauseMenu] Target Hub scene name is empty! Check Inspector fields.");
            return;
        }

        SceneManager.LoadScene(targetHubScene);
    }
}