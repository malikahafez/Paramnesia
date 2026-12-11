using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    // Dictionary to keep track of counts: CollectibleType -> Amount Owned
    private Dictionary<CollectibleType, int> collectibleCounts = new Dictionary<CollectibleType, int>();

    // Events so UI updates automatically when counts change
    public delegate void OnCollectibleChanged(CollectibleType type, int newAmount);
    public event OnCollectibleChanged OnCollectibleChangedEvent;

    // Subscribe PlayerHealth / PlayerCombat scripts to this event to apply healing & 10s buffs
    public event Action<CollectibleType> OnPotionUsedEvent;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            // DontDestroyOnLoad fails silently if this object is nested under a parent (e.g., "Managers")
            if (transform.parent != null) transform.SetParent(null, true);
            DontDestroyOnLoad(gameObject);
            // ResetInventory();
        }
        else if (Instance != this)
        {
            // Only destroy this duplicate component if it lives on the live singleton GameObject
            if (Instance.gameObject == gameObject) Destroy(this);
            else Destroy(gameObject);
        }
    }

    // Reset all inventory counts to 0 (all enum keys stay initialized) and notify UI
    public void ResetInventory()
    {
        collectibleCounts.Clear();
        foreach (CollectibleType type in Enum.GetValues(typeof(CollectibleType)))
        {
            collectibleCounts[type] = 0;
            OnCollectibleChangedEvent?.Invoke(type, 0);
        }
        Debug.Log("[PlayerInventory] Inventory has been reset.");
    }

    // Add collectibles when picked up
    public void AddCollectible(CollectibleType type, int amount = 1)
    {
        if (amount <= 0) return;

        int updated = GetCollectibleCount(type) + amount;
        collectibleCounts[type] = updated;

        Debug.Log($"Collected {amount} of {type}. Total: {updated}");
        OnCollectibleChangedEvent?.Invoke(type, updated);
        // Trigger relevant tutorials the first time the player obtains drops or a potion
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
    }

    // Check how many the player owns
    public int GetCollectibleCount(CollectibleType type)
    {
        return collectibleCounts.TryGetValue(type, out int count) ? count : 0;
    }

    // Spend collectibles (for the store)
    public bool ConsumeCollectible(CollectibleType type, int amount)
    {
        if (amount <= 0) return true; // Nothing to consume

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
            return true;
        }

        Debug.Log($"Not enough {type}!");
        return false;
    }

    // Check if the player has enough key fragments to open a door/gate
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