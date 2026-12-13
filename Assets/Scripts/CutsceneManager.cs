using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.Playables;
using UnityEngine.Video;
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
    [Tooltip("Optional: Dedicated Cinemachine Virtual Camera for this shot.")]
    public GameObject beatVirtualCamera;

    [Tooltip("Start position & rotation for the shared Cutscene Virtual Camera.")]
    public Transform cameraTargetPoint;

    [Tooltip("Optional: End position & rotation for a slow cinematic pan/dolly during this beat.")]
    public Transform cameraEndPoint;

    [Tooltip("Duration in seconds for the camera pan from cameraTargetPoint to cameraEndPoint.")]
    public float cameraPanDuration = 4f;

    [Header("Rich Visuals: Timeline, Video, or Illustrated CG")]
    [Tooltip("Optional: Unity Timeline PlayableDirector to play during this beat (e.g. door opening, ghost appearing, boss roar).")]
    public PlayableDirector beatTimeline;

    [Tooltip("Optional: VideoClip (MP4/WebM) to play full-screen during this beat (e.g. animated memory flashback or intro).")]
    public VideoClip beatVideoClip;

    [Tooltip("Optional: Full-screen illustration / memory CG sprite (used if no VideoClip is assigned).")]
    public Sprite cgIllustration;

    [Header("Dialogue & Audio")]
    public string speakerName;

    [TextArea(2, 5)]
    public string subtitleText;

    [Tooltip("Optional voiceover or stinger clip played on this beat.")]
    public AudioClip beatAudioClip;

    [Tooltip("Minimum auto-advance duration if player doesn't press Space/Click (0 = wait for input or video/timeline end).")]
    public float autoAdvanceSeconds = 0f;
}

[Serializable]
public class CutsceneSequence
{
    public CutsceneID id;
    public List<CutsceneBeat> beats = new List<CutsceneBeat>();

    [Tooltip("Optional scene to load immediately after this cutscene ends (leave empty if showing GameVictoryUI).")]
    public string loadSceneOnComplete;

    public UnityEvent onCutsceneFinished;
}

public class CutsceneManager : MonoBehaviour
{
    public static CutsceneManager Instance { get; private set; }

    [Header("Cutscene Definitions (Scene-Specific)")]
    [SerializeField] private List<CutsceneSequence> cutscenes = new List<CutsceneSequence>();

    [Header("Letterbox & Dialogue Overlay UI")]
    [SerializeField] private GameObject gameHudRoot;
    [SerializeField] private GameObject cutsceneCanvasRoot;
    [SerializeField] private GameObject subtitleContainer;
    [SerializeField] private CanvasGroup fadeOverlay;
    [SerializeField] private Image cgDisplayImage;
    [SerializeField] private RawImage videoDisplayImage;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private TextMeshProUGUI speakerText;
    [SerializeField] private TextMeshProUGUI subtitleText;
    [SerializeField] private TextMeshProUGUI continuePromptText;
    [SerializeField] private Button skipButton;

    [Header("Player & Cinemachine References")]
    [SerializeField] private MonoBehaviour playerMovementController;
    [SerializeField] private MonoBehaviour playerCameraInputController;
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
    private PlayableDirector _activeTimeline;
    private Coroutine _cameraPanRoutine;
    private RenderTexture _videoRenderTexture;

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
        if (videoDisplayImage != null) videoDisplayImage.gameObject.SetActive(false);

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

        if (_videoRenderTexture != null)
        {
            _videoRenderTexture.Release();
            Destroy(_videoRenderTexture);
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
            Debug.LogWarning($"[CutsceneManager] No beats configured for cutscene: {id}");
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
        if (gameHudRoot != null) gameHudRoot.SetActive(false);
        if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(true);
        SetPlayerControlLocked(true);

        if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(true);
        if (cgDisplayImage != null) cgDisplayImage.gameObject.SetActive(false);
        if (videoDisplayImage != null) videoDisplayImage.gameObject.SetActive(false);

        yield return FadeScreen(0f, 1f, fadeDuration * 0.6f);

        foreach (CutsceneBeat beat in seq.beats)
        {
            if (_skipRequested) break;

            // 1. Camera framing (Cinemachine Virtual Camera or shot pan)
            ApplyBeatCamera(beat);

            // 2. Unity Timeline (runs in UnscaledGameTime so CutsceneTimeFreeze doesn't stall animations)
            StopActiveTimeline();
            if (beat.beatTimeline != null)
            {
                _activeTimeline = beat.beatTimeline;
                _activeTimeline.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
                _activeTimeline.time = 0;
                _activeTimeline.Play();
            }

            // 3. Video Clip OR Illustrated CG Backdrop
            StopActiveVideo();
            if (beat.beatVideoClip != null)
            {
                if (cgDisplayImage != null) cgDisplayImage.gameObject.SetActive(false);
                yield return PrepareAndPlayVideo(beat.beatVideoClip);
            }
            else if (cgDisplayImage != null)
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

            // 4. Subtitles & Beat Audio
            bool showSubs = AreSubtitlesEnabled();
            if (speakerText != null)
            {
                speakerText.text = beat.speakerName;
                speakerText.gameObject.SetActive(showSubs && !string.IsNullOrEmpty(beat.speakerName));
            }
            if (subtitleContainer != null) subtitleContainer.SetActive(showSubs);

            if (beat.beatAudioClip != null && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlaySFX(beat.beatAudioClip, 0.9f);
            }

            yield return FadeScreen(1f, 0f, fadeDuration * 0.6f);

            // 5. Typewriter text
            _advanceRequested = false;
            if (continuePromptText != null) continuePromptText.gameObject.SetActive(false);

            if (showSubs)
            {
                if (subtitleText != null) subtitleText.gameObject.SetActive(true);
                yield return TypeText(beat.subtitleText);
            }
            else if (subtitleText != null)
            {
                subtitleText.gameObject.SetActive(false);
            }

            if (continuePromptText != null) continuePromptText.gameObject.SetActive(true);

            // 6. Wait for Space/Click, or auto-advance if configured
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

        // Cleanup cameras, timelines, videos, and UI
        StopActiveTimeline();
        StopActiveVideo();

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

        bool goingToVictoryUI = (seq.id == CutsceneID.BossVictoryEscape);

        if (goingToVictoryUI)
        {
            // Open the Victory UI while the screen is still black so the arena never flashes
            seq.onCutsceneFinished?.Invoke();

            if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(false);
            yield return FadeScreen(1f, 0f, fadeDuration * 0.6f);

            // Keep gameplay HUD hidden and cursor unlocked for the Victory screen
            IsPlaying = false;
            TutorialManager.IsCutscenePlaying = false;
            EnemyCombatTarget.HideAllHealthBars = false;
            _activeRoutine = null;
        }
        else
        {
            if (cutsceneCanvasRoot != null) cutsceneCanvasRoot.SetActive(false);
            yield return FadeScreen(1f, 0f, fadeDuration * 0.6f);

            SetPlayerControlLocked(false);
            Time.timeScale = 1f;
            IsPlaying = false;
            TutorialManager.IsCutscenePlaying = false;
            EnemyCombatTarget.HideAllHealthBars = false;
            _activeRoutine = null;

            if (gameHudRoot != null) gameHudRoot.SetActive(true);
            seq.onCutsceneFinished?.Invoke();
        }

        if (!string.IsNullOrEmpty(seq.loadSceneOnComplete))
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(seq.loadSceneOnComplete);
        }
    }

    private void ApplyBeatCamera(CutsceneBeat beat)
    {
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

        if (beat.beatVirtualCamera != null)
        {
            if (cutsceneVirtualCamera != null) cutsceneVirtualCamera.SetActive(false);
            _activeBeatVirtualCamera = beat.beatVirtualCamera;
            _activeBeatVirtualCamera.SetActive(true);
            return;
        }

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

    private void StopActiveTimeline()
    {
        if (_activeTimeline != null)
        {
            _activeTimeline.Stop();
            _activeTimeline = null;
        }
    }

    private IEnumerator PrepareAndPlayVideo(VideoClip clip)
    {
        if (videoPlayer == null)
        {
            videoPlayer = gameObject.AddComponent<VideoPlayer>();
        }

        if (_videoRenderTexture == null || _videoRenderTexture.width != (int)clip.width)
        {
            if (_videoRenderTexture != null) _videoRenderTexture.Release();
            _videoRenderTexture = new RenderTexture(Mathf.Max(256, (int)clip.width), Mathf.Max(256, (int)clip.height), 0);
        }

        videoPlayer.playOnAwake = false;
        videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        videoPlayer.targetTexture = _videoRenderTexture;
        videoPlayer.clip = clip;
        videoPlayer.isLooping = true;
        videoPlayer.Prepare();

        while (!videoPlayer.isPrepared && !_skipRequested)
        {
            yield return null;
        }

        if (videoDisplayImage != null)
        {
            videoDisplayImage.texture = _videoRenderTexture;
            videoDisplayImage.gameObject.SetActive(true);
        }

        videoPlayer.Play();
    }

    private void StopActiveVideo()
    {
        if (videoPlayer != null && videoPlayer.isPlaying)
        {
            videoPlayer.Stop();
        }
        if (videoDisplayImage != null)
        {
            videoDisplayImage.gameObject.SetActive(false);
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
    [ContextMenu("Populate Default Story Beats (Edit Mode)")]
    public void PopulateDefaultBeatsInInspector()
    {
        if (cutscenes == null) cutscenes = new List<CutsceneSequence>();

        AddBeatIfMissing(CutsceneID.HubAmnesiaIntro, null,
            new CutsceneBeat { speakerName = "", subtitleText = "Darkness. Dust. The slow creak of an old house settling around you." },
            new CutsceneBeat { speakerName = "You", subtitleText = "Where... am I? How did I get here? I can't remember anything. Not even my own name." },
            new CutsceneBeat { speakerName = "", subtitleText = "Ahead stands the Grand Door, sealed by a shattered lock. Its missing pieces are scattered through the mansion's rooms." },
            new CutsceneBeat { speakerName = "You", subtitleText = "Key Fragments... If I collect them, I can open the Grand Door and get out of this place." }
        );

        AddBeatIfMissing(CutsceneID.Level2GateIntro, null,
            new CutsceneBeat { speakerName = "", subtitleText = "Cold night air. Beyond the mansion, a cemetery stretches into the fog, and the dead do not rest here." },
            new CutsceneBeat { speakerName = "You", subtitleText = "The Main Gate is locked too. More Key Fragments... they must be hidden somewhere among these graves." },
            new CutsceneBeat { speakerName = "You", subtitleText = "Every step away from that house, something comes back to me. I have to keep going." }
        );

        AddBeatIfMissing(CutsceneID.BossArenaIntro, null,
            new CutsceneBeat { speakerName = "", subtitleText = "The ground shakes. Something huge stirs at the heart of the arena, and the dead gather around it." },
            new CutsceneBeat { speakerName = "You", subtitleText = "The way out is on the other side of that thing." },
            new CutsceneBeat { speakerName = "", subtitleText = "Defeat the Boss and every zombie in the arena to escape." }
        );

        AddBeatIfMissing(CutsceneID.BossVictoryEscape, null,
            new CutsceneBeat { speakerName = "", subtitleText = "The beast falls. The last of the dead go still. For the first time, the estate is silent." },
            new CutsceneBeat { speakerName = "You", subtitleText = "I may not remember everything yet... but I remember enough to leave this place behind." },
            new CutsceneBeat { speakerName = "", subtitleText = "The final gate groans open, and you walk out of the cemetery into the first light of dawn." }
        );

        AddBeatIfMissing(CutsceneID.SideQuestMemory, null,
            new CutsceneBeat { speakerName = "", subtitleText = "The ghost's words pull at something buried deep. The fog in your mind begins to lift..." },
            new CutsceneBeat { speakerName = "Memory", subtitleText = "A night not long ago. Your friends laughing outside the old estate, daring you to spend one night inside the haunted mansion." },
            new CutsceneBeat { speakerName = "Memory", subtitleText = "You slipped in through the door open just a crack with nothing but a flashlight, promising to come back with proof." },
            new CutsceneBeat { speakerName = "Memory", subtitleText = "Then the doors slammed shut behind you. Cold hands. Whispers that were not your own... and the house swallowed everything you were." },
            new CutsceneBeat { speakerName = "You", subtitleText = "So that's how I got here. A stupid dare... and this place took my memories to keep me inside." },
            new CutsceneBeat { speakerName = "You", subtitleText = "Not anymore. I'll find every Key Fragment and walk out of here on my own." }
        );

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    private void AddBeatIfMissing(CutsceneID id, string loadScene, params CutsceneBeat[] defaultBeats)
    {
        CutsceneSequence seq = cutscenes.Find(c => c.id == id);
        if (seq != null && seq.beats != null && seq.beats.Count > 0) return;
        if (seq == null)
        {
            seq = new CutsceneSequence { id = id };
            cutscenes.Add(seq);
        }
        seq.beats = new List<CutsceneBeat>(defaultBeats);
        if (!string.IsNullOrEmpty(loadScene)) seq.loadSceneOnComplete = loadScene;
    }
    [ContextMenu("Test Boss Victory Escape (Play Mode)")]
    public void DebugPlayBossVictoryEscape()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[CutsceneManager] Enter Play Mode first to test the cutscene.");
            return;
        }
        PlayCutscene(CutsceneID.BossVictoryEscape, ignoreAlreadySeen: true);
    }
#if UNITY_EDITOR
    [ContextMenu("Test Side Quest Memory (Play Mode)")]
    public void DebugPlaySideQuestMemory()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[CutsceneManager] Enter Play Mode first to test the cutscene.");
            return;
        }
        PlayCutscene(CutsceneID.SideQuestMemory, ignoreAlreadySeen: true);
    }
#endif
}