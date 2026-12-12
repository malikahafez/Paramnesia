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
    [Header("Camera Framing (Pick One or Leave Empty for Player Cam)")]
    [Tooltip("Optional: Assign a dedicated Cinemachine Virtual Camera for this specific shot (overrides shared cutsceneVirtualCamera).")]
    public GameObject beatVirtualCamera;

    [Tooltip("Start position & rotation for the shared Cutscene Virtual Camera.")]
    public Transform cameraTargetPoint;

    [Tooltip("Optional: End position & rotation if you want the camera to slowly pan/dolly during this beat.")]
    public Transform cameraEndPoint;

    [Tooltip("Duration in seconds for the camera pan from cameraTargetPoint to cameraEndPoint.")]
    public float cameraPanDuration = 4f;

    [Header("Visuals & Dialogue")]
    [Tooltip("Optional full-screen illustration / memory CG sprite (leave empty to show live 3D Cinemachine view).")]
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

    [Tooltip("Optional scene to load immediately after this cutscene ends.")]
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
    [SerializeField] private GameObject subtitleContainer;
    [SerializeField] private CanvasGroup fadeOverlay;
    [SerializeField] private Image cgDisplayImage;
    [SerializeField] private TextMeshProUGUI speakerText;
    [SerializeField] private TextMeshProUGUI subtitleText;
    [SerializeField] private TextMeshProUGUI continuePromptText;
    [SerializeField] private Button skipButton;

    [Header("Player & Cinemachine References")]
    [SerializeField] private MonoBehaviour playerMovementController;
    [Tooltip("Assign your Cinemachine Input Axis Controller or camera look script so mouse movement doesn't fight the cutscene.")]
    [SerializeField] private MonoBehaviour playerCameraInputController;
    [Tooltip("Assign a high-priority CinemachineCamera / CinemachineVirtualCamera GameObject (kept inactive until a cutscene starts).")]
    [SerializeField] private GameObject cutsceneVirtualCamera;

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

    private GameObject _activeBeatVirtualCamera;
    private Coroutine _cameraPanRoutine;

    private void ApplyBeatCamera(CutsceneBeat beat)
    {
        // Stop any running pan from the previous beat
        if (_cameraPanRoutine != null)
        {
            StopCoroutine(_cameraPanRoutine);
            _cameraPanRoutine = null;
        }

        // Deactivate previous beat's dedicated virtual camera if one was used
        if (_activeBeatVirtualCamera != null)
        {
            _activeBeatVirtualCamera.SetActive(false);
            _activeBeatVirtualCamera = null;
        }

        // Option 1: This beat has its own dedicated Cinemachine Virtual Camera
        if (beat.beatVirtualCamera != null)
        {
            if (cutsceneVirtualCamera != null) cutsceneVirtualCamera.SetActive(false);
            _activeBeatVirtualCamera = beat.beatVirtualCamera;
            _activeBeatVirtualCamera.SetActive(true);
            return;
        }

        // Option 2: Position the shared Cutscene Virtual Camera (and optionally pan to cameraEndPoint)
        if (cutsceneVirtualCamera != null && beat.cameraTargetPoint != null)
        {
            cutsceneVirtualCamera.transform.SetPositionAndRotation(
                beat.cameraTargetPoint.position,
                beat.cameraTargetPoint.rotation);
            cutsceneVirtualCamera.SetActive(true);

            if (beat.cameraEndPoint != null && beat.cameraPanDuration > 0f)
            {
                _cameraPanRoutine = StartCoroutine(PanCameraRoutine(
                    cutsceneVirtualCamera.transform,
                    beat.cameraTargetPoint,
                    beat.cameraEndPoint,
                    beat.cameraPanDuration));
            }
            return;
        }

        // Option 3: No camera target set -> return to normal player camera
        if (cutsceneVirtualCamera != null)
        {
            cutsceneVirtualCamera.SetActive(false);
        }
    }

    private IEnumerator PanCameraRoutine(Transform camTransform, Transform startPoint, Transform endPoint, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && camTransform != null && startPoint != null && endPoint != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            camTransform.SetPositionAndRotation(
                Vector3.Lerp(startPoint.position, endPoint.position, t),
                Quaternion.Slerp(startPoint.rotation, endPoint.rotation, t));
            yield return null;
        }
    }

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
        if (cutsceneVirtualCamera != null) cutsceneVirtualCamera.SetActive(false);

        if (skipButton != null)
        {
            skipButton.onClick.RemoveAllListeners();
            skipButton.onClick.AddListener(RequestSkip);
        }
    }

    private void Start()
    {
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.OnProgressUpdated += CheckQuestCutsceneTrigger;
        }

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

        if (Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.E) ||
            Input.GetMouseButtonDown(0))
        {
            _advanceRequested = true;
        }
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

    private void CheckQuestCutsceneTrigger()
    {
        if (IsPlaying || GameProgressManager.Instance == null) return;

        if (GameProgressManager.Instance.residentQuestStatus == ResidentQuestStatus.Completed &&
            !HasSeenCutscene(CutsceneID.SideQuestMemory))
        {
            PlayCutscene(CutsceneID.SideQuestMemory);
        }
    }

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

        foreach (CutsceneBeat beat in seq.beats)
        {
            if (_skipRequested) break;

            // Activate and move the high-priority Cinemachine Virtual Camera to the beat's shot point
            ApplyBeatCamera(beat);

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

        // Deactivate Cutscene Virtual Camera so CinemachineBrain smoothly returns control to the player's camera
        if (_cameraPanRoutine != null)
        {
            StopCoroutine(_cameraPanRoutine);
            _cameraPanRoutine = null;
        }
        if (_activeBeatVirtualCamera != null)
        {
            _activeBeatVirtualCamera.SetActive(false);
            _activeBeatVirtualCamera = null;
        }
        if (cutsceneVirtualCamera != null) cutsceneVirtualCamera.SetActive(false);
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
        if (playerCameraInputController != null) playerCameraInputController.enabled = !locked;

        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = locked;
    }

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
}