using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using StealthGame.Player;

public class MainMenuManager : MonoBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string firstGameSceneName = "Level 1 Base";

    [Header("Inspector-Assigned UI Elements")]
    [SerializeField] private Button easyModeButton;
    [SerializeField] private Button hardModeButton;
    [SerializeField] private TextMeshProUGUI difficultyDescriptionText;
    [SerializeField] private OptionsMenuUI optionsMenuUI;

    private void Start()
    {
        AudioManager.Instance?.PlayBGM(AudioManager.Instance.mainMenuBGM);
        UpdateDifficultyUI();
    }

    public void SelectEasyMode()
    {
        PlayerCharacterController.CurrentDifficulty = PlayerCharacterController.DifficultyMode.Easy;
        GameProgressManager.Instance?.SetDifficulty(DifficultyMode.Easy);
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);
        UpdateDifficultyUI();
    }

    public void SelectHardMode()
    {
        PlayerCharacterController.CurrentDifficulty = PlayerCharacterController.DifficultyMode.Hard;
        GameProgressManager.Instance?.SetDifficulty(DifficultyMode.Hard);
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);
        UpdateDifficultyUI();
    }

    private void UpdateDifficultyUI()
    {
        bool isEasy = PlayerCharacterController.CurrentDifficulty == PlayerCharacterController.DifficultyMode.Easy;

        if (difficultyDescriptionText != null)
        {
            difficultyDescriptionText.text = isEasy
                ? "EASY MODE — 0.6x Enemy Damage | RMB Parry & Block | Crouch Stealth Backstab"
                : "HARD MODE — 1.0x Enemy Damage | No Parry/Block | No Stealth One-Shot";
        }

        // Optional visual highlight on the active difficulty button
        if (easyModeButton != null) easyModeButton.interactable = !isEasy;
        if (hardModeButton != null) hardModeButton.interactable = isEasy;
    }

    public void StartGame()
    {
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.ResetAllProgress();
            DifficultyMode syncedMode = PlayerCharacterController.CurrentDifficulty == PlayerCharacterController.DifficultyMode.Hard
                ? DifficultyMode.Hard
                : DifficultyMode.Easy;
            GameProgressManager.Instance.SetDifficulty(syncedMode);
        }

        SceneManager.LoadScene(firstGameSceneName);
    }

    public void OpenOptions()
    {
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);
        optionsMenuUI?.OpenOptionsMenu();
    }

    public void QuitGame()
    {
        Application.Quit();
    }
}