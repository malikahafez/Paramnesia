using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using TMPro;
using StealthGame;

public enum CutsceneID
{
    HubAmnesiaIntro,    // 1. Level 1 Hub: Amnesia + Grand Door requires Key Fragments
    Level2GateIntro,    // 2. Level 2: Main Gate requires Key Fragments
    BossArenaIntro,     // 3. Boss Arena: Must defeat the Boss and all zombies to escape
    BossVictoryEscape,  // 4. Boss Defeated: Main character finally escapes
    SideQuestMemory     // 5. Resident Side Quest Completed: Memory flashback cutscene
}

[Serializable]
public class CutsceneBeat
{
    [Tooltip("Optional camera transform to blend/snap to during this beat (e.g., looking at the Grand Door or Boss).")]
    public Transform cameraTargetPoint;

    [Tooltip("Optional full-screen illustration / memory CG sprite (leave empty to show live 3D camera view).")]
    public Sprite cgIllustration;

    public string speakerName;

    [TextArea(2, 5)]
    public string subtitleText;

    [Tooltip("Optional voiceover or stinger clip played on this beat.")]
    public AudioClip beatAudioClip;

    [Tooltip("Minimum auto-advance duration if player doesn't press Space/Click (0 = wait for input only).")]
    public float autoAdvanceSeconds = 0f;
}

[Serializable]
public class CutsceneSequence
{
    public CutsceneID id;
    public List<CutsceneBeat> beats = new List<CutsceneBeat>();

    [Tooltip("Optional scene to load immediately after this cutscene ends (e.g., Credits or MainMenu after BossVictoryEscape).")]
    public string loadSceneOnComplete;

    public UnityEvent onCutsceneFinished;
}

public class CutsceneManager : MonoBehaviour
{
    public static CutsceneManager Instance { get; private set; }

    [Header("Cutscene Definitions (Scene-Specific)")]
    [SerializeField] private List<CutsceneSequence> cutscenes = new List<CutsceneSequence>();

    [Header("Letterbox & Dialogue Overlay UI")]
    [SerializeField] private GameObject cutsceneCanvasRoot;
    [SerializeField] private CanvasGroup fadeOverlay;         // Black screen fade image
    [SerializeField] private Image cgDisplayImage;            // Optional memory/escape artwork
    [SerializeField] private TextMeshProUGUI speakerText;
    [SerializeField] private TextMeshProUGUI subtitleText;
    [SerializeField] private GameObject subtitleContainer;
    [SerializeField] private TextMeshProUGUI continuePromptText;
    [SerializeField] private Button skipButton;

    [Header("Player & Camera Lock References")]
    [SerializeField] private MonoBehaviour playerMovementController;
    [SerializeField] private MonoBehaviour playerCameraController;
    [SerializeField] private Camera cutsceneCamera;           // Optional dedicated camera for sweeping angles

    [Header("Auto-Trigger Settings")]
    [SerializeField] private bool playHubIntroOnStart = false;
    [SerializeField] private bool playLevel2IntroOnStart = false;

    [Header("Timing")]
    [SerializeField] private float fadeDuration = 0.45f;
    [SerializeField] private float typewriterSpeed = 0.025f;

    public bool IsPlaying { get; private set; }

    private Coroutine _activeRoutine;
    private bool _advanceRequested;
    private bool _skipRequested;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(false);
        if (cutsceneCamera != null) cutsceneCamera.gameObject.SetActive(false);

        if (skipButton != null)
        {
            skipButton.onClick.RemoveAllListeners();
            skipButton.onClick.AddListener(RequestSkip);
        }
    }

    private void Start()
    {
        // Subscribe to Resident Quest completion for the memory flashback cutscene
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.OnProgressUpdated += CheckQuestCutsceneTrigger;
        }

        // Auto-trigger Level 1 Hub or Level 2 arrival cutscenes once per playthrough
        if (playHubIntroOnStart && !HasSeenCutscene(CutsceneID.HubAmnesiaIntro))
        {
            PlayCutscene(CutsceneID.HubAmnesiaIntro);
        }
        else if (playLevel2IntroOnStart && !HasSeenCutscene(CutsceneID.Level2GateIntro))
        {
            PlayCutscene(CutsceneID.Level2GateIntro);
        }
    }

    private void OnDestroy()
    {
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.OnProgressUpdated -= CheckQuestCutsceneTrigger;
        }

        if (Instance == this)
        {
            TutorialManager.IsCutscenePlaying = false;
            EnemyCombatTarget.HideAllHealthBars = false;
            Instance = null;
        }
    }

    private void Update()
    {
        if (!IsPlaying) return;

        // Advance beat on Space, Enter, E, or Left Click
        if (Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.E) ||
            Input.GetMouseButtonDown(0))
        {
            _advanceRequested = true;
        }
    }

    private void CheckQuestCutsceneTrigger()
    {
        if (IsPlaying || GameProgressManager.Instance == null) return;

        if (GameProgressManager.Instance.residentQuestStatus == ResidentQuestStatus.Completed &&
            !HasSeenCutscene(CutsceneID.SideQuestMemory))
        {
            PlayCutscene(CutsceneID.SideQuestMemory);
        }
    }

    /// <summary>
    /// Plays a cutscene once per playthrough (unless ignoreAlreadySeen is true).
    /// </summary>
    public void PlayCutscene(CutsceneID id, bool ignoreAlreadySeen = false)
    {
        if (IsPlaying) return;
        if (!ignoreAlreadySeen && HasSeenCutscene(id)) return;

        CutsceneSequence seq = cutscenes.Find(c => c.id == id);
        if (seq == null || seq.beats.Count == 0)
        {
            Debug.LogWarning($"[CutsceneManager] No beats configured in Inspector for cutscene: {id}");
            return;
        }

        MarkCutsceneSeen(id);
        _activeRoutine = StartCoroutine(RunCutsceneRoutine(seq));
    }

    // Convenience wrappers for UnityEvents (e.g., RoomController.onRoomCleared)
    public void PlayBossVictoryEscape() => PlayCutscene(CutsceneID.BossVictoryEscape);
    public void PlayBossArenaIntro() => PlayCutscene(CutsceneID.BossArenaIntro);
    public void PlaySideQuestMemory() => PlayCutscene(CutsceneID.SideQuestMemory);

    public void RequestSkip()
    {
        if (IsPlaying) _skipRequested = true;
    }

    private IEnumerator RunCutsceneRoutine(CutsceneSequence seq)
    {
        IsPlaying = true;
        _skipRequested = false;
        TutorialManager.IsCutscenePlaying = true;
        EnemyCombatTarget.HideAllHealthBars = true;

        SetPlayerControlLocked(true);

        if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(true);
        if (cgDisplayImage != null) cgDisplayImage.gameObject.SetActive(false);

        yield return FadeScreen(0f, 1f, fadeDuration * 0.6f);

        if (cutsceneCamera != null) cutsceneCamera.gameObject.SetActive(true);

        foreach (CutsceneBeat beat in seq.beats)
        {
            if (_skipRequested) break;

            // Position cutscene camera if a target point is assigned
            if (cutsceneCamera != null && beat.cameraTargetPoint != null)
            {
                cutsceneCamera.transform.SetPositionAndRotation(
                    beat.cameraTargetPoint.position,
                    beat.cameraTargetPoint.rotation);
            }

            // Show optional CG artwork (ideal for Memory Flashback or Final Escape)
            if (cgDisplayImage != null)
            {
                if (beat.cgIllustration != null)
                {
                    cgDisplayImage.sprite = beat.cgIllustration;
                    cgDisplayImage.gameObject.SetActive(true);
                }
                else
                {
                    cgDisplayImage.gameObject.SetActive(false);
                }
            }

            bool showSubs = AreSubtitlesEnabled();

            if (speakerText != null)
            {
                speakerText.text = beat.speakerName;
                speakerText.gameObject.SetActive(showSubs && !string.IsNullOrEmpty(beat.speakerName));
            }

            if (subtitleContainer != null)
            {
                subtitleContainer.SetActive(showSubs);
            }

            if (beat.beatAudioClip != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(beat.beatAudioClip, 0.9f);
            }

            yield return FadeScreen(1f, 0f, fadeDuration * 0.6f);

            _advanceRequested = false;
            if (continuePromptText != null) continuePromptText.gameObject.SetActive(false);

            if (showSubs)
            {
                if (subtitleText != null) subtitleText.gameObject.SetActive(true);
                yield return TypeText(beat.subtitleText);
            }
            else
            {
                if (subtitleText != null) subtitleText.gameObject.SetActive(false);
                // If subtitles are off and an audio clip is playing, let the clip play unless skipped/advanced
                if (beat.beatAudioClip != null && beat.autoAdvanceSeconds <= 0f)
                {
                    float clipTimer = 0f;
                    while (clipTimer < beat.beatAudioClip.length && !_advanceRequested && !_skipRequested)
                    {
                        clipTimer += Time.unscaledDeltaTime;
                        yield return null;
                    }
                }
            }

            if (continuePromptText != null) continuePromptText.gameObject.SetActive(true);

            // Wait for player input or optional auto-advance timer
            _advanceRequested = false;
            float timer = 0f;
            while (!_advanceRequested && !_skipRequested)
            {
                if (beat.autoAdvanceSeconds > 0f)
                {
                    timer += Time.unscaledDeltaTime;
                    if (timer >= beat.autoAdvanceSeconds) break;
                }
                yield return null;
            }

            if (!_skipRequested)
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.5f);
                yield return FadeScreen(0f, 1f, fadeDuration * 0.4f);
            }
        }

        // Restore gameplay camera & controls
        if (cutsceneCamera != null) cutsceneCamera.gameObject.SetActive(false);
        if (cgDisplayImage != null) cgDisplayImage.gameObject.SetActive(false);
        if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(false);

        yield return FadeScreen(1f, 0f, fadeDuration * 0.6f);

        SetPlayerControlLocked(false);

        IsPlaying = false;
        TutorialManager.IsCutscenePlaying = false;
        EnemyCombatTarget.HideAllHealthBars = false;
        _activeRoutine = null;

        seq.onCutsceneFinished?.Invoke();

        if (!string.IsNullOrEmpty(seq.loadSceneOnComplete))
        {
            SceneManager.LoadScene(seq.loadSceneOnComplete);
        }
    }

    private IEnumerator TypeText(string fullText)
    {
        if (subtitleText == null) yield break;
        subtitleText.text = "";

        if (string.IsNullOrEmpty(fullText)) yield break;

        for (int i = 0; i < fullText.Length; i++)
        {
            if (_advanceRequested || _skipRequested)
            {
                subtitleText.text = fullText;
                yield break;
            }

            subtitleText.text += fullText[i];
            yield return new WaitForSecondsRealtime(typewriterSpeed);
        }
    }

    private IEnumerator FadeScreen(float fromAlpha, float toAlpha, float duration)
    {
        if (fadeOverlay == null || duration <= 0f) yield break;

        fadeOverlay.gameObject.SetActive(true);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            fadeOverlay.alpha = Mathf.Lerp(fromAlpha, toAlpha, elapsed / duration);
            yield return null;
        }
        fadeOverlay.alpha = toAlpha;

        if (toAlpha <= 0.01f)
        {
            fadeOverlay.gameObject.SetActive(false);
        }
    }

    private void SetPlayerControlLocked(bool locked)
    {
        if (playerMovementController != null) playerMovementController.enabled = !locked;
        if (playerCameraController != null) playerCameraController.enabled = !locked;

        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = locked;
    }

    // -----------------------------------------------------------------
    // Persistence helpers (clears automatically when New Game is started)
    // -----------------------------------------------------------------
    public static bool HasSeenCutscene(CutsceneID id)
    {
        return PlayerPrefs.GetInt($"Paramnesia_Cutscene_{id}", 0) == 1;
    }

    public static void MarkCutsceneSeen(CutsceneID id)
    {
        PlayerPrefs.SetInt($"Paramnesia_Cutscene_{id}", 1);
        PlayerPrefs.Save();
    }

    public static void ResetAllCutscenes()
    {
        foreach (CutsceneID id in Enum.GetValues(typeof(CutsceneID)))
        {
            PlayerPrefs.DeleteKey($"Paramnesia_Cutscene_{id}");
        }
        PlayerPrefs.Save();
    }

    public static bool AreSubtitlesEnabled()
    {
        return GameSettingsManager.Instance == null || GameSettingsManager.Instance.SubtitlesEnabled;
    }

    public void ApplySubtitleVisibility()
    {
        bool showSubs = AreSubtitlesEnabled();

        if (subtitleContainer != null)
        {
            subtitleContainer.SetActive(showSubs);
        }
        else
        {
            if (speakerText != null) speakerText.gameObject.SetActive(showSubs && !string.IsNullOrEmpty(speakerText.text));
            if (subtitleText != null) subtitleText.gameObject.SetActive(showSubs);
        }
    }
}