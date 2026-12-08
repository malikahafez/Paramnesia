using UnityEngine;
using UnityEngine.SceneManagement;
using StealthGame.Player;

public class MainMenuManager : MonoBehaviour
{
    [Header("Scene Transition")]
    [SerializeField] private string firstGameSceneName = "Level 1 Base"; // Match your gameplay scene name
    [SerializeField] private bool showDifficultySelectorOverlay = true;
    [Header("Options Menu")]
    [SerializeField] private OptionsMenuUI optionsMenuUI;
    public void SelectEasyMode()
    {
        // 1. Update PlayerCharacterController static state
        PlayerCharacterController.CurrentDifficulty = PlayerCharacterController.DifficultyMode.Easy;

        // 2. Sync with GameProgressManager persistent state
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SetDifficulty(DifficultyMode.Easy);
        }

        // 3. Play UI feedback sound
        var profile = PlayerCombatAudioProfile.Load();
        if (profile != null)
        {
            PlayerCombatAudioProfile.Play2D(profile.uiTickClip, 0.55f, 1.0f);
        }

        Debug.Log("[MainMenuManager] Difficulty set to EASY MODE (0.6x Enemy Dmg, RMB Parry/Block, Crouch Stealth Backstab).");
    }

    public void SelectHardMode()
    {
        // 1. Update PlayerCharacterController static state
        PlayerCharacterController.CurrentDifficulty = PlayerCharacterController.DifficultyMode.Hard;

        // 2. Sync with GameProgressManager persistent state
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SetDifficulty(DifficultyMode.Hard);
        }

        // 3. Play UI feedback sound
        var profile = PlayerCombatAudioProfile.Load();
        if (profile != null)
        {
            PlayerCombatAudioProfile.Play2D(profile.uiTickClip, 0.55f, 0.88f);
        }

        Debug.Log("[MainMenuManager] Difficulty set to HARD MODE (1.0x Enemy Dmg, No Parry/Block, No Stealth One-Shot).");
    }

    public void StartEasyGame()
    {
        SelectEasyMode();
        StartGame();
    }

    public void StartHardGame()
    {
        SelectHardMode();
        StartGame();
    }

    public void StartGame()
    {
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.ResetAllProgress();
            // Re-apply the chosen difficulty after reset so it isn't overwritten
            DifficultyMode syncedMode = PlayerCharacterController.CurrentDifficulty == PlayerCharacterController.DifficultyMode.Hard
                ? DifficultyMode.Hard
                : DifficultyMode.Easy;
            GameProgressManager.Instance.SetDifficulty(syncedMode);
        }

        SceneManager.LoadScene(firstGameSceneName);
    }

    public void OpenOptions()
    {
        if (optionsMenuUI != null)
        {
            optionsMenuUI.OpenOptionsMenu();
        }
        Debug.Log("Options menu clicked.");
    }

    public void QuitGame()
    {
        Debug.Log("Quitting game...");
        Application.Quit();
    }

    private void OnGUI()
    {
        if (!showDifficultySelectorOverlay) return;

        var currentDiff = PlayerCharacterController.CurrentDifficulty;
        float panelW = 460f;
        float panelH = 110f;
        float panelX = (Screen.width - panelW) * 0.5f;
        float panelY = Screen.height - panelH - 28f;

        GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperCenter
        };
        boxStyle.normal.textColor = Color.white;

        string desc = currentDiff == PlayerCharacterController.DifficultyMode.Easy
            ? "Active: EASY MODE — 0.6x Enemy Damage | RMB Parry & Block | Crouch Stealth Backstab"
            : "Active: HARD MODE — 1.0x Enemy Damage | No Parry/Block | No Stealth One-Shot";

        GUI.Box(new Rect(panelX, panelY, panelW, panelH), $"Select Difficulty Mode\n{desc}", boxStyle);

        GUIStyle btnStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold
        };

        Color prevColor = GUI.backgroundColor;

        GUI.backgroundColor = currentDiff == PlayerCharacterController.DifficultyMode.Easy
            ? new Color(0.25f, 0.85f, 0.45f, 1f)
            : new Color(0.4f, 0.4f, 0.4f, 0.9f);

        if (GUI.Button(new Rect(panelX + 24f, panelY + 54f, 195f, 40f), "EASY MODE (Parry + Stealth)", btnStyle))
        {
            SelectEasyMode();
        }

        GUI.backgroundColor = currentDiff == PlayerCharacterController.DifficultyMode.Hard
            ? new Color(0.92f, 0.30f, 0.25f, 1f)
            : new Color(0.4f, 0.4f, 0.4f, 0.9f);

        if (GUI.Button(new Rect(panelX + 241f, panelY + 54f, 195f, 40f), "HARD MODE (Full Challenge)", btnStyle))
        {
            SelectHardMode();
        }

        GUI.backgroundColor = prevColor;
    }
}