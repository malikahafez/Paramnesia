using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Displays the Game End / Victory screen after the Boss and arena enemies are defeated.
/// Can be triggered either directly by RoomController.OnRoomCleared or by CutsceneSequence.onCutsceneFinished
/// on the BossVictoryEscape cutscene.
/// </summary>
public class GameVictoryUI : MonoBehaviour
{
    public static GameVictoryUI Instance { get; private set; }

    [Header("UI References")]
    [SerializeField] private GameObject victoryPanel;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button playAgainButton; // Optional: leave unassigned if you only want Main Menu
    [SerializeField] private TextMeshProUGUI summaryStatsText; // Optional: displays difficulty / completion message

    [Header("Scene Navigation")]
    [SerializeField] private string mainMenuSceneName = "MainMenuScene";
    [SerializeField] private string loadingSceneName = "LoadingScene";
    [SerializeField] private string firstLevelSceneName = "Level 1 Hub";

    [Header("Audio")]
    [SerializeField] private bool playVictoryFanfare = true;

    private bool _isShown;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(false);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        }

        if (playAgainButton != null)
        {
            playAgainButton.onClick.RemoveAllListeners();
            playAgainButton.onClick.AddListener(StartNewRun);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Call this from BossVictoryEscape's On Cutscene Finished event (or directly from RoomController.OnRoomCleared).
    /// </summary>
    public void ShowVictoryScreen()
    {
        if (_isShown) return;
        _isShown = true;

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.bossDefeated = true;
            GameProgressManager.Instance.SaveProgressToDisk();
        }

        if (playVictoryFanfare && AudioManager.Instance != null && AudioManager.Instance.victoryClip != null)
        {
            AudioManager.Instance.PlaySFX(AudioManager.Instance.victoryClip, 0.95f);
        }

        if (summaryStatsText != null)
        {
            string diffLabel = (GameProgressManager.Instance != null &&
                                GameProgressManager.Instance.currentDifficulty == DifficultyMode.Hard)
                ? "HARD MODE"
                : "EASY MODE";

            summaryStatsText.text = $"You managed to survive and escape the zombie infested mansion!\nDifficulty Cleared: {diffLabel}";
        }

        if (victoryPanel != null)
        {
            victoryPanel.SetActive(true);
        }

        // Pause gameplay and release the mouse cursor so the player can click the button
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ReturnToMainMenu()
    {
        AudioManager.Instance?.PlayUIClick();
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    public void StartNewRun()
    {
        AudioManager.Instance?.PlayUIClick();
        Time.timeScale = 1f;

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.ResetAllProgress();
        }

        RoomDoorTransition.SceneToLoad = firstLevelSceneName;
        SceneManager.LoadScene(loadingSceneName);
    }
}