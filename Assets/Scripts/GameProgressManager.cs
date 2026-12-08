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

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad silently fails on child objects (Level 1 Hub nests this under "Managers"),
            // which would drop this manager AND the PlayerInventory on the same object at the next scene load.
            if (transform.parent != null) transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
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

        NotifyProgressChanged();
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
    }

    public void SetCurrentLevel(int levelNumber)
    {
        currentLevel = levelNumber;
        NotifyProgressChanged();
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
    }

    public void ResetPlayerState()
    {
        RunId++;
        playerHealth = -1;
        equippedWeapon = -1;
        unlockedWeapons = new bool[0];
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
        return PreviousSceneName;
    }
}