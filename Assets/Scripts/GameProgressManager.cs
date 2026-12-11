using System;
using System.Collections.Generic;
using UnityEngine;

public enum DifficultyMode { Easy, Hard }
public enum ResidentQuestStatus { NotStarted, InProgress, Completed }

public class GameProgressManager : MonoBehaviour
{
    public static GameProgressManager Instance { get; private set; }

    [Header("Difficulty")]
    public DifficultyMode currentDifficulty = DifficultyMode.Easy;

    [Header("Story & Level Progress")]
    public int currentLevel = 1; // 1 = Haunted House, 2 = Cemetery
    public bool grandDoorUnlocked = false;
    public bool grandGateUnlocked = false;
    public bool bossDefeated = false;

    [Header("NPC & Quest States")]
    public bool hasMetMerchant = false;
    public ResidentQuestStatus residentQuestStatus = ResidentQuestStatus.NotStarted;

    // Written by PlayerStateBridge when a scene unloads and applied to the new scene's player.
    // -1 / empty means "nothing saved yet": keep the player's own defaults.
    [Header("Player State (carried between scenes at runtime)")]
    public int playerHealth = -1;
    public int equippedWeapon = -1;          // PlayerCharacterController.WeaponType as int
    public bool[] unlockedWeapons = new bool[0];

    // Last two gameplay scenes the player stood in (LoadingScene / menus are never registered).
    // SpawnPoint uses PreviousSceneName to put the player at the door they came through.
    public string CurrentSceneName { get; private set; }
    public string PreviousSceneName { get; private set; }

    // Tracks cleared rooms/plots by ID (e.g. "Room1_Kitchen", "Room2_Bedroom", "Room3_Ballroom")
    private HashSet<string> clearedRooms = new HashSet<string>();

    // Event fired whenever story/quest/room state changes so ObjectiveManager updates immediately
    public event Action OnProgressUpdated;

    private const string SaveKey_HasSave = "Paramnesia_HasSave";
    private const string SaveKey_SceneName = "Paramnesia_SavedScene";
    private const string SaveKey_Level = "Paramnesia_Level";
    private const string SaveKey_GrandDoor = "Paramnesia_GrandDoor";
    private const string SaveKey_GrandGate = "Paramnesia_GrandGate";
    private const string SaveKey_BossDefeated = "Paramnesia_BossDefeated";
    private const string SaveKey_MetMerchant = "Paramnesia_MetMerchant";
    private const string SaveKey_ResidentQuest = "Paramnesia_ResidentQuest";
    private const string SaveKey_ClearedRooms = "Paramnesia_ClearedRooms";
    private const string SaveKey_PlayerHealth = "Paramnesia_PlayerHealth";
    private const string SaveKey_EquippedWeapon = "Paramnesia_EquippedWeapon";
    private const string SaveKey_UnlockedWeapons = "Paramnesia_UnlockedWeapons";

    public bool HasSavedGame =>
        (!string.IsNullOrEmpty(CurrentSceneName)) ||
        (PlayerPrefs.GetInt(SaveKey_HasSave, 0) == 1 && !string.IsNullOrEmpty(PlayerPrefs.GetString(SaveKey_SceneName, "")));

    public string GetSavedSceneOrDefault(string fallbackScene)
    {
        if (!string.IsNullOrEmpty(CurrentSceneName)) return CurrentSceneName;
        string diskScene = PlayerPrefs.GetString(SaveKey_SceneName, "");
        return !string.IsNullOrEmpty(diskScene) ? diskScene : fallbackScene;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad silently fails on child objects (Level 1 Hub nests this under "Managers"),
            // which would drop this manager AND the PlayerInventory on the same object at the next scene load.
            if (transform.parent != null) transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
            LoadProgressFromDisk();
        }
        else if (Instance != this)
        {
            // A second copy on the SAME object (e.g. the prefab's component plus an older scene override)
            // must only remove itself; destroying the GameObject would take the live manager with it.
            if (Instance.gameObject == gameObject) Destroy(this);
            else Destroy(gameObject);
        }
    }

    public void ResetAllProgress()
    {
        currentLevel = 1;
        grandDoorUnlocked = false;
        grandGateUnlocked = false;
        bossDefeated = false;
        hasMetMerchant = false;
        residentQuestStatus = ResidentQuestStatus.NotStarted;
        clearedRooms.Clear();
        ResetPlayerState();

        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.ResetInventory();
        }
        TutorialManager.Instance?.ResetAllTutorials();
        CutsceneManager.ResetAllCutscenes();
        NotifyProgressChanged();
        ClearDiskSave();
        Debug.Log("[GameProgressManager] All story, quest, room, and inventory states reset.");
    }

    public void SetDifficulty(DifficultyMode mode)
    {
        currentDifficulty = mode;
        Debug.Log($"[GameProgressManager] Difficulty set to: {mode}");
    }

    public float GetEnemyDamageMultiplier()
    {
        return currentDifficulty == DifficultyMode.Easy ? 0.6f : 1.0f;
    }

    public bool IsStealthBackstabAllowed()
    {
        return currentDifficulty == DifficultyMode.Easy;
    }

    public void MarkRoomCleared(string roomID)
    {
        if (string.IsNullOrEmpty(roomID)) return;
        if (clearedRooms.Add(roomID))
        {
            Debug.Log($"[GameProgressManager] Room cleared: {roomID}");
            NotifyProgressChanged();
            SaveProgressToDisk();
        }
    }

    public bool IsRoomCleared(string roomID)
    {
        return !string.IsNullOrEmpty(roomID) && clearedRooms.Contains(roomID);
    }

    public void SetResidentQuestStatus(ResidentQuestStatus newStatus)
    {
        residentQuestStatus = newStatus;
        Debug.Log($"[GameProgressManager] Resident Quest status: {newStatus}");
        NotifyProgressChanged();
        SaveProgressToDisk();
    }

    public void SetCurrentLevel(int levelNumber)
    {
        currentLevel = levelNumber;
        NotifyProgressChanged();
        SaveProgressToDisk();
    }

    public void NotifyProgressChanged()
    {
        OnProgressUpdated?.Invoke();
    }

    // ---------------------------------------------------------------------
    // Player state carried between scenes (see Core/PlayerStateBridge.cs)
    // ---------------------------------------------------------------------

    public bool HasSavedPlayerState => playerHealth > 0;

    // Bumped by every reset. A player that loaded during an older run must not save into the new one
    // (e.g. pause menu "New Game": the reset happens before the old scene unloads).
    public int RunId { get; private set; }

    public void SavePlayerState(int health, int maxHealth, int weapon, bool[] weapons)
    {
        // Never carry a dead player into the next scene.
        playerHealth = health > 0 ? Mathf.Min(health, maxHealth) : maxHealth;
        equippedWeapon = weapon;
        unlockedWeapons = weapons != null ? (bool[])weapons.Clone() : new bool[0];
        if (weapons != null && TutorialManager.Instance != null)
        {
            int unlockedCount = 0;
            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i]) unlockedCount++;
            }
            if (unlockedCount >= 2)
            {
                TutorialManager.Instance.TriggerTutorial(TutorialID.WeaponSwitching);
            }
        }
    }

    public static bool[] CreateDefaultUnlockedWeapons()
    {
        return new bool[] { true, false, false };
    }

    public void ResetPlayerState()
    {
        RunId++;
        playerHealth = -1;
        equippedWeapon = 0;
        unlockedWeapons = CreateDefaultUnlockedWeapons();
        CurrentSceneName = null;
        PreviousSceneName = null;
    }

    /// <summary>
    /// Called once per gameplay scene by PlayerStateBridge. Returns the scene the player came from
    /// (null on the first scene of a run). Reloading the same scene keeps the original "came from".
    /// </summary>
    public string RegisterSceneArrival(string sceneName)
    {
        if (!string.IsNullOrEmpty(sceneName) && sceneName != CurrentSceneName)
        {
            PreviousSceneName = CurrentSceneName;
            CurrentSceneName = sceneName;
        }
        SaveProgressToDisk();
        return PreviousSceneName;
    }

    public void SaveProgressToDisk()
    {
        if (string.IsNullOrEmpty(CurrentSceneName)) return;

        PlayerPrefs.SetInt(SaveKey_HasSave, 1);
        PlayerPrefs.SetString(SaveKey_SceneName, CurrentSceneName);
        PlayerPrefs.SetInt(SaveKey_Level, currentLevel);
        PlayerPrefs.SetInt(SaveKey_GrandDoor, grandDoorUnlocked ? 1 : 0);
        PlayerPrefs.SetInt(SaveKey_GrandGate, grandGateUnlocked ? 1 : 0);
        PlayerPrefs.SetInt(SaveKey_BossDefeated, bossDefeated ? 1 : 0);
        PlayerPrefs.SetInt(SaveKey_MetMerchant, hasMetMerchant ? 1 : 0);
        PlayerPrefs.SetInt(SaveKey_ResidentQuest, (int)residentQuestStatus);
        PlayerPrefs.SetString(SaveKey_ClearedRooms, string.Join("|", clearedRooms));

        if (playerHealth > 0) PlayerPrefs.SetInt(SaveKey_PlayerHealth, playerHealth);
        if (equippedWeapon >= 0) PlayerPrefs.SetInt(SaveKey_EquippedWeapon, equippedWeapon);
        if (unlockedWeapons != null && unlockedWeapons.Length == 3)
        {
            PlayerPrefs.SetString(SaveKey_UnlockedWeapons,
                $"{(unlockedWeapons[0] ? 1 : 0)},{(unlockedWeapons[1] ? 1 : 0)},{(unlockedWeapons[2] ? 1 : 0)}");
        }

        // Save collectibles & potions if PlayerInventory is present
        if (PlayerInventory.Instance != null)
        {
            foreach (CollectibleType cType in System.Enum.GetValues(typeof(CollectibleType)))
            {
                PlayerPrefs.SetInt($"Paramnesia_Inv_{cType}", PlayerInventory.Instance.GetCollectibleCount(cType));
            }
        }

        PlayerPrefs.Save();
    }

    public void LoadProgressFromDisk()
    {
        if (PlayerPrefs.GetInt(SaveKey_HasSave, 0) != 1) return;

        CurrentSceneName = PlayerPrefs.GetString(SaveKey_SceneName, null);
        PreviousSceneName = null; // Spawns at default room entry when continuing from Main Menu
        currentLevel = PlayerPrefs.GetInt(SaveKey_Level, 1);
        grandDoorUnlocked = PlayerPrefs.GetInt(SaveKey_GrandDoor, 0) == 1;
        grandGateUnlocked = PlayerPrefs.GetInt(SaveKey_GrandGate, 0) == 1;
        bossDefeated = PlayerPrefs.GetInt(SaveKey_BossDefeated, 0) == 1;
        hasMetMerchant = PlayerPrefs.GetInt(SaveKey_MetMerchant, 0) == 1;
        residentQuestStatus = (ResidentQuestStatus)PlayerPrefs.GetInt(SaveKey_ResidentQuest, 0);

        clearedRooms.Clear();
        string rawRooms = PlayerPrefs.GetString(SaveKey_ClearedRooms, "");
        if (!string.IsNullOrEmpty(rawRooms))
        {
            foreach (string id in rawRooms.Split('|'))
            {
                if (!string.IsNullOrEmpty(id)) clearedRooms.Add(id);
            }
        }

        playerHealth = PlayerPrefs.GetInt(SaveKey_PlayerHealth, -1);
        equippedWeapon = PlayerPrefs.GetInt(SaveKey_EquippedWeapon, -1);

        string rawWeapons = PlayerPrefs.GetString(SaveKey_UnlockedWeapons, "");
        if (!string.IsNullOrEmpty(rawWeapons))
        {
            string[] parts = rawWeapons.Split(',');
            if (parts.Length == 3)
            {
                unlockedWeapons = new bool[] { parts[0] == "1", parts[1] == "1", parts[2] == "1" };
            }
        }
    }

    public void RestoreSavedInventoryIfNeeded()
    {
        if (PlayerPrefs.GetInt(SaveKey_HasSave, 0) != 1 || PlayerInventory.Instance == null) return;

        // PlayerInventory.Instance.ResetInventory();
        foreach (CollectibleType cType in System.Enum.GetValues(typeof(CollectibleType)))
        {
            int savedCount = PlayerPrefs.GetInt($"Paramnesia_Inv_{cType}", 0);
            if (savedCount > 0)
            {
                PlayerInventory.Instance.AddCollectible(cType, savedCount);
            }
        }
    }

    private void ClearDiskSave()
    {
        PlayerPrefs.DeleteKey(SaveKey_HasSave);
        PlayerPrefs.DeleteKey(SaveKey_SceneName);
        PlayerPrefs.DeleteKey(SaveKey_Level);
        PlayerPrefs.DeleteKey(SaveKey_GrandDoor);
        PlayerPrefs.DeleteKey(SaveKey_GrandGate);
        PlayerPrefs.DeleteKey(SaveKey_BossDefeated);
        PlayerPrefs.DeleteKey(SaveKey_MetMerchant);
        PlayerPrefs.DeleteKey(SaveKey_ResidentQuest);
        PlayerPrefs.DeleteKey(SaveKey_ClearedRooms);
        PlayerPrefs.DeleteKey(SaveKey_PlayerHealth);
        PlayerPrefs.DeleteKey(SaveKey_EquippedWeapon);
        PlayerPrefs.DeleteKey(SaveKey_UnlockedWeapons);

        foreach (CollectibleType cType in System.Enum.GetValues(typeof(CollectibleType)))
        {
            PlayerPrefs.DeleteKey($"Paramnesia_Inv_{cType}");
        }

        PlayerPrefs.Save();
    }
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Debug/Clear Saved Game Progress")]
    private static void EditorClearSavedProgress()
    {
        if (Instance != null)
        {
            Instance.ResetAllProgress();
        }
        else
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
        }

        if (TutorialManager.Instance != null)
        {
            TutorialManager.Instance.ResetAllTutorials();
        }

        Debug.Log("[Debug] Cleared all saved game progress, tutorials, and cutscenes.");
    }
#endif
}