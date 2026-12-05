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

    // Tracks cleared rooms/plots by ID (e.g. "Room1_Kitchen", "Room2_Bedroom", "Room3_Ballroom")
    private HashSet<string> clearedRooms = new HashSet<string>();

    // Event fired whenever story/quest/room state changes so ObjectiveManager updates immediately
    public event Action OnProgressUpdated;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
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
}