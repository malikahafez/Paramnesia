using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    public const string InventorySaveKey = "Paramnesia_SavedInventory";

    private Dictionary<CollectibleType, int> collectibleCounts = new Dictionary<CollectibleType, int>();

    public delegate void OnCollectibleChanged(CollectibleType type, int newAmount);
    public event OnCollectibleChanged OnCollectibleChangedEvent;
    public event Action<CollectibleType> OnPotionUsedEvent;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            if (transform.parent != null) transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);

            // Restore saved inventory on startup (or initialize all keys to 0 if none)
            LoadFromDisk();
        }
        else if (Instance != this)
        {
            if (Instance.gameObject == gameObject) Destroy(this);
            else Destroy(gameObject);
        }
    }

    private void ClearInMemoryOnly()
    {
        collectibleCounts.Clear();
        foreach (CollectibleType type in Enum.GetValues(typeof(CollectibleType)))
        {
            collectibleCounts[type] = 0;
            OnCollectibleChangedEvent?.Invoke(type, 0);
        }
    }

    /// <summary>
    /// Resets all counts to 0 and saves empty state to disk (used by New Game / ResetAllProgress).
    /// </summary>
    public void ResetInventory()
    {
        ClearInMemoryOnly();
        PlayerPrefs.DeleteKey(InventorySaveKey);
        PlayerPrefs.Save();
        Debug.Log("[PlayerInventory] Inventory has been reset.");
    }

    public void SaveToDisk()
    {
        List<string> entries = new List<string>();
        foreach (var kvp in collectibleCounts)
        {
            if (kvp.Value > 0)
            {
                entries.Add($"{kvp.Key}:{kvp.Value}");
            }
        }

        string serialized = string.Join("|", entries);
        PlayerPrefs.SetString(InventorySaveKey, serialized);
        PlayerPrefs.Save();
    }

    public void LoadFromDisk()
    {
        // Clear RAM only—do NOT delete or overwrite PlayerPrefs before reading it!
        ClearInMemoryOnly();

        string raw = PlayerPrefs.GetString(InventorySaveKey, "");
        if (string.IsNullOrEmpty(raw)) return;

        foreach (string token in raw.Split('|'))
        {
            string[] parts = token.Split(':');
            if (parts.Length == 2 &&
                Enum.TryParse(parts[0], out CollectibleType parsedType) &&
                int.TryParse(parts[1], out int count) &&
                count > 0)
            {
                collectibleCounts[parsedType] = count;
                OnCollectibleChangedEvent?.Invoke(parsedType, count);
            }
        }

        Debug.Log($"[PlayerInventory] Loaded inventory from disk: '{raw}'");
    }

    public void AddCollectible(CollectibleType type, int amount = 1)
    {
        if (amount <= 0) return;

        int updated = GetCollectibleCount(type) + amount;
        collectibleCounts[type] = updated;

        Debug.Log($"Collected {amount} of {type}. Total: {updated}");
        OnCollectibleChangedEvent?.Invoke(type, updated);

        if (TutorialManager.Instance != null)
        {
            if (type == CollectibleType.Bone || type == CollectibleType.Slime || type == CollectibleType.Heart)
            {
                TutorialManager.Instance.TriggerTutorial(TutorialID.CollectiblesAndShop);
                TutorialManager.Instance.TriggerTutorial(TutorialID.InventoryViewer);
            }
            else if (IsPotion(type))
            {
                TutorialManager.Instance.TriggerTutorial(TutorialID.PotionsUsage);
            }
        }

        SaveToDisk();
    }

    public int GetCollectibleCount(CollectibleType type)
    {
        return collectibleCounts.TryGetValue(type, out int count) ? count : 0;
    }

    public bool ConsumeCollectible(CollectibleType type, int amount)
    {
        if (amount <= 0) return true;

        if (type == CollectibleType.Key)
        {
            Debug.Log("Cannot spend Key Fragments!");
            return false;
        }

        int currentCount = GetCollectibleCount(type);
        if (currentCount >= amount)
        {
            int remaining = currentCount - amount;
            collectibleCounts[type] = remaining;
            Debug.Log($"Used/Spent {amount} of {type}. Remaining: {remaining}");
            OnCollectibleChangedEvent?.Invoke(type, remaining);

            // Save AFTER spending so merchant purchases persist immediately!
            SaveToDisk();
            return true;
        }

        Debug.Log($"Not enough {type}!");
        return false;
    }

    public bool CheckKeyCount(CollectibleType type, int amount, int reqAmount)
    {
        return type == CollectibleType.Key && amount >= reqAmount;
    }

    public bool IsPotion(CollectibleType type)
    {
        return type == CollectibleType.HealthPotion ||
               type == CollectibleType.AttackPlusPotion ||
               type == CollectibleType.DefensePlusPotion ||
               type == CollectibleType.InvulnerabilityPotion;
    }

    public bool CanCarryMore(CollectibleType type, int maxLimit = 2)
    {
        return GetCollectibleCount(type) < maxLimit;
    }

    public bool UsePotion(CollectibleType type)
    {
        if (!IsPotion(type)) return false;

        if (ConsumeCollectible(type, 1))
        {
            Debug.Log($"[PlayerInventory] Activated {type}!");
            OnPotionUsedEvent?.Invoke(type);
            return true;
        }

        return false;
    }
}