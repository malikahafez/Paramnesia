using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

public class RoomDoorTransition : MonoBehaviour
{
    [Header("Scene Destination")]
    [SerializeField] private string targetSceneName = "DiningRoom_Scene";
    [SerializeField] private int setsLevelNumber = 0; // Set to 2 on the Grand Door leading to Level 2 Cemetery

    [Header("Key & Room State Rules")]
    [Tooltip("Number of Key Fragments required in PlayerInventory to open this door.")]
    [SerializeField] private int requiredKeyFragments = 0;
    [Tooltip("If this room ID is already cleared, this entrance door stays locked.")]
    [SerializeField] private string targetRoomID;
    [Tooltip("Set this on EXIT doors inside rooms so returning to the hub marks the room cleared.")]
    [SerializeField] private string markRoomIDClearedOnExit;

    [Header("Door Animation & Timing")]
    [SerializeField] private Animator doorAnimator;
    [SerializeField] private float delayBeforeLoading = 1.0f;

    [Header("UI Prompt")]
    [SerializeField] private GameObject promptUI;
    [SerializeField] private TextMeshProUGUI promptText; // Optional: updates prompt dynamically

    private bool playerInRange = false;
    private bool isOpening = false;

    public static string SceneToLoad = "DiningRoom_Scene";

    private void Start()
    {
        if (promptUI != null) promptUI.SetActive(false);
    }

    private void Update()
    {
        if (playerInRange && !isOpening && Input.GetKeyDown(KeyCode.E))
        {
            TryOpenDoor();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && !isOpening)
        {
            playerInRange = true;
            UpdatePromptMessage();
            if (promptUI != null) promptUI.SetActive(true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            playerInRange = false;
            if (promptUI != null) promptUI.SetActive(false);
        }
    }

    private void UpdatePromptMessage()
    {
        if (promptText == null) return;

        // 1. Check if room was already cleared
        if (GameProgressManager.Instance != null && GameProgressManager.Instance.IsRoomCleared(targetRoomID))
        {
            promptText.text = "Room Cleared (Locked)";
            return;
        }

        // 2. Check if player has enough Key Fragments
        int currentKeys = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetCollectibleCount(CollectibleType.Key) : 0;
        if (currentKeys < requiredKeyFragments)
        {
            promptText.text = $"Locked — Requires {requiredKeyFragments} Key Fragments ({currentKeys}/{requiredKeyFragments})";
        }
        else
        {
            promptText.text = "Press [E] to Enter";
        }
    }

    private void TryOpenDoor()
    {
        // Block re-entry into already-cleared rooms
        if (GameProgressManager.Instance != null && GameProgressManager.Instance.IsRoomCleared(targetRoomID))
        {
            UpdatePromptMessage();
            return;
        }

        // Check Key Fragment count
        int currentKeys = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetCollectibleCount(CollectibleType.Key) : 0;
        if (currentKeys < requiredKeyFragments)
        {
            UpdatePromptMessage();
            return;
        }

        StartCoroutine(OpenDoorSequence());
    }

    private IEnumerator OpenDoorSequence()
    {
        isOpening = true;
        if (promptUI != null) promptUI.SetActive(false);

        // Save story progress if exiting a cleared room or advancing to Level 2
        if (GameProgressManager.Instance != null)
        {
            if (!string.IsNullOrEmpty(markRoomIDClearedOnExit))
            {
                GameProgressManager.Instance.MarkRoomCleared(markRoomIDClearedOnExit);
            }
            if (setsLevelNumber > 0)
            {
                GameProgressManager.Instance.SetCurrentLevel(setsLevelNumber);
            }
        }

        if (doorAnimator != null)
        {
            doorAnimator.Play("DoorOpen");
        }

        yield return new WaitForSeconds(delayBeforeLoading);

        SceneToLoad = targetSceneName;
        SceneManager.LoadScene("LoadingScene");
    }
}