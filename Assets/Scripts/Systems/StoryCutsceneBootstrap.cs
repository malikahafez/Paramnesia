using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

/// <summary>
/// Makes the story cutscenes work in every gameplay scene without hand-wiring each one:
///  - if a scene has no CutsceneManager, one is created with a simple letterbox/subtitle UI;
///  - any cutscene with no beats in the Inspector gets the default story beats below;
///  - plays the scene-arrival cutscenes (Hub intro, Level 2 intro, Boss Arena intro);
///  - hooks the Boss Arena's RoomController.onRoomCleared to the victory/escape cutscene;
///  - freezes the game (Time.timeScale = 0) while a cutscene plays, like the tutorial banners do.
/// A CutsceneManager already placed in a scene keeps its own UI and Inspector beats.
/// </summary>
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Pressing Play inside a scene in the Editor does not always raise sceneLoaded for it.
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

        CutsceneManager manager = null;
        foreach (CutsceneManager m in Object.FindObjectsByType<CutsceneManager>(FindObjectsSortMode.None))
        {
            if (m.gameObject.scene == scene) { manager = m; break; }
        }
        if (manager == null)
        {
            manager = CreateRuntimeManager(scene);
        }

        if (manager.GetComponent<CutsceneTimeFreeze>() == null)
        {
            manager.gameObject.AddComponent<CutsceneTimeFreeze>();
        }

        AddDefaultBeats(manager);

        if (scene.name == BossArenaScene)
        {
            foreach (RoomController room in Object.FindObjectsByType<RoomController>(FindObjectsSortMode.None))
            {
                room.onRoomCleared.AddListener(OnBossArenaCleared);
            }
        }

        // Scene-arrival cutscenes (each plays once per playthrough; New Game resets them).
        if (scene.name == HubScene)
        {
            Play(CutsceneID.HubAmnesiaIntro);
        }
        else if (scene.name == Level2Scene)
        {
            Play(CutsceneID.Level2GateIntro);
        }
        else if (scene.name == BossArenaScene &&
                 (GameProgressManager.Instance == null || !GameProgressManager.Instance.bossDefeated))
        {
            Play(CutsceneID.BossArenaIntro);
        }
    }

    /// <summary>Plays a story cutscene (once per playthrough) and freezes gameplay right away.</summary>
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

    // ---------------------------------------------------------------------
    // Default story beats (from the GDD: amnesia, Key Fragments, the Resident's
    // backstory reveal "you just showed up to this haunted house... probably a dare")
    // ---------------------------------------------------------------------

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
        Sprite memory = MemorySprite();

        // Highest priority: the side quest memory flashback (main exposition).
        AddIfMissing(list, CutsceneID.SideQuestMemory, null,
            Beat("", "The ghost's words pull at something buried deep. The fog in your mind begins to lift...", memory),
            Beat("Memory", "A night not long ago. Your friends laughing outside the old estate, daring you to spend one night inside the haunted mansion.", memory),
            Beat("Memory", "You slipped in through a broken window with nothing but a flashlight, promising to come back with proof.", memory),
            Beat("Memory", "Then the doors slammed shut behind you. Cold hands. Whispers that were not your own... and the house swallowed everything you were.", memory),
            // Backdrop on every line: the game freezes while the Resident camera is still blending back.
            Beat("You", "So that's how I got here. A stupid dare... and this place took my memories to keep me inside.", black),
            Beat("You", "Not anymore. I'll find every Key Fragment and walk out of here on my own.", black));

        AddIfMissing(list, CutsceneID.HubAmnesiaIntro, null,
            Beat("", "Darkness. Dust. The slow creak of an old house settling around you.", black),
            Beat("You", "Where... am I? How did I get here? I can't remember anything. Not even my own name."),
            Beat("", "Ahead stands the Grand Door, sealed by a shattered lock. Its missing pieces are scattered through the mansion's rooms."),
            Beat("You", "Key Fragments... If I collect them, I can open the Grand Door and get out of this place."));

        AddIfMissing(list, CutsceneID.Level2GateIntro, null,
            Beat("", "Cold night air. Beyond the mansion, a cemetery stretches into the fog, and the dead do not rest here."),
            Beat("You", "The Main Gate is locked too. More Key Fragments... they must be hidden somewhere among these graves."),
            Beat("You", "Every step away from that house, something comes back to me. I have to keep going."));

        AddIfMissing(list, CutsceneID.BossArenaIntro, null,
            Beat("", "The ground shakes. Something huge stirs at the heart of the arena, and the dead gather around it."),
            Beat("You", "The way out is on the other side of that thing."),
            Beat("", "Defeat the Boss and every zombie in the arena to escape."));

        CutsceneSequence victory = AddIfMissing(list, CutsceneID.BossVictoryEscape, MainMenuScene,
            Beat("", "The beast falls. The last of the dead go still. For the first time, the estate is silent."),
            Beat("You", "I may not remember everything yet... but I remember enough to leave this place behind."),
            Beat("", "The final gate groans open, and you walk out of the cemetery into the first light of dawn.", black),
            Beat("", "THE END\nThank you for playing Paramnesia.", black));
        if (victory != null)
        {
            // Loads the main menu afterwards: give the mouse back.
            victory.onCutsceneFinished.AddListener(() =>
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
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

    private static CutsceneBeat Beat(string speaker, string text, Sprite backdrop = null)
    {
        return new CutsceneBeat { speakerName = speaker, subtitleText = text, cgIllustration = backdrop };
    }

    // ---------------------------------------------------------------------
    // Runtime manager + simple letterbox UI
    // ---------------------------------------------------------------------

    private static CutsceneManager CreateRuntimeManager(Scene scene)
    {
        var go = new GameObject("CutsceneManager (Runtime)");
        go.SetActive(false); // assign UI before Awake runs
        SceneManager.MoveGameObjectToScene(go, scene);
        var manager = go.AddComponent<CutsceneManager>();
        BuildUI(go.transform, manager);
        go.SetActive(true);
        return manager;
    }

    private static void BuildUI(Transform parent, CutsceneManager manager)
    {
        // Main overlay (hidden by the manager while no cutscene plays)
        GameObject root = NewCanvas("CutsceneCanvas", parent, 900, withRaycaster: true);

        Image dim = NewImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.55f));
        Stretch(dim.rectTransform);

        Image cg = NewImage("Backdrop", root.transform, Color.white);
        Stretch(cg.rectTransform);
        cg.gameObject.SetActive(false);

        Image top = NewImage("LetterboxTop", root.transform, Color.black);
        Anchor(top.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 110f));

        Image bottom = NewImage("LetterboxBottom", root.transform, Color.black);
        Anchor(bottom.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 250f));

        var subs = new GameObject("Subtitles", typeof(RectTransform));
        subs.transform.SetParent(root.transform, false);
        Anchor((RectTransform)subs.transform, new Vector2(0.12f, 0f), new Vector2(0.88f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(0f, 210f));

        TextMeshProUGUI speaker = NewText("Speaker", subs.transform, 34f, FontStyles.Bold, new Color(0.9f, 0.78f, 0.52f), TextAlignmentOptions.TopLeft);
        Anchor(speaker.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 46f));

        TextMeshProUGUI line = NewText("Line", subs.transform, 32f, FontStyles.Normal, Color.white, TextAlignmentOptions.TopLeft);
        Anchor(line.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -25f), new Vector2(0f, -50f));

        TextMeshProUGUI prompt = NewText("Continue", root.transform, 22f, FontStyles.Italic, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.BottomRight);
        Anchor(prompt.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-50f, 18f), new Vector2(500f, 34f));
        prompt.text = "Space / Click to continue";

        var skipGo = new GameObject("Skip", typeof(RectTransform), typeof(Image), typeof(Button));
        skipGo.transform.SetParent(root.transform, false);
        Anchor((RectTransform)skipGo.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(150f, 50f));
        skipGo.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.12f);
        TextMeshProUGUI skipLabel = NewText("Label", skipGo.transform, 24f, FontStyles.Normal, Color.white, TextAlignmentOptions.Center);
        Stretch(skipLabel.rectTransform);
        skipLabel.text = "Skip >>";

        // Fade lives on its own canvas so it can still fade back in after the overlay is hidden.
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
        else Debug.LogWarning($"[StoryCutsceneBootstrap] CutsceneManager has no field '{fieldName}'.");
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
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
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

    // Sepia vignette used behind the memory flashback lines.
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
}
