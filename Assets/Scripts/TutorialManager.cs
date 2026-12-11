using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public enum TutorialID
{
    CombatBasics,        // 1a. WASD/Arrows, Space jump, Shift sprint, C crouch, LMB attack + Easy Mode RMB parry & C+LMB stealth kill
    RoomClearAndKeys,    // 1b & 6. Defeat all enemies + collect key fragment + press E to open exit doors
    CollectiblesAndShop, // 2a. Monster drops (Bones/Slime/Hearts) & Merchant Shop (E to interact)
    InventoryViewer,     // 2b. Press [I] to inspect collected items & lore
    PotionsUsage,        // 3. Cycle potions with [Tab] and drink with [R]
    WeaponSwitching,     // 4. Switch unlocked weapons with [1/2/3] or [Mouse Scroll Wheel]
    EnemyMeleeDining,    // 5a. Dining Room: Melee enemies (RMB parry in Easy Mode / spacing & sprint in Hard Mode)
    EnemyToxicBedroom,   // 5b. Bedroom: Toxic enemies (avoid poison clouds, use Space/Shift to reposition)
    EnemyBruteBallroom   // 5c. Ballroom: Heavy Brutes (bait heavy slams, sprint around behind them)
}

[Serializable]
public class TutorialEntry
{
    public TutorialID id;
    public string title;
    [TextArea(2, 5)]
    public string bodyText;
    public Sprite icon;
    public float autoHideSeconds = 9f;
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

    // Set true by your CutsceneManager while a story cutscene is playing
    public static bool IsCutscenePlaying = false;

    private readonly HashSet<TutorialID> _shownTutorials = new HashSet<TutorialID>();
    private readonly Queue<TutorialEntry> _pendingQueue = new Queue<TutorialEntry>();
    private TutorialEntry _activeEntry;
    private float _hideTimer;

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

            LoadShownTutorials();
        }
        else if (Instance != this)
        {
            if (Instance.gameObject == gameObject) Destroy(this);
            else Destroy(gameObject);
            return;
        }

        if (dismissButton != null)
        {
            dismissButton.onClick.RemoveAllListeners();
            dismissButton.onClick.AddListener(HideCurrentTutorial);
        }

        if (bannerPanel != null) bannerPanel.SetActive(false);
    }

    private void Update()
    {
        if (IsCutscenePlaying)
        {
            if (bannerPanel != null && bannerPanel.activeSelf) bannerPanel.SetActive(false);
            return;
        }

        if (_activeEntry == null && _pendingQueue.Count > 0)
        {
            DisplayEntry(_pendingQueue.Dequeue());
        }

        if (_activeEntry != null && Time.timeScale > 0f)
        {
            _hideTimer -= Time.deltaTime;
            if (_hideTimer <= 0f)
            {
                HideCurrentTutorial();
            }
        }
    }

    public void TriggerTutorial(TutorialID id)
    {
        if (_shownTutorials.Contains(id)) return;

        TutorialEntry entry = tutorials.Find(t => t.id == id);
        if (entry == null)
        {
            Debug.LogWarning($"[TutorialManager] Missing TutorialEntry for: {id}");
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
            DisplayEntry(entry);
        }
    }

    private void DisplayEntry(TutorialEntry entry)
    {
        _activeEntry = entry;
        _hideTimer = Mathf.Max(3f, entry.autoHideSeconds);

        if (bannerPanel != null) bannerPanel.SetActive(true);
        if (titleText != null) titleText.text = entry.title;
        if (bodyText != null) bodyText.text = entry.bodyText;

        if (iconImage != null)
        {
            iconImage.sprite = entry.icon;
            iconImage.gameObject.SetActive(entry.icon != null);
        }

        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.6f);
    }

    public void HideCurrentTutorial()
    {
        _activeEntry = null;
        if (bannerPanel != null) bannerPanel.SetActive(false);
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
                id = TutorialID.CombatBasics,
                title = "Movement & Combat",
                bodyText = "Move with [WASD / Arrows], Jump with [Space], Sprint with [Shift], Crouch with [C], and Attack with [LMB].\n(Easy Mode: Hold/Tap [RMB] to Block & Parry, or sneak behind enemies and press [C + LMB] for a Stealth Kill.)",
                autoHideSeconds = 11f
            },
            new TutorialEntry
            {
                id = TutorialID.RoomClearAndKeys,
                title = "Sealed Rooms & Key Fragments",
                bodyText = "Exit doors remain sealed until you defeat ALL enemies in the room and collect its Key Fragment. Press [E] to interact and open unlocked doors.",
                autoHideSeconds = 10f
            },
            new TutorialEntry
            {
                id = TutorialID.CollectiblesAndShop,
                title = "Monster Drops & Merchant Shop",
                bodyText = "Defeated enemies drop Bones, Slime, and Hearts. Press [E] near the Merchant to trade monster drops for powerful potions.",
                autoHideSeconds = 9f
            },
            new TutorialEntry
            {
                id = TutorialID.InventoryViewer,
                title = "Inventory & Item Lore",
                bodyText = "Press [I] at any time to open your Inventory and inspect the items and lore you have collected.",
                autoHideSeconds = 8f
            },
            new TutorialEntry
            {
                id = TutorialID.PotionsUsage,
                title = "Using Potions",
                bodyText = "Press [Tab] to switch between your carried potions, and press [R] to drink the selected potion for healing or temporary combat buffs.",
                autoHideSeconds = 9f
            },
            new TutorialEntry
            {
                id = TutorialID.WeaponSwitching,
                title = "Weapon Switching",
                bodyText = "New weapon unlocked! Press [1], [2], [3] or roll the [Mouse Scroll Wheel] to switch weapons mid-combat.",
                autoHideSeconds = 9f
            },
            new TutorialEntry
            {
                id = TutorialID.EnemyMeleeDining,
                title = "Dining Room: Melee Stalkers",
                bodyText = "Fast close-range fighters. Watch for their [!] STRIKING warning—use [Shift] to back out of range, or parry with [RMB] (Easy Mode) to stagger them.",
                autoHideSeconds = 9f
            },
            new TutorialEntry
            {
                id = TutorialID.EnemyToxicBedroom,
                title = "Bedroom: Toxic Enemies",
                bodyText = "Toxic enemies release hazardous attacks. Sprint with [Shift] or jump with [Space] to clear poison zones between [LMB] strikes.",
                autoHideSeconds = 9f
            },
            new TutorialEntry
            {
                id = TutorialID.EnemyBruteBallroom,
                title = "Ballroom: Heavy Brutes",
                bodyText = "Brutes have high health and heavy slams. Bait their wind-up, sprint around their flank with [Shift], and punish them with [LMB].",
                autoHideSeconds = 9f
            }
        };
    }
}