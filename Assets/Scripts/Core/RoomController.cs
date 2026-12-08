using UnityEngine;
using UnityEngine.Events;
using TMPro;
using StealthGame;
using StealthGame.Player;

/// <summary>
/// One per room scene. The room counts as cleared once every enemy in the scene is dead and the
/// required key fragments have been picked up IN this room. Until then the exit doors are sealed:
/// each door's RoomDoorTransition and trigger collider stay disabled, so there is no "Press E" prompt.
/// When the room is cleared it is marked in GameProgressManager, which also locks the Hub door to it
/// (RoomDoorTransition.targetRoomID), and the exits open.
///
/// Room ID must match the Hub door's "Target Room ID". Leave it empty to use the scene name,
/// which is what the Hub's Dining Room door already uses ("DiningRoom_Scene").
/// </summary>
public class RoomController : MonoBehaviour
{
    [Header("Room Identity")]
    [Tooltip("Must match the Hub door's Target Room ID. Empty = this scene's name.")]
    [SerializeField] private string roomID;

    [Header("Clear Conditions")]
    [SerializeField] private bool requireAllEnemiesDead = true;
    [Tooltip("Key fragments that must be picked up in this room, counted from when the room loads.")]
    [SerializeField, Min(0)] private int keyFragmentsToCollect = 1;

    [Header("Exit Doors (sealed until the room is cleared)")]
    [SerializeField] private RoomDoorTransition[] exitDoors;
    [Tooltip("Optional: objects shown only while sealed (barrier, glowing seal...).")]
    [SerializeField] private GameObject[] showWhileSealed;
    [Tooltip("Optional: objects shown only once cleared (open-door light...).")]
    [SerializeField] private GameObject[] showWhenCleared;

    [Header("Feedback (optional)")]
    [Tooltip("HUD text for the room objective, e.g. 'Defeat the enemies (3 left)'.")]
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private bool playClearSound = true;
    public UnityEvent onRoomCleared;

    public string RoomID => string.IsNullOrEmpty(roomID) ? gameObject.scene.name : roomID;
    public bool IsCleared { get; private set; }
    public int EnemiesRemaining { get; private set; }
    public int KeysCollectedHere => PlayerInventory.Instance != null
        ? Mathf.Max(0, PlayerInventory.Instance.GetCollectibleCount(CollectibleType.Key) - keysAtStart)
        : 0;

    private const float PollInterval = 0.25f;
    private int keysAtStart;
    private float nextPollTime;
    private string lastStatus;

    private void Start()
    {
        if (PlayerInventory.Instance != null)
        {
            keysAtStart = PlayerInventory.Instance.GetCollectibleCount(CollectibleType.Key);
        }
        else if (keyFragmentsToCollect > 0)
        {
            Debug.LogWarning($"[RoomController] No PlayerInventory found; '{RoomID}' will not wait for key fragments.");
        }

        if (GameProgressManager.Instance == null)
        {
            Debug.LogWarning($"[RoomController] No GameProgressManager found; '{RoomID}' will open but not be remembered as cleared.");
        }

        // Already cleared (e.g. testing): open straight away, no fanfare.
        if (GameProgressManager.Instance != null && GameProgressManager.Instance.IsRoomCleared(RoomID))
        {
            OpenRoom(silent: true);
            return;
        }

        SetSealed(true);
        Evaluate();
    }

    private void Update()
    {
        if (IsCleared || Time.time < nextPollTime) return;
        nextPollTime = Time.time + PollInterval;
        Evaluate();
    }

    private void Evaluate()
    {
        EnemiesRemaining = requireAllEnemiesDead ? CountLivingEnemies() : 0;
        bool keysDone = PlayerInventory.Instance == null || KeysCollectedHere >= keyFragmentsToCollect;

        if (EnemiesRemaining == 0 && keysDone)
        {
            OpenRoom(silent: false);
            return;
        }

        if (EnemiesRemaining > 0)
            SetStatus($"Defeat the enemies ({EnemiesRemaining} left)");
        else
            SetStatus($"Find the key fragment ({Mathf.Min(KeysCollectedHere, keyFragmentsToCollect)}/{keyFragmentsToCollect})");
    }

    // Enemies are identified by EnemyDetection, which every enemy prefab has from the start.
    // EnemyCombatTarget (which holds IsDead) is only added by the player at runtime, so an enemy
    // without one yet counts as alive.
    private int CountLivingEnemies()
    {
        int alive = 0;
        var enemies = FindObjectsByType<EnemyDetection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var enemy in enemies)
        {
            if (enemy.gameObject.scene != gameObject.scene) continue;
            var target = enemy.GetComponent<EnemyCombatTarget>();
            if (target == null || !target.IsDead) alive++;
        }
        return alive;
    }

    private void OpenRoom(bool silent)
    {
        IsCleared = true;
        EnemiesRemaining = 0;

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.MarkRoomCleared(RoomID); // fires OnProgressUpdated for ObjectiveManager
        }

        SetSealed(false);
        SetStatus("Room cleared. The way out is open.");

        if (!silent)
        {
            if (playClearSound)
            {
                var profile = PlayerCombatAudioProfile.Load();
                if (profile != null) PlayerCombatAudioProfile.Play2D(profile.victoryClip, 0.7f, 1.0f);
            }
            onRoomCleared?.Invoke();
            Debug.Log($"[RoomController] Room cleared: {RoomID}");
        }
    }

    private void SetSealed(bool sealedDoors)
    {
        if (exitDoors != null)
        {
            foreach (var door in exitDoors)
            {
                if (door == null) continue;
                // Trigger callbacks still reach disabled scripts, so turn the trigger collider off too.
                // Otherwise the door would show "Press [E]" while ignoring the key press.
                door.enabled = !sealedDoors;
                foreach (var col in door.GetComponents<Collider>())
                {
                    if (col.isTrigger) col.enabled = !sealedDoors;
                }
            }
        }

        SetActiveAll(showWhileSealed, sealedDoors);
        SetActiveAll(showWhenCleared, !sealedDoors);
    }

    private static void SetActiveAll(GameObject[] objects, bool active)
    {
        if (objects == null) return;
        foreach (var go in objects)
        {
            if (go != null) go.SetActive(active);
        }
    }

    private void SetStatus(string text)
    {
        if (statusText == null || text == lastStatus) return;
        lastStatus = text;
        statusText.text = text;
    }
}
