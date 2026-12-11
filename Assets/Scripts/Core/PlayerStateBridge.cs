using UnityEngine;
using UnityEngine.SceneManagement;
using StealthGame.Player;

/// <summary>
/// Carries the player's health, weapons and difficulty between scenes through GameProgressManager,
/// and places the player at the SpawnPoint matching the scene they came from.
///
/// Added automatically to every PlayerCharacterController when a scene loads, so no scene needs it
/// set up by hand. Timing matters because PlayerCharacterController.Start() resets health to full and
/// records its respawn checkpoint from the current position:
///   Awake      (before the controller's Start): move to the spawn point and set weapons, so the
///              controller's own Start records the checkpoint there and equips the saved weapon.
///   LateUpdate (first frame, after every Start):  restore health and difficulty, then switch off.
///   OnDestroy  (scene unload):                    write the current state back to GameProgressManager.
/// </summary>
[DisallowMultipleComponent]
public class PlayerStateBridge : MonoBehaviour
{
    private PlayerCharacterController player;
    private bool appliedFirstFrameState;
    private int runId;
    private PlayerInventory subscribedInventory;

    // Same order as PlayerCharacterController.PotionBuffType (Health, AttackPlus, DefensePlus, Invulnerability).
    private static readonly CollectibleType[] PotionSlots =
    {
        CollectibleType.HealthPotion,
        CollectibleType.AttackPlusPotion,
        CollectibleType.DefensePlusPotion,
        CollectibleType.InvulnerabilityPotion,
    };
    private static bool applicationQuitting;

    // -------------------------------------------------------------------- auto-attach

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        applicationQuitting = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    private static void OnQuitting() => applicationQuitting = true;

    // sceneLoaded runs after every Awake/OnEnable of the new scene but before any Start.
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var players = FindObjectsByType<PlayerCharacterController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var p in players)
        {
            if (p.gameObject.scene == scene && !p.TryGetComponent<PlayerStateBridge>(out _))
            {
                p.gameObject.AddComponent<PlayerStateBridge>();
            }
        }
    }

    // GameProgressManager.Instance is set in its Awake; if this bridge was added by hand and runs
    // first, fall back to finding the manager directly.
    private static GameProgressManager Manager =>
        GameProgressManager.Instance != null ? GameProgressManager.Instance : FindFirstObjectByType<GameProgressManager>();

    // -------------------------------------------------------------------- lifecycle

    private void Awake()
    {
        player = GetComponent<PlayerCharacterController>();
        if (player != null) HookPotionsToInventory();
        var progress = Manager;
        if (player == null || progress == null)
        {
            if (player != null)
                Debug.LogWarning("[PlayerStateBridge] No GameProgressManager in this scene; player state will not carry over.");
            enabled = false;
            return;
        }

        runId = progress.RunId;
        string cameFrom = progress.RegisterSceneArrival(gameObject.scene.name);
        MoveToSpawnPoint(cameFrom);

        // Enable progressive Sword -> Spear -> Battle Axe unlocks in campaign scenes;
        // keep sandbox boss test scenes unlocked when launching directly in Editor without prior state.
        string sceneName = gameObject.scene.name;
        bool isDirectBossTest = sceneName == "Boss_Dev" ||
                                (sceneName == "BossArena" && !progress.HasSavedPlayerState &&
                                 (progress.unlockedWeapons == null || progress.unlockedWeapons.Length < 3));
        player.progressiveWeaponUnlocks = !isDirectBossTest;

        if (isDirectBossTest)
        {
            player.unlockedWeapons = new bool[] { true, true, true };
        }
        else if (progress.unlockedWeapons != null && progress.unlockedWeapons.Length >= 3)
        {
            player.unlockedWeapons = (bool[])progress.unlockedWeapons.Clone();
        }
        else
        {
            progress.unlockedWeapons = GameProgressManager.CreateDefaultUnlockedWeapons();
            player.unlockedWeapons = (bool[])progress.unlockedWeapons.Clone();
        }

        if (progress.equippedWeapon >= 0 && progress.equippedWeapon <= 2)
        {
            var saved = (PlayerCharacterController.WeaponType)progress.equippedWeapon;
            player.equippedWeapon = player.IsWeaponUnlocked(saved)
                ? saved
                : PlayerCharacterController.WeaponType.Sword;
        }
        else if (!player.IsWeaponUnlocked(player.equippedWeapon))
        {
            player.equippedWeapon = PlayerCharacterController.WeaponType.Sword;
        }
    }

    private void LateUpdate()
    {
        if (appliedFirstFrameState) return;
        appliedFirstFrameState = true;
        enabled = false; // OnDestroy still runs on a disabled component

        var progress = Manager;
        if (progress == null || player == null) return;

        if (progress.HasSavedPlayerState)
        {
            player.currentHealth = Mathf.Clamp(progress.playerHealth, 1, player.maxHealth);
        }

        // GameProgressManager is the source of truth for difficulty. SetDifficulty also updates the
        // controller's PlayerPrefs copy; only call it on a mismatch so it doesn't post a HUD message every room.
        var wanted = progress.currentDifficulty == DifficultyMode.Hard
            ? PlayerCharacterController.DifficultyMode.Hard
            : PlayerCharacterController.DifficultyMode.Easy;
        if (player.difficultyMode != wanted)
        {
            player.SetDifficulty(wanted);
        }
    }

    private void OnApplicationQuit() => applicationQuitting = true;

    private void OnDestroy()
    {
        if (subscribedInventory != null)
        {
            subscribedInventory.OnCollectibleChangedEvent -= OnInventoryChanged;
            subscribedInventory.OnPotionUsedEvent -= OnPotionUsedFromInventory;
        }

        // Components on the same GameObject are destroyed in no fixed order, so the controller may
        // already read as "null" (Unity's fake null). Its plain fields are still readable, so test
        // the managed reference instead.
        if (applicationQuitting || ReferenceEquals(player, null)) return;

        var progress = GameProgressManager.Instance;
        if (progress == null) return; // leaving Play mode: the manager is going away too
        if (progress.RunId != runId) return; // a New Game started since this player loaded

        progress.SavePlayerState(player.currentHealth, player.maxHealth, (int)player.equippedWeapon, player.unlockedWeapons);

        // Keep the manager in sync if difficulty was flipped in-game (F1 on the controller).
        var mode = player.difficultyMode == PlayerCharacterController.DifficultyMode.Hard
            ? DifficultyMode.Hard
            : DifficultyMode.Easy;
        if (progress.currentDifficulty != mode)
        {
            progress.SetDifficulty(mode);
        }
    }

    // -------------------------------------------------------------------- potions

    // PlayerInventory is the only real potion count (shop, pickups, inventory screen, carry limit).
    // The controller keeps its own potionCounts array, which starts at {2,1,1,1} in every scene and so
    // handed out free potions in each room. Keeping that array equal to the inventory fixes this without
    // editing the controller: its HUD shows the real counts and its "use" path consumes from the inventory.
    private void HookPotionsToInventory()
    {
        subscribedInventory = PlayerInventory.Instance;
        if (subscribedInventory == null) return; // no inventory in this scene: leave the controller's own counts
        subscribedInventory.OnCollectibleChangedEvent += OnInventoryChanged;
        subscribedInventory.OnPotionUsedEvent += OnPotionUsedFromInventory;
        MirrorPotionsFromInventory();
    }

    // The inventory screen spends the potion and raises OnPotionUsedEvent. Health potions are already
    // healed by InventoryManager; the three buff potions had no effect until this.
    private void OnPotionUsedFromInventory(CollectibleType type)
    {
        int slot = System.Array.IndexOf(PotionSlots, type);
        if (slot <= 0 || ReferenceEquals(player, null) || player == null) return; // -1 = not a potion, 0 = health
        player.ApplyBuffFromInventory((PlayerCharacterController.PotionBuffType)slot);
    }

    private void OnInventoryChanged(CollectibleType type, int newAmount)
    {
        if (System.Array.IndexOf(PotionSlots, type) >= 0) MirrorPotionsFromInventory();
    }

    private void MirrorPotionsFromInventory()
    {
        if (ReferenceEquals(player, null) || subscribedInventory == null) return;
        if (player.potionCounts == null || player.potionCounts.Length < PotionSlots.Length)
        {
            player.potionCounts = new int[PotionSlots.Length];
        }
        for (int i = 0; i < PotionSlots.Length; i++)
        {
            player.potionCounts[i] = subscribedInventory.GetCollectibleCount(PotionSlots[i]);
        }
    }

    // -------------------------------------------------------------------- spawn placement

    private void MoveToSpawnPoint(string cameFrom)
    {
        SpawnPoint spawn = SpawnPoint.Find(gameObject.scene, cameFrom);
        if (spawn == null) return; // no spawn points in this scene: keep the position the scene was saved with

        // Yaw only: the camera's pitch is handled by the first-person controller.
        Quaternion yaw = Quaternion.Euler(0f, spawn.transform.eulerAngles.y, 0f);

        CharacterController cc = player.characterController != null ? player.characterController : GetComponent<CharacterController>();
        bool ccWasEnabled = cc != null && cc.enabled;
        if (ccWasEnabled) cc.enabled = false; // a live CharacterController overrides teleports
        transform.SetPositionAndRotation(spawn.transform.position, yaw);
        if (ccWasEnabled) cc.enabled = true;
        Physics.SyncTransforms();
    }
}
