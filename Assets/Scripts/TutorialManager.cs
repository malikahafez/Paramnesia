using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using StealthGame;

public enum TutorialID
{
    MovementBasics,      // Interactive: WASD/Arrows -> Space -> Shift -> C
    CombatBasics,        // Interactive: LMB -> (Easy Mode: RMB -> C + LMB)
    RoomClearAndKeys,    // Auto-dismiss: Defeat all enemies + collect Key Fragment + [E]
    CollectiblesAndShop, // Auto-dismiss: Enemy drops + [E] Merchant Shop
    InventoryViewer,     // Auto-dismiss: [I] Inventory
    PotionsUsage,        // Auto-dismiss: [Tab] switch + [R] drink potion
    WeaponSwitching,     // Auto-dismiss: [1/2/3] or [Scroll] switch weapon
    EnemyMeleeDining,    // Auto-dismiss: Dining Room Melee enemy
    EnemyToxicBedroom,   // Auto-dismiss: Bedroom Toxic enemy
    EnemyBruteBallroom   // Auto-dismiss: Ballroom Brute enemy
}

public enum TutorialInputRequirement
{
    None,           // Auto-dismisses after autoHideSeconds (or Dismiss button)
    MoveKeys,       // WASD or Arrow keys
    JumpKey,        // Spacebar
    SprintKey,      // Left/Right Shift
    CrouchKey,      // C
    AttackClick,    // Left Mouse Button (LMB)
    ParryClick,     // Right Mouse Button (RMB - Easy Mode)
    StealthKillKeys // C + Left Mouse Button (Easy Mode)
}

[Serializable]
public class TutorialStep
{
    [TextArea(1, 3)]
    public string promptText;
    public TutorialInputRequirement requiredInput = TutorialInputRequirement.None;
    public bool easyModeOnly = false;
}

[Serializable]
public class TutorialEntry
{
    public TutorialID id;
    public string title;
    public List<TutorialStep> steps = new List<TutorialStep>();
    public Sprite icon;
    [Tooltip("Used only when steps have requiredInput == None.")]
    public float autoHideSeconds = 4f;
}

public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    [Header("Tutorial Database")]
    [SerializeField] private List<TutorialEntry> tutorials = new List<TutorialEntry>();

    [Header("HUD Banner UI")]
    [SerializeField] private GameObject bannerPanel;
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private Image iconImage;
    [SerializeField] private Button dismissButton;

    [Header("Interactive Step Timing")]
    [Tooltip("How long the game unpauses after pressing the required key so the player sees the action before re-pausing.")]
    [SerializeField] private float actionPreviewSeconds = 0.85f;

    [Header("Debug")]
    [SerializeField] private bool resetTutorialsOnStartup = false;

    public static bool IsCutscenePlaying = false;
    public bool IsTutorialActive => _activeEntry != null;

    private readonly HashSet<TutorialID> _shownTutorials = new HashSet<TutorialID>();
    private readonly Queue<TutorialEntry> _pendingQueue = new Queue<TutorialEntry>();

    private TutorialEntry _activeEntry;
    private int _currentStepIndex;
    private float _hideTimer;
    private float _stepStartUnscaledTime;
    private bool _didPauseGame;
    private bool _isPreviewingAction;
    private Coroutine _previewRoutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent != null) transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);

            if (tutorials == null || tutorials.Count == 0)
            {
                PopulateDefaultTutorials();
            }

            if (resetTutorialsOnStartup)
            {
                PlayerPrefs.DeleteKey("Paramnesia_ShownTutorials");
                PlayerPrefs.Save();
            }

            LoadShownTutorials();
        }
        else if (Instance != this)
        {
            if (bannerPanel != null)
            {
                Instance.BindUI(bannerPanel, titleText, bodyText, iconImage, dismissButton);
            }

            if (Instance.gameObject == gameObject) Destroy(this);
            else Destroy(gameObject);
            return;
        }

        BindUI(bannerPanel, titleText, bodyText, iconImage, dismissButton);
    }

    public void BindUI(
        GameObject newBannerPanel,
        TextMeshProUGUI newTitleText,
        TextMeshProUGUI newBodyText,
        Image newIconImage,
        Button newDismissButton)
    {
        bannerPanel = newBannerPanel;
        titleText = newTitleText;
        bodyText = newBodyText;
        iconImage = newIconImage;
        dismissButton = newDismissButton;

        if (dismissButton != null)
        {
            dismissButton.onClick.RemoveAllListeners();
            dismissButton.onClick.AddListener(HideCurrentTutorial);
        }

        if (bannerPanel != null)
        {
            bannerPanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ClearActiveTutorialState();

        if (bannerPanel == null)
        {
            GameObject foundBanner = GameObject.Find("TutorialBannerPanel");
            if (foundBanner != null)
            {
                BindUI(
                    foundBanner,
                    foundBanner.transform.Find("TitleText")?.GetComponent<TextMeshProUGUI>(),
                    foundBanner.transform.Find("BodyText")?.GetComponent<TextMeshProUGUI>(),
                    foundBanner.transform.Find("IconImage")?.GetComponent<Image>(),
                    foundBanner.GetComponentInChildren<Button>(true)
                );
            }
        }

        if (bannerPanel != null)
        {
            bannerPanel.SetActive(false);
        }
    }

    private void Update()
    {
        if (IsCutscenePlaying)
        {
            if (bannerPanel != null && bannerPanel.activeSelf) bannerPanel.SetActive(false);
            return;
        }

        if (_activeEntry == null)
        {
            if (_pendingQueue.Count > 0)
            {
                StartEntry(_pendingQueue.Dequeue());
            }
            return;
        }

        // Currently unpaused while the player watches their character perform the action
        if (_isPreviewingAction) return;

        TutorialStep step = GetCurrentStep();
        if (step == null)
        {
            HideCurrentTutorial();
            return;
        }

        // Small 0.15s buffer so the key held while entering a trigger doesn't immediately skip step 1
        if (Time.unscaledTime - _stepStartUnscaledTime < 0.15f) return;

        if (step.requiredInput != TutorialInputRequirement.None)
        {
            if (CheckRequiredInputPressed(step.requiredInput))
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.7f);
                _previewRoutine = StartCoroutine(PreviewActionThenAdvanceRoutine());
            }
        }
        else
        {
            _hideTimer -= Time.unscaledDeltaTime;
            if (_hideTimer <= 0f)
            {
                HideCurrentTutorial();
            }
        }
    }

    private IEnumerator PreviewActionThenAdvanceRoutine()
    {
        _isPreviewingAction = true;

        // Unpause so the player sees their character move, jump, sprint, crouch, attack, or parry
        ResumeGameAfterTutorial();

        yield return new WaitForSecondsRealtime(Mathf.Max(0.25f, actionPreviewSeconds));

        _isPreviewingAction = false;
        _previewRoutine = null;

        if (_activeEntry == null) yield break;

        // Check if another valid step remains before re-pausing
        if (HasMoreValidSteps())
        {
            PauseGameForTutorial();
            AdvanceToNextValidStep();
        }
        else
        {
            // Final step finished -> close banner and leave the game unpaused
            HideCurrentTutorial();
        }
    }

    public void TriggerTutorial(TutorialID id)
    {
        if (_shownTutorials.Contains(id)) return;

        TutorialEntry entry = tutorials.Find(t => t.id == id);
        if (entry == null || entry.steps == null || entry.steps.Count == 0)
        {
            Debug.LogWarning($"[TutorialManager] Missing TutorialEntry or steps for: {id}");
            return;
        }

        if (bannerPanel == null)
        {
            Debug.LogWarning($"[TutorialManager] Cannot display '{id}' because bannerPanel is null in scene '{SceneManager.GetActiveScene().name}'.");
            return;
        }

        _shownTutorials.Add(id);
        SaveShownTutorials();

        if (IsCutscenePlaying || _activeEntry != null)
        {
            _pendingQueue.Enqueue(entry);
        }
        else
        {
            StartEntry(entry);
        }
    }

    private void StartEntry(TutorialEntry entry)
    {
        _activeEntry = entry;
        _currentStepIndex = -1;
        _isPreviewingAction = false;

        if (bannerPanel != null) bannerPanel.SetActive(true);
        if (titleText != null) titleText.text = entry.title;

        if (iconImage != null)
        {
            iconImage.sprite = entry.icon;
            iconImage.gameObject.SetActive(entry.icon != null);
        }

        PauseGameForTutorial();
        AdvanceToNextValidStep();
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.6f);
    }

    private bool HasMoreValidSteps()
    {
        if (_activeEntry == null) return false;

        bool isEasyMode = GameProgressManager.Instance == null ||
                          GameProgressManager.Instance.currentDifficulty == DifficultyMode.Easy;

        for (int i = _currentStepIndex + 1; i < _activeEntry.steps.Count; i++)
        {
            TutorialStep candidate = _activeEntry.steps[i];
            if (!candidate.easyModeOnly || isEasyMode) return true;
        }
        return false;
    }

    private void AdvanceToNextValidStep()
    {
        if (_activeEntry == null) return;

        bool isEasyMode = GameProgressManager.Instance == null ||
                          GameProgressManager.Instance.currentDifficulty == DifficultyMode.Easy;

        _currentStepIndex++;
        while (_currentStepIndex < _activeEntry.steps.Count)
        {
            TutorialStep candidate = _activeEntry.steps[_currentStepIndex];
            if (!candidate.easyModeOnly || isEasyMode)
            {
                ShowStep(candidate);
                return;
            }
            _currentStepIndex++;
        }

        HideCurrentTutorial();
    }

    private void ShowStep(TutorialStep step)
    {
        _stepStartUnscaledTime = Time.unscaledTime;
        _hideTimer = Mathf.Max(2f, _activeEntry.autoHideSeconds);

        if (bodyText != null)
        {
            bodyText.text = step.promptText;
        }

        if (dismissButton != null)
        {
            dismissButton.gameObject.SetActive(step.requiredInput == TutorialInputRequirement.None);
        }
    }

    private TutorialStep GetCurrentStep()
    {
        if (_activeEntry == null || _currentStepIndex < 0 || _currentStepIndex >= _activeEntry.steps.Count)
            return null;
        return _activeEntry.steps[_currentStepIndex];
    }

    private bool CheckRequiredInputPressed(TutorialInputRequirement req)
    {
        switch (req)
        {
            case TutorialInputRequirement.MoveKeys:
                return Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.A) ||
                       Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.D) ||
                       Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow) ||
                       Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow);

            case TutorialInputRequirement.JumpKey:
                return Input.GetKeyDown(KeyCode.Space);

            case TutorialInputRequirement.SprintKey:
                return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);

            case TutorialInputRequirement.CrouchKey:
                return Input.GetKeyDown(KeyCode.C);

            case TutorialInputRequirement.AttackClick:
                return Input.GetMouseButtonDown(0);

            case TutorialInputRequirement.ParryClick:
                return Input.GetMouseButtonDown(1);

            case TutorialInputRequirement.StealthKillKeys:
                return (Input.GetKey(KeyCode.C) && Input.GetMouseButtonDown(0)) ||
                       (Input.GetMouseButton(0) && Input.GetKeyDown(KeyCode.C));

            default:
                return false;
        }
    }

    public void HideCurrentTutorial()
    {
        ClearActiveTutorialState();
        if (bannerPanel != null) bannerPanel.SetActive(false);
    }

    private void ClearActiveTutorialState()
    {
        if (_previewRoutine != null)
        {
            StopCoroutine(_previewRoutine);
            _previewRoutine = null;
        }

        _isPreviewingAction = false;
        _activeEntry = null;
        _currentStepIndex = -1;
        ResumeGameAfterTutorial();
    }

    private void PauseGameForTutorial()
    {
        if (Time.timeScale > 0f)
        {
            Time.timeScale = 0f;
            _didPauseGame = true;
            EnemyCombatTarget.HideAllHealthBars = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void ResumeGameAfterTutorial()
    {
        if (_didPauseGame)
        {
            _didPauseGame = false;
            Time.timeScale = 1f;
            EnemyCombatTarget.HideAllHealthBars = false;

            if (!IsCutscenePlaying)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }

    public void ResetAllTutorials()
    {
        _shownTutorials.Clear();
        _pendingQueue.Clear();
        HideCurrentTutorial();
        PlayerPrefs.DeleteKey("Paramnesia_ShownTutorials");
        PlayerPrefs.Save();
    }

    private void SaveShownTutorials()
    {
        PlayerPrefs.SetString("Paramnesia_ShownTutorials", string.Join("|", _shownTutorials));
        PlayerPrefs.Save();
    }

    private void LoadShownTutorials()
    {
        _shownTutorials.Clear();
        string raw = PlayerPrefs.GetString("Paramnesia_ShownTutorials", "");
        if (string.IsNullOrEmpty(raw)) return;

        foreach (string token in raw.Split('|'))
        {
            if (Enum.TryParse(token, out TutorialID parsed))
            {
                _shownTutorials.Add(parsed);
            }
        }
    }

    [ContextMenu("Populate Default Tutorials")]
    public void PopulateDefaultTutorials()
    {
        tutorials = new List<TutorialEntry>
        {
            new TutorialEntry
            {
                id = TutorialID.MovementBasics,
                title = "Movement",
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Press [WASD] or [Arrow Keys] to move.", requiredInput = TutorialInputRequirement.MoveKeys },
                    new TutorialStep { promptText = "Press [Space] to jump.", requiredInput = TutorialInputRequirement.JumpKey },
                    new TutorialStep { promptText = "Press [Shift] to sprint.", requiredInput = TutorialInputRequirement.SprintKey },
                    new TutorialStep { promptText = "Press [C] to crouch and move quietly.", requiredInput = TutorialInputRequirement.CrouchKey }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.CombatBasics,
                title = "Combat",
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Press [LMB] to attack.", requiredInput = TutorialInputRequirement.AttackClick },
                    new TutorialStep { promptText = "Press [RMB] to parry incoming attacks.", requiredInput = TutorialInputRequirement.ParryClick, easyModeOnly = true },
                    new TutorialStep { promptText = "Crouch behind an unaware enemy and press [C + LMB] for a stealth kill.", requiredInput = TutorialInputRequirement.StealthKillKeys, easyModeOnly = true }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.RoomClearAndKeys,
                title = "Exit Doors",
                autoHideSeconds = 4.5f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Defeat all enemies and grab the Key Fragment to unseal the exit. Press [E] to open doors." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.CollectiblesAndShop,
                title = "Drops & Merchant",
                autoHideSeconds = 4.5f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Enemies drop Bones, Slime, and Hearts. Press [E] at the Merchant to craft potions." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.InventoryViewer,
                title = "Inventory",
                autoHideSeconds = 4f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Press [I] to open your Inventory." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.PotionsUsage,
                title = "Potions",
                autoHideSeconds = 4.5f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Press [Tab] to switch potions, and [R] to drink." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.WeaponSwitching,
                title = "Weapons",
                autoHideSeconds = 4f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Press [1 / 2 / 3] or use [Scroll Wheel] to switch weapons." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.EnemyMeleeDining,
                title = "Melee Stalker",
                autoHideSeconds = 4.5f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Fast close-range attacker. Watch for [!] STRIKING—sprint back with [Shift] or parry with [RMB]." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.EnemyToxicBedroom,
                title = "Toxic Enemy",
                autoHideSeconds = 4.5f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "Releases poison hazards. Use [Shift] or [Space] to clear poison zones between attacks." }
                }
            },
            new TutorialEntry
            {
                id = TutorialID.EnemyBruteBallroom,
                title = "Heavy Brute",
                autoHideSeconds = 4.5f,
                steps = new List<TutorialStep>
                {
                    new TutorialStep { promptText = "High health and heavy slams. Bait the swing, sprint behind with [Shift], and strike." }
                }
            }
        };
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Debug/Reset Tutorials Only")]
    private static void EditorResetTutorialsOnly()
    {
        PlayerPrefs.DeleteKey("Paramnesia_ShownTutorials");
        PlayerPrefs.Save();

        if (Instance != null)
        {
            Instance.ResetAllTutorials();
        }

        Debug.Log("[Debug] Cleared all shown tutorials (disk + memory).");
    }
#endif
}