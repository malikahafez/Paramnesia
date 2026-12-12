using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.SceneManagement;
using UnityEngine.Playables;
using TMPro;

public static class StoryCutsceneBootstrap
{
    private const string HubScene = "Level 1 Hub";
    private const string Level2Scene = "Level 2 Base";
    private const string BossArenaScene = "BossArena";
    private const string MainMenuScene = "MainMenuScene";
    private const string LoadingScene = "LoadingScene";

    private const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static Sprite _blackSprite;
    private static Sprite _memorySprite;
    private static Sprite _dawnSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void HandleFirstScene()
    {
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static int _lastHandledScene = -1;

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (scene.handle == _lastHandledScene) return;
        _lastHandledScene = scene.handle;

        if (scene.name == MainMenuScene || scene.name == LoadingScene) return;

        // Find CutsceneManager even if its GameObject is disabled in the scene
        CutsceneManager manager = Object.FindFirstObjectByType<CutsceneManager>(FindObjectsInactive.Include);

        if (manager == null)
        {
            manager = CreateRuntimeManager(scene);
        }

        // Guard against missing prefab / missing component so it logs clearly instead of crashing
        if (manager == null)
        {
            Debug.LogWarning($"[StoryCutsceneBootstrap] No CutsceneManager found or spawned in scene '{scene.name}'.");
            return;
        }

        BindSceneCinemachineCamera(manager);
        AddDefaultBeats(manager);

        if (scene.name == BossArenaScene)
        {
            foreach (RoomController room in Object.FindObjectsByType<RoomController>(FindObjectsSortMode.None))
            {
                room.onRoomCleared.AddListener(OnBossArenaCleared);
            }
        }

        if (scene.name == HubScene)
        {
            Play(CutsceneID.HubAmnesiaIntro);
        }
        else if (scene.name == Level2Scene)
        {
            Play(CutsceneID.Level2GateIntro);
        }
        else if (scene.name == BossArenaScene && (GameProgressManager.Instance == null || !GameProgressManager.Instance.bossDefeated))
        {
            Play(CutsceneID.BossArenaIntro);
        }
    }

    public static void Play(CutsceneID id)
    {
        CutsceneManager manager = CutsceneManager.Instance;
        if (manager == null) return;
        manager.PlayCutscene(id);
        if (manager.IsPlaying) Time.timeScale = 0f;
    }

    private static void OnBossArenaCleared()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress != null && !progress.bossDefeated)
        {
            progress.bossDefeated = true;
            progress.NotifyProgressChanged();
            progress.SaveProgressToDisk();
        }
        Play(CutsceneID.BossVictoryEscape);
    }

    private static void BindSceneCinemachineCamera(CutsceneManager manager)
    {
        FieldInfo camField = typeof(CutsceneManager).GetField("cutsceneVirtualCamera", FieldFlags);
        if (camField == null || camField.GetValue(manager) != null) return;

        GameObject cmCam = GameObject.Find("CM_CutsceneCam");
        if (cmCam != null)
        {
            cmCam.SetActive(false);
            camField.SetValue(manager, cmCam);
        }
    }

    private static Transform FindShot(string objectName)
    {
        GameObject go = GameObject.Find(objectName);
        return go != null ? go.transform : null;
    }

    private static PlayableDirector FindTimeline(string objectName)
    {
        GameObject go = GameObject.Find(objectName);
        return go != null ? go.GetComponent<PlayableDirector>() : null;
    }

    private static void AddDefaultBeats(CutsceneManager manager)
    {
        FieldInfo listField = typeof(CutsceneManager).GetField("cutscenes", FieldFlags);
        if (listField == null) return;

        var list = listField.GetValue(manager) as List<CutsceneSequence>;
        if (list == null)
        {
            list = new List<CutsceneSequence>();
            listField.SetValue(manager, list);
        }

        Sprite black = BlackSprite();
        Sprite memory = Resources.Load<Sprite>("Cutscenes/MemoryFlashback") ?? MemorySprite();
        Sprite dawn = Resources.Load<Sprite>("Cutscenes/VictoryEscape") ?? DawnSprite();
        VideoClip memoryVideo = Resources.Load<VideoClip>("Cutscenes/MemoryFlashbackVideo");
        VideoClip victoryVideo = Resources.Load<VideoClip>("Cutscenes/VictoryEscapeVideo");

        // 1. Resident Side-Quest Memory Flashback
        AddIfMissing(list, CutsceneID.SideQuestMemory, null,
            Beat("", "The ghost's words pull at something buried deep. The fog in your mind begins to lift...", memory, memoryVideo, FindShot("Shot_ResidentCloseUp")),
            Beat("Memory", "A night not long ago. Your friends laughing outside the old estate, daring you to spend one night inside the haunted mansion.", memory),
            Beat("Memory", "You slipped in through the door open just a crack with nothing but a flashlight, promising to come back with proof.", memory),
            Beat("Memory", "Then the doors slammed shut behind you. Cold hands. Whispers that were not your own... and the house swallowed everything you were.", memory),
            Beat("You", "So that's how I got here. A stupid dare... and this place took my memories to keep me inside.", black),
            Beat("You", "Not anymore. I'll find every Key Fragment and walk out of here on my own.", black));

        // 2. Level 1 Hub Amnesia Intro (supports Shot_HubWakeUp + Shot_GrandDoorStart -> Shot_GrandDoorEnd pan + optional Timeline_GrandDoorIntro)
        AddIfMissing(list, CutsceneID.HubAmnesiaIntro, null,
            Beat("", "Darkness. Dust. The slow creak of an old house settling around you.", black),
            Beat("You", "Where... am I? How did I get here? I can't remember anything. Not even my own name.", null, null, FindShot("Shot_HubWakeUp")),
            Beat("", "Ahead stands the Grand Door, sealed by a shattered lock. Its missing key fragments are scattered through the mansion's rooms.", null, null, FindShot("Shot_GrandDoorStart"), FindShot("Shot_GrandDoorEnd"), 4.5f, FindTimeline("Timeline_GrandDoorIntro")),
            Beat("You", "Key Fragments... If I collect them, I can open the Grand Door and get out of this place."));

        // 3. Level 2 Cemetery Gate Intro
        AddIfMissing(list, CutsceneID.Level2GateIntro, null,
            Beat("", "Cold night air. Beyond the mansion, a cemetery stretches into the fog, and the dead do not rest here.", null, null, FindShot("Shot_MainGateStart"), FindShot("Shot_MainGateEnd"), 4.5f, FindTimeline("Timeline_Level2Gate")),
            Beat("You", "The Main Gate is locked too. More Key Fragments... they must be hidden somewhere among these graves."),
            Beat("You", "Every step away from that house, something comes back to me. I have to keep going."));

        // 4. Boss Arena Intro
        AddIfMissing(list, CutsceneID.BossArenaIntro, null,
            Beat("", "The ground shakes. Something huge stirs at the heart of the arena, and the dead gather around it.", null, null, FindShot("Shot_ArenaWideStart"), FindShot("Shot_ArenaWideEnd"), 3.5f, FindTimeline("Timeline_BossIntro")),
            Beat("You", "The way out is on the other side of that thing.", null, null, FindShot("Shot_BossCloseUp")),
            Beat("", "Defeat the Boss and every zombie in the arena to escape."));

        // 5. Boss Victory & Escape -> Opens GameVictoryUI if present, otherwise returns to Main Menu
        bool hasVictoryUI = Object.FindFirstObjectByType<GameVictoryUI>(FindObjectsInactive.Include) != null;
        CutsceneSequence victory = AddIfMissing(list, CutsceneID.BossVictoryEscape, hasVictoryUI ? null : MainMenuScene,
            Beat("", "The beast falls. The last of the dead go still. For the first time, the estate is silent.", null, null, FindShot("Shot_BossExitGate"), null, 3f, FindTimeline("Timeline_BossVictory")),
            Beat("You", "I may not remember everything yet... but I remember enough to leave this place behind.", dawn, victoryVideo),
            Beat("", "The final gate groans open, and you walk out of the cemetery into the first light of dawn.", dawn));

        if (victory != null)
        {
            victory.onCutsceneFinished.AddListener(() =>
            {
                GameVictoryUI victoryScreen = Object.FindFirstObjectByType<GameVictoryUI>(FindObjectsInactive.Include);
                if (victoryScreen != null)
                {
                    victoryScreen.ShowVictoryScreen();
                }
                else
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
            });
        }
    }

    private static CutsceneSequence AddIfMissing(List<CutsceneSequence> list, CutsceneID id, string loadScene, params CutsceneBeat[] beats)
    {
        CutsceneSequence existing = list.Find(c => c.id == id);
        if (existing != null && existing.beats != null && existing.beats.Count > 0) return null;

        if (existing == null)
        {
            existing = new CutsceneSequence { id = id };
            list.Add(existing);
        }

        if (existing.onCutsceneFinished == null) existing.onCutsceneFinished = new UnityEngine.Events.UnityEvent();
        existing.beats = new List<CutsceneBeat>(beats);
        if (!string.IsNullOrEmpty(loadScene)) existing.loadSceneOnComplete = loadScene;
        return existing;
    }

    private static CutsceneBeat Beat(
        string speaker,
        string text,
        Sprite backdrop = null,
        VideoClip video = null,
        Transform camStart = null,
        Transform camEnd = null,
        float panSeconds = 4f,
        PlayableDirector timeline = null)
    {
        return new CutsceneBeat
        {
            speakerName = speaker,
            subtitleText = text,
            cgIllustration = backdrop,
            beatVideoClip = video,
            cameraTargetPoint = camStart,
            cameraEndPoint = camEnd,
            cameraPanDuration = panSeconds,
            beatTimeline = timeline
        };
    }

    private static CutsceneManager CreateRuntimeManager(Scene scene)
    {
        GameObject prefab = Resources.Load<GameObject>("CutsceneManagerPrefab");
        if (prefab == null)
        {
            Debug.LogError("[StoryCutsceneBootstrap] Missing 'Assets/Resources/CutsceneManagerPrefab.prefab'! Place your custom CutsceneManager + UI prefab there.");
            return null;
        }

        GameObject go = Object.Instantiate(prefab);
        go.name = "CutsceneManager (Custom UI)";
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.GetComponentInChildren<CutsceneManager>(true);
    }

    private static void BuildUI(Transform parent, CutsceneManager manager)
    {
        GameObject root = NewCanvas("CutsceneCanvas", parent, 900, withRaycaster: true);

        Image dim = NewImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        Image cg = NewImage("Backdrop", root.transform, Color.white);
        cg.preserveAspect = true;
        Stretch(cg.rectTransform);
        cg.gameObject.SetActive(false);

        var videoGo = new GameObject("VideoBackdrop", typeof(RectTransform), typeof(RawImage));
        videoGo.transform.SetParent(root.transform, false);
        var rawImg = videoGo.GetComponent<RawImage>();
        rawImg.raycastTarget = false;
        Stretch(rawImg.rectTransform);
        videoGo.SetActive(false);

        Image top = NewImage("LetterboxTop", root.transform, Color.black);
        Anchor(top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 130f));

        Image bottom = NewImage("LetterboxBottom", root.transform, Color.black);
        Anchor(bottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 320f));

        var subs = new GameObject("Subtitles", typeof(RectTransform));
        subs.transform.SetParent(root.transform, false);
        Anchor((RectTransform)subs.transform, new Vector2(0.08f, 0f), new Vector2(0.92f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 45f), new Vector2(0f, 250f));

        TextMeshProUGUI speaker = NewText("Speaker", subs.transform, 38f, FontStyles.Bold, new Color(0.92f, 0.78f, 0.50f), TextAlignmentOptions.TopLeft);
        Anchor(speaker.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 52f));

        TextMeshProUGUI line = NewText("Line", subs.transform, 34f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft);
        Anchor(line.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -28f), new Vector2(0f, -56f));

        TextMeshProUGUI prompt = NewText("Continue", root.transform, 24f, FontStyles.Italic, new Color(1f, 1f, 1f, 0.65f), TextAlignmentOptions.BottomRight);
        Anchor(prompt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 20f), new Vector2(460f, 38f));
        prompt.text = "Space / Click to continue";

        var skipGo = new GameObject("Skip", typeof(RectTransform), typeof(Image), typeof(Button));
        skipGo.transform.SetParent(root.transform, false);
        Anchor((RectTransform)skipGo.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-36f, -36f), new Vector2(170f, 56f));
        skipGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.14f);

        TextMeshProUGUI skipLabel = NewText("Label", skipGo.transform, 26f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center);
        Stretch(skipLabel.rectTransform);
        skipLabel.text = "Skip >>";

        GameObject fadeCanvas = NewCanvas("CutsceneFadeCanvas", parent, 950, withRaycaster: false);
        Image fade = NewImage("Fade", fadeCanvas.transform, Color.black);
        Stretch(fade.rectTransform);
        CanvasGroup fadeGroup = fade.gameObject.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeGroup.interactable = false;
        fade.gameObject.SetActive(false);

        Set(manager, "cutsceneCanvasRoot", root);
        Set(manager, "fadeOverlay", fadeGroup);
        Set(manager, "cgDisplayImage", cg);
        Set(manager, "videoDisplayImage", rawImg);
        Set(manager, "speakerText", speaker);
        Set(manager, "subtitleText", line);
        Set(manager, "subtitleContainer", subs);
        Set(manager, "continuePromptText", prompt);
        Set(manager, "skipButton", skipGo.GetComponent<Button>());
    }

    private static void Set(CutsceneManager manager, string fieldName, object value)
    {
        FieldInfo field = typeof(CutsceneManager).GetField(fieldName, FieldFlags);
        if (field != null) field.SetValue(manager, value);
    }

    private static GameObject NewCanvas(string name, Transform parent, int sortingOrder, bool withRaycaster)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        if (withRaycaster) go.AddComponent<GraphicRaycaster>();
        return go;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, Transform parent, float size, FontStyles style, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        tmp.text = "";
        return tmp;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Anchor(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static Sprite BlackSprite()
    {
        if (_blackSprite == null)
        {
            var tex = new Texture2D(4, 4);
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.black;
            tex.SetPixels(pixels);
            tex.Apply();
            _blackSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        }
        return _blackSprite;
    }

    private static Sprite MemorySprite()
    {
        if (_memorySprite == null)
        {
            const int size = 128;
            var tex = new Texture2D(size, size) { wrapMode = TextureWrapMode.Clamp };
            var centre = new Color(0.42f, 0.32f, 0.2f);
            var edge = new Color(0.05f, 0.03f, 0.02f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - size * 0.5f) / (size * 0.5f);
                    float dy = (y - size * 0.5f) / (size * 0.5f);
                    float t = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 1.2f);
                    tex.SetPixel(x, y, Color.Lerp(centre, edge, t * t));
                }
            }
            tex.Apply();
            _memorySprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
        return _memorySprite;
    }

    private static Sprite DawnSprite()
    {
        if (_dawnSprite == null)
        {
            const int size = 128;
            var tex = new Texture2D(size, size) { wrapMode = TextureWrapMode.Clamp };
            var top = new Color(0.18f, 0.24f, 0.34f);
            var horizon = new Color(0.85f, 0.62f, 0.35f);
            for (int y = 0; y < size; y++)
            {
                float t = Mathf.Clamp01((float)y / size);
                Color c = Color.Lerp(horizon, top, t);
                for (int x = 0; x < size; x++) tex.SetPixel(x, y, c);
            }
            tex.Apply();
            _dawnSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }
        return _dawnSprite;
    }
}