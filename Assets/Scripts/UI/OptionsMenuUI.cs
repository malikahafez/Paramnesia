using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class OptionsMenuUI : MonoBehaviour
{
    [Header("Main Options Panel")]
    [SerializeField] private GameObject optionsPanel;

    [Header("Audio Controls")]
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private TextMeshProUGUI musicValueText; // Optional: shows "80%"
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private TextMeshProUGUI sfxValueText;   // Optional: shows "80%"

    [Header("Subtitles Control")]
    [SerializeField] private Toggle subtitlesToggle;

    [Header("Controls Layout / Reminder")]
    [SerializeField] private GameObject controlsLayoutPanel; // Sub-panel or box showing keybindings
    [SerializeField] private TextMeshProUGUI controlsReminderText; // Optional auto-filled text
    [SerializeField] private Button showControlsButton;      // Optional button to toggle controls view
    [SerializeField] private Button closeControlsButton;     // Optional button to close controls sub-panel

    [Header("Navigation")]
    [SerializeField] private Button closeOptionsButton;

    private void Awake()
    {
        // Ensure GameSettingsManager exists even if testing a scene directly
        if (GameSettingsManager.Instance == null)
        {
            GameObject go = new GameObject("GameSettingsManager");
            go.AddComponent<GameSettingsManager>();
        }

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.minValue = 0f;
            musicVolumeSlider.maxValue = 1f;
            musicVolumeSlider.onValueChanged.AddListener(OnMusicSliderChanged);
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.minValue = 0f;
            sfxVolumeSlider.maxValue = 1f;
            sfxVolumeSlider.onValueChanged.AddListener(OnSFXSliderChanged);
        }

        if (subtitlesToggle != null)
        {
            subtitlesToggle.onValueChanged.AddListener(OnSubtitlesToggled);
        }

        if (showControlsButton != null) showControlsButton.onClick.AddListener(OpenControlsPanel);
        if (closeControlsButton != null) closeControlsButton.onClick.AddListener(CloseControlsPanel);
        if (closeOptionsButton != null) closeOptionsButton.onClick.AddListener(CloseOptionsMenu);

        PopulateDefaultControlsText();
    }

    private void OnEnable()
    {
        SyncUIWithSavedSettings();
        if (controlsLayoutPanel != null && showControlsButton != null)
        {
            controlsLayoutPanel.SetActive(false);
        }
    }

    public void OpenOptionsMenu()
    {
        if (optionsPanel != null) optionsPanel.SetActive(true);
        SyncUIWithSavedSettings();
    }

    public void CloseOptionsMenu()
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
    }

    public void OpenControlsPanel()
    {
        if (controlsLayoutPanel != null) controlsLayoutPanel.SetActive(true);
    }

    public void CloseControlsPanel()
    {
        if (controlsLayoutPanel != null) controlsLayoutPanel.SetActive(false);
    }

    private void SyncUIWithSavedSettings()
    {
        var settings = GameSettingsManager.Instance;
        if (settings == null) return;

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.SetValueWithoutNotify(settings.MusicVolume);
            UpdatePercentText(musicValueText, settings.MusicVolume);
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.SetValueWithoutNotify(settings.SFXVolume);
            UpdatePercentText(sfxValueText, settings.SFXVolume);
        }

        if (subtitlesToggle != null)
        {
            subtitlesToggle.SetIsOnWithoutNotify(settings.SubtitlesEnabled);
        }
    }

    private void OnMusicSliderChanged(float value)
    {
        GameSettingsManager.Instance?.SetMusicVolume(value);
        UpdatePercentText(musicValueText, value);
    }

    private void OnSFXSliderChanged(float value)
    {
        GameSettingsManager.Instance?.SetSFXVolume(value);
        UpdatePercentText(sfxValueText, value);
    }

    private void OnSubtitlesToggled(bool isOn)
    {
        GameSettingsManager.Instance?.SetSubtitlesEnabled(isOn);
        CutsceneManager.Instance?.ApplySubtitleVisibility();
    }

    private void UpdatePercentText(TextMeshProUGUI label, float normalizedValue)
    {
        if (label != null) label.text = Mathf.RoundToInt(normalizedValue * 100f) + "%";
    }

    private void PopulateDefaultControlsText()
    {
        if (controlsReminderText == null) return;

        controlsReminderText.text =
            "<b>MOVEMENT & CAMERA</b>\n" +
            "• <b>WASD / Arrow Keys:</b> Move\n" +
            "• <b>Shift:</b> Sprint\n" +
            "• <b>Spacebar:</b> Jump\n" +
            "• <b>C:</b> Crouch (Stealth)\n" +
            "• <b>V:</b> Toggle 1st / 3rd Person View\n\n" +
            "<b>COMBAT, ITEMS & INTERACTION</b>\n" +
            "• <b>Left Click (LMB):</b> Attack\n" +
            "• <b>Right Click (RMB):</b> Parry / Block (Easy Mode)\n" +
            "• <b>C + LMB (Behind Enemy):</b> Stealth Kill (Easy Mode)\n" +
            "• <b>1 / 2 / 3 or Scroll Wheel:</b> Switch Weapon\n" +
            "• <b>Tab / R:</b> Switch Potion / Use Potion\n" +
            "• <b>E:</b> Interact or Open Doors\n" +
            "• <b>I:</b> Open / Close Inventory\n" +
            "• <b>ESC:</b> Pause Menu";
    }
}