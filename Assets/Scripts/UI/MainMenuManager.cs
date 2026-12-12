using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using StealthGame.Player;

public class MainMenuManager : MonoBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string loadingSceneName = "LoadingScene";
    [SerializeField] private string firstLevelSceneName = "Level 1 Hub";
    [SerializeField] private string firstGameSceneName = "Level 1 Hub";

    [Header("Inspector-Assigned UI Elements")]
    [SerializeField] private Button continueGameButton;
    [SerializeField] private Button easyModeButton;
    [SerializeField] private Button hardModeButton;
    [SerializeField] private TextMeshProUGUI difficultyDescriptionText;
    [SerializeField] private OptionsMenuUI optionsMenuUI;

    private const string EasyDescription = "EASY MODE — 0.6x Enemy Damage | RMB Parry & Block | Crouch Stealth Backstab";
    private const string HardDescription = "HARD MODE — 1.0x Enemy Damage | No Parry/Block | No Stealth One-Shot";

    private void Start()
    {
        AudioManager.Instance?.PlayBGM(AudioManager.Instance.mainMenuBGM);
        RegisterHoverEvents();
        UpdateContinueButtonState();
        UpdateDifficultyUI();
    }

    private void UpdateContinueButtonState()
    {
        if (continueGameButton == null) return;

        bool hasSave = GameProgressManager.Instance != null && GameProgressManager.Instance.HasSavedGame;
        continueGameButton.gameObject.SetActive(hasSave);
    }

    private void RegisterHoverEvents()
    {
        AddHoverListeners(easyModeButton, EasyDescription);
        AddHoverListeners(hardModeButton, HardDescription);
    }

    private void AddHoverListeners(Button button, string hoverDescription)
    {
        if (button == null) return;

        EventTrigger trigger = button.GetComponent<EventTrigger>();
        if (trigger == null)
        {
            trigger = button.gameObject.AddComponent<EventTrigger>();
        }

        EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener(_ =>
        {
            if (difficultyDescriptionText != null)
            {
                difficultyDescriptionText.text = hoverDescription;
            }
        });
        trigger.triggers.Add(enterEntry);

        EventTrigger.Entry exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener(_ => UpdateDifficultyUI());
        trigger.triggers.Add(exitEntry);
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
            difficultyDescriptionText.text = isEasy ? EasyDescription : HardDescription;
        }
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

        // Use firstLevelSceneName ("Level 1 Hub") — or swap to firstGameSceneName if your hub is named "Level 1 Base"
        string startScene = !string.IsNullOrEmpty(firstLevelSceneName) ? firstLevelSceneName : firstGameSceneName;
        RoomDoorTransition.SceneToLoad = startScene;
        SceneManager.LoadScene(loadingSceneName);
    }

    public void ContinueGame()
    {
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);

        string fallbackScene = !string.IsNullOrEmpty(firstLevelSceneName) ? firstLevelSceneName : firstGameSceneName;
        string targetScene = fallbackScene;

        if (GameProgressManager.Instance != null)
        {
            DifficultyMode syncedMode = PlayerCharacterController.CurrentDifficulty == PlayerCharacterController.DifficultyMode.Hard
                ? DifficultyMode.Hard
                : DifficultyMode.Easy;
            GameProgressManager.Instance.SetDifficulty(syncedMode);
            targetScene = GameProgressManager.Instance.GetSavedSceneOrDefault(fallbackScene);
            GameProgressManager.Instance.RestoreSavedInventoryIfNeeded();
        }

        PlayerInventory.Instance?.LoadFromDisk();

        RoomDoorTransition.SceneToLoad = targetScene;
        SceneManager.LoadScene(loadingSceneName);
    }

    public void OpenOptions()
    {
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);
        optionsMenuUI?.OpenOptionsMenu();
    }

    public void QuitGame()
    {
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiClickClip);

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}