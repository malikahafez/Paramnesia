using UnityEngine;
using TMPro;

public class ObjectiveManager : MonoBehaviour
{
    [Header("HUD Text References")]
    [SerializeField] private TextMeshProUGUI mainObjectiveText;
    [SerializeField] private TextMeshProUGUI sideQuestObjectiveText;

    [Header("Key Requirements per Level")]
    [SerializeField] private int level1KeysNeeded = 3;
    [SerializeField] private int level2KeysNeeded = 5; // 3 from Level 1 + 2 from Level 2

    private void Start()
    {
        if (GameProgressManager.Instance != null)
            GameProgressManager.Instance.OnProgressUpdated += RefreshObjectives;

        if (PlayerInventory.Instance != null)
            PlayerInventory.Instance.OnCollectibleChangedEvent += OnInventoryChanged;

        RefreshObjectives();
    }

    private void OnDestroy()
    {
        if (GameProgressManager.Instance != null)
            GameProgressManager.Instance.OnProgressUpdated -= RefreshObjectives;

        if (PlayerInventory.Instance != null)
            PlayerInventory.Instance.OnCollectibleChangedEvent -= OnInventoryChanged;
    }

    private void OnInventoryChanged(CollectibleType type, int newAmount)
    {
        RefreshObjectives();
    }

    public void RefreshObjectives()
    {
        var progress = GameProgressManager.Instance;
        var inv = PlayerInventory.Instance;
        if (progress == null || inv == null) return;

        int keysOwned = inv.GetCollectibleCount(CollectibleType.Key);

        // 1. Update Main Story Objective
        if (mainObjectiveText != null)
        {
            if (progress.bossDefeated)
            {
                mainObjectiveText.text = "OBJECTIVE: You escaped the haunted estate!";
            }
            else if (progress.currentLevel == 1)
            {
                if (keysOwned < level1KeysNeeded)
                {
                    mainObjectiveText.text = $"OBJECTIVE: Search the Haunted House rooms for Key Fragments ({keysOwned}/{level1KeysNeeded})";
                }
                else
                {
                    mainObjectiveText.text = $"OBJECTIVE: Unlock the Grand Door to the Cemetery ({keysOwned}/{level1KeysNeeded} Keys Ready!)";
                }
            }
            else // Level 2: Cemetery
            {
                if (keysOwned < level2KeysNeeded)
                {
                    int lvl2Found = Mathf.Max(0, keysOwned - level1KeysNeeded);
                    int lvl2Target = level2KeysNeeded - level1KeysNeeded;
                    mainObjectiveText.text = $"OBJECTIVE: Explore Cemetery plots for Key Fragments ({lvl2Found}/{lvl2Target})";
                }
                else
                {
                    mainObjectiveText.text = "OBJECTIVE: Open the Grand Gate and defeat the Cemetery Boss!";
                }
            }
        }

        // 2. Update Resident Ghost Side Quest Objective
        if (sideQuestObjectiveText != null)
        {
            switch (progress.residentQuestStatus)
            {
                case ResidentQuestStatus.NotStarted:
                    sideQuestObjectiveText.text = "SIDE QUEST: Speak with the Resident Ghost in the Main Hub.";
                    break;

                case ResidentQuestStatus.InProgress:
                    int bones = inv.GetCollectibleCount(CollectibleType.Bone);
                    int slime = inv.GetCollectibleCount(CollectibleType.Slime);
                    int hearts = inv.GetCollectibleCount(CollectibleType.Heart);
                    sideQuestObjectiveText.text =
                        $"SIDE QUEST (Ghost Rebirth): Bones {bones}/6 | Slime {slime}/4 | Hearts {hearts}/1";
                    break;

                case ResidentQuestStatus.Completed:
                    sideQuestObjectiveText.text = "SIDE QUEST: Completed (Memory Restored!)";
                    break;
            }
        }
    }
}