using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealthGame.Player;
using StealthGame;

public class GameplayHUDController : MonoBehaviour
{
    [Header("Player Reference")]
    [SerializeField] private PlayerCharacterController player;

    [Header("Health & Status UI")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private TextMeshProUGUI combatFeedbackText;
    [SerializeField] private TextMeshProUGUI activeBuffText;

    [Header("Active Weapon Slot UI (Single Switching Element)")]
    [SerializeField] private Image activeWeaponIconImage;
    [SerializeField] private Image weaponLockedIconImage; // Shown when the weapon is locked
    [SerializeField] private TextMeshProUGUI equippedWeaponText; // Optional label

    [Header("Weapon Sprites (Assign in Inspector)")]
    [SerializeField] private Sprite swordSprite;
    [SerializeField] private Sprite spearSprite;
    [SerializeField] private Sprite axeSprite;
    [SerializeField] private Sprite lockedWeaponSprite; // Optional: override sprite on weaponLockedIconImage

    [Header("Active Potion Slot UI (Single Switching Element)")]
    [SerializeField] private Image activePotionIconImage;
    [SerializeField] private TextMeshProUGUI activePotionNameText;
    [SerializeField] private TextMeshProUGUI activePotionCountText;
    [SerializeField] private Slider activePotionDurationSlider;
    [SerializeField] private Image activePotionDurationFillImage;

    [Header("Potion Sprites (Assign in Inspector)")]
    [SerializeField] private Sprite healthPotionSprite;
    [SerializeField] private Sprite attackPotionSprite;
    [SerializeField] private Sprite defensePotionSprite;
    [SerializeField] private Sprite invulnerabilityPotionSprite;

    [Header("Collectible Counters (Keys, Bones, Slime, Hearts)")]
    [SerializeField] private TextMeshProUGUI keyCountText;
    [SerializeField] private TextMeshProUGUI boneCountText;
    [SerializeField] private TextMeshProUGUI slimeCountText;
    [SerializeField] private TextMeshProUGUI heartCountText;

    [Header("Death Screen UI")]
    [SerializeField] private GameObject deathScreenPanel;
    [SerializeField] private CanvasGroup deathScreenCanvasGroup; // Optional: smooth fade-in
    [SerializeField] private Button respawnCheckpointButton;
    [SerializeField] private Button restartRoomButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private string mainMenuSceneName = "MainMenuScene";

    private const float MaxBuffDuration = 10.0f;
    private float _attackBuffRemaining;
    private float _defenseBuffRemaining;
    private float _invulnBuffRemaining;
    private int[] _lastKnownInventoryPotions = new int[4];

    // Last values written to the HUD. Text is only rebuilt when one of these changes,
    // so the HUD no longer allocates new strings every frame (less GC churn).
    private int _shownHealth = int.MinValue;
    private int _shownPotionCount = int.MinValue;
    private int _shownWeapon = -1;
    private int _shownWeaponUnlocked = -1;

    private void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerCharacterController>();

        if (activePotionDurationSlider != null)
        {
            activePotionDurationSlider.minValue = 0f;
            activePotionDurationSlider.maxValue = MaxBuffDuration;
            activePotionDurationSlider.value = 0f;
        }

        if (weaponLockedIconImage != null && lockedWeaponSprite != null)
        {
            weaponLockedIconImage.sprite = lockedWeaponSprite;
        }

        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent += OnCollectibleChanged;
            CacheInitialPotionCounts();
            RefreshCollectibleCounts();
        }
        if (deathScreenPanel != null)
        {
            deathScreenPanel.SetActive(false);
        }

        if (respawnCheckpointButton != null)
        {
            respawnCheckpointButton.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.75f);
                player?.RespawnAtCheckpoint();
            });
        }

        if (restartRoomButton != null)
        {
            restartRoomButton.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.75f);
                player?.RestartCurrentRoom();
            });
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(() =>
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.75f);
                player?.ReturnToMainMenu(mainMenuSceneName);
            });
        }
    }

    private void OnDestroy()
    {
        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent -= OnCollectibleChanged;
        }
    }

    private void Update()
    {
        if (player == null) return;

        // 1. Health Bar & Text
        if (healthSlider != null)
        {
            healthSlider.maxValue = player.MaxHealth;
            healthSlider.value = player.CurrentHealth;
        }
        int health = Mathf.CeilToInt(player.CurrentHealth);
        if (healthText != null && health != _shownHealth)
        {
            _shownHealth = health;
            healthText.text = health.ToString();
        }

        // 2. Combat Status / Hit Message & Buff Text
        // ActiveBuffStatusText builds a new string on every call, so read it once per frame.
        string buffStatus = player.ActiveBuffStatusText;
        if (combatFeedbackText != null)
        {
            combatFeedbackText.text = player.LastHitMessage;
        }
        if (activeBuffText != null)
        {
            activeBuffText.text = buffStatus;
        }
        if (deathScreenPanel != null)
        {
            bool shouldShow = player.ShowDeathMenu;
            if (deathScreenPanel.activeSelf != shouldShow)
            {
                deathScreenPanel.SetActive(shouldShow);
                EnemyCombatTarget.HideAllHealthBars = shouldShow;
            }

            if (shouldShow && deathScreenCanvasGroup != null)
            {
                deathScreenCanvasGroup.alpha = player.DeathFadeRatio;
            }
        }

        // 3. Update Active Weapon UI (Sprite & Locked Icon)
        UpdateActiveWeaponUI();

        // 4. Tick local buff timers & Update Active Potion UI
        TickAndSyncBuffTimers(buffStatus);
        UpdateActivePotionUI();
    }

    private void UpdateActiveWeaponUI()
    {
        var currentWeapon = player.equippedWeapon;
        bool isUnlocked = player.IsWeaponUnlocked(currentWeapon);

        if (equippedWeaponText != null &&
            ((int)currentWeapon != _shownWeapon || (isUnlocked ? 1 : 0) != _shownWeaponUnlocked))
        {
            _shownWeapon = (int)currentWeapon;
            _shownWeaponUnlocked = isUnlocked ? 1 : 0;
            equippedWeaponText.text = isUnlocked ? currentWeapon.ToString() : $"{currentWeapon} (Locked)";
        }

        if (activeWeaponIconImage != null)
        {
            Sprite targetSprite = GetSpriteForWeapon(currentWeapon);
            if (targetSprite != null)
            {
                activeWeaponIconImage.sprite = targetSprite;
                activeWeaponIconImage.enabled = true;
            }

            activeWeaponIconImage.color = isUnlocked ? Color.white : new Color(0.45f, 0.45f, 0.45f, 0.85f);
        }

        if (weaponLockedIconImage != null)
        {
            weaponLockedIconImage.enabled = !isUnlocked;
        }
    }

    private Sprite GetSpriteForWeapon(PlayerCharacterController.WeaponType type)
    {
        switch (type)
        {
            case PlayerCharacterController.WeaponType.Sword: return swordSprite;
            case PlayerCharacterController.WeaponType.Spear: return spearSprite;
            case PlayerCharacterController.WeaponType.Axe: return axeSprite;
            default: return swordSprite;
        }
    }

    private void CacheInitialPotionCounts()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;

        _lastKnownInventoryPotions[0] = inv.GetCollectibleCount(CollectibleType.HealthPotion);
        _lastKnownInventoryPotions[1] = inv.GetCollectibleCount(CollectibleType.AttackPlusPotion);
        _lastKnownInventoryPotions[2] = inv.GetCollectibleCount(CollectibleType.DefensePlusPotion);
        _lastKnownInventoryPotions[3] = inv.GetCollectibleCount(CollectibleType.InvulnerabilityPotion);
    }

    private void OnCollectibleChanged(CollectibleType type, int newAmount)
    {
        if (type == CollectibleType.AttackPlusPotion)
        {
            if (newAmount < _lastKnownInventoryPotions[1]) _attackBuffRemaining = MaxBuffDuration;
            _lastKnownInventoryPotions[1] = newAmount;
        }
        else if (type == CollectibleType.DefensePlusPotion)
        {
            if (newAmount < _lastKnownInventoryPotions[2]) _defenseBuffRemaining = MaxBuffDuration;
            _lastKnownInventoryPotions[2] = newAmount;
        }
        else if (type == CollectibleType.InvulnerabilityPotion)
        {
            if (newAmount < _lastKnownInventoryPotions[3]) _invulnBuffRemaining = MaxBuffDuration;
            _lastKnownInventoryPotions[3] = newAmount;
        }
        else if (type == CollectibleType.HealthPotion)
        {
            _lastKnownInventoryPotions[0] = newAmount;
        }

        RefreshCollectibleCounts();
    }

    private void TickAndSyncBuffTimers(string status)
    {
        if (_attackBuffRemaining > 0f) _attackBuffRemaining = Mathf.Max(0f, _attackBuffRemaining - Time.deltaTime);
        if (_defenseBuffRemaining > 0f) _defenseBuffRemaining = Mathf.Max(0f, _defenseBuffRemaining - Time.deltaTime);
        if (_invulnBuffRemaining > 0f) _invulnBuffRemaining = Mathf.Max(0f, _invulnBuffRemaining - Time.deltaTime);

        if (string.IsNullOrEmpty(status))
        {
            _attackBuffRemaining = 0f;
            _defenseBuffRemaining = 0f;
            _invulnBuffRemaining = 0f;
            return;
        }

        if (status.Contains("ATK+50%") && _attackBuffRemaining <= 0f) _attackBuffRemaining = MaxBuffDuration;
        if (!status.Contains("ATK+50%")) _attackBuffRemaining = 0f;

        if (status.Contains("DEF+50%") && _defenseBuffRemaining <= 0f) _defenseBuffRemaining = MaxBuffDuration;
        if (!status.Contains("DEF+50%")) _defenseBuffRemaining = 0f;

        if (status.Contains("INVULN") && _invulnBuffRemaining <= 0f) _invulnBuffRemaining = MaxBuffDuration;
        if (!status.Contains("INVULN")) _invulnBuffRemaining = 0f;
    }

    private void UpdateActivePotionUI()
    {
        var currentPotion = player.selectedPotion;
        int idx = (int)currentPotion;

        // 1. Switch Icon Sprite
        if (activePotionIconImage != null)
        {
            Sprite targetSprite = GetSpriteForPotion(currentPotion);
            if (targetSprite != null)
            {
                activePotionIconImage.sprite = targetSprite;
                activePotionIconImage.enabled = true;
            }
        }

        // 2. Update Potion Name Text
        if (activePotionNameText != null)
        {
            activePotionNameText.text = GetDisplayNameForPotion(currentPotion);
        }

        // 3. Display Count
        int count = (player.potionCounts != null && idx < player.potionCounts.Length) ? player.potionCounts[idx] : 0;
        if (PlayerInventory.Instance != null)
        {
            int invCount = PlayerInventory.Instance.GetCollectibleCount(MapToCollectibleType(currentPotion));
            if (invCount > count) count = invCount;
        }

        if (activePotionCountText != null && count != _shownPotionCount)
        {
            _shownPotionCount = count;
            activePotionCountText.text = $"x{count}";
        }

        // 4. Update Effectiveness Timer Bar
        float remaining = GetRemainingDurationForPotion(currentPotion);
        if (activePotionDurationSlider != null)
        {
            activePotionDurationSlider.maxValue = MaxBuffDuration;
            activePotionDurationSlider.value = remaining;
        }

        if (activePotionDurationFillImage != null)
        {
            activePotionDurationFillImage.enabled = remaining > 0.01f;
        }
    }

    private string GetDisplayNameForPotion(PlayerCharacterController.PotionBuffType type)
    {
        switch (type)
        {
            case PlayerCharacterController.PotionBuffType.Health: return "Health";
            case PlayerCharacterController.PotionBuffType.AttackPlus: return "Attack+";
            case PlayerCharacterController.PotionBuffType.DefensePlus: return "Defense+";
            case PlayerCharacterController.PotionBuffType.Invulnerability: return "Invulnerability";
            default: return type.ToString();
        }
    }

    private float GetRemainingDurationForPotion(PlayerCharacterController.PotionBuffType type)
    {
        switch (type)
        {
            case PlayerCharacterController.PotionBuffType.AttackPlus: return _attackBuffRemaining;
            case PlayerCharacterController.PotionBuffType.DefensePlus: return _defenseBuffRemaining;
            case PlayerCharacterController.PotionBuffType.Invulnerability: return _invulnBuffRemaining;
            case PlayerCharacterController.PotionBuffType.Health:
            default: return 0f;
        }
    }

    private Sprite GetSpriteForPotion(PlayerCharacterController.PotionBuffType type)
    {
        switch (type)
        {
            case PlayerCharacterController.PotionBuffType.Health: return healthPotionSprite;
            case PlayerCharacterController.PotionBuffType.AttackPlus: return attackPotionSprite;
            case PlayerCharacterController.PotionBuffType.DefensePlus: return defensePotionSprite;
            case PlayerCharacterController.PotionBuffType.Invulnerability: return invulnerabilityPotionSprite;
            default: return healthPotionSprite;
        }
    }

    private CollectibleType MapToCollectibleType(PlayerCharacterController.PotionBuffType type)
    {
        switch (type)
        {
            case PlayerCharacterController.PotionBuffType.Health: return CollectibleType.HealthPotion;
            case PlayerCharacterController.PotionBuffType.AttackPlus: return CollectibleType.AttackPlusPotion;
            case PlayerCharacterController.PotionBuffType.DefensePlus: return CollectibleType.DefensePlusPotion;
            case PlayerCharacterController.PotionBuffType.Invulnerability: return CollectibleType.InvulnerabilityPotion;
            default: return CollectibleType.HealthPotion;
        }
    }

    public void RefreshCollectibleCounts()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;

        if (keyCountText != null) keyCountText.text = inv.GetCollectibleCount(CollectibleType.Key).ToString();
        if (boneCountText != null) boneCountText.text = inv.GetCollectibleCount(CollectibleType.Bone).ToString();
        if (slimeCountText != null) slimeCountText.text = inv.GetCollectibleCount(CollectibleType.Slime).ToString();
        if (heartCountText != null) heartCountText.text = inv.GetCollectibleCount(CollectibleType.Heart).ToString();
    }
}