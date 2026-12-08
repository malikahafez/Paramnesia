using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealthGame.Player;

public class GameplayHUDController : MonoBehaviour
{
    [Header("Player Reference")]
    [SerializeField] private PlayerCharacterController player;

    [Header("Health & Status UI")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TextMeshProUGUI healthText;
    [SerializeField] private TextMeshProUGUI combatFeedbackText; // Replaces OnGUI LastHitMessage
    [SerializeField] private TextMeshProUGUI activeBuffText;     // Shows Attack+/Defense+/Invuln timer

    [Header("Weapon & Potion Hotbar UI")]
    [SerializeField] private TextMeshProUGUI equippedWeaponText;
    [SerializeField] private TextMeshProUGUI healthPotionCountText;
    [SerializeField] private TextMeshProUGUI attackPotionCountText;
    [SerializeField] private TextMeshProUGUI defensePotionCountText;
    [SerializeField] private TextMeshProUGUI invulnPotionCountText;

    [Header("Key & Collectible Counters")]
    [SerializeField] private TextMeshProUGUI keyFragmentCountText;

    private void Start()
    {
        if (player == null)
            player = FindFirstObjectByType<PlayerCharacterController>();

        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent += OnCollectibleChanged;
            RefreshCollectibleCounts();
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

        // 1. Health Bar & Text (adjust property/field names if needed in PlayerCharacterController)
        if (healthSlider != null)
        {
            healthSlider.maxValue = player.MaxHealth;
            healthSlider.value = player.CurrentHealth;
        }
        if (healthText != null)
        {
            healthText.text = $"{Mathf.CeilToInt(player.CurrentHealth)} / {Mathf.CeilToInt(player.MaxHealth)}";
        }

        // 2. Combat Status / Hit Message
        if (combatFeedbackText != null)
        {
            combatFeedbackText.text = player.LastHitMessage;
        }

        // 3. Equipped Weapon & Active Powerup Buff Timer
        if (equippedWeaponText != null)
        {
            equippedWeaponText.text = $"Weapon: {player.CurrentWeaponName}";
        }
        if (activeBuffText != null)
        {
            activeBuffText.text = player.ActiveBuffStatusText;
        }
    }

    private void OnCollectibleChanged(CollectibleType type, int newAmount)
    {
        RefreshCollectibleCounts();
    }

    public void RefreshCollectibleCounts()
    {
        var inv = PlayerInventory.Instance;
        if (inv == null) return;

        if (keyFragmentCountText != null)
            keyFragmentCountText.text = $"Keys: {inv.GetCollectibleCount(CollectibleType.Key)}";

        if (healthPotionCountText != null)
            healthPotionCountText.text = inv.GetCollectibleCount(CollectibleType.HealthPotion).ToString();

        if (attackPotionCountText != null)
            attackPotionCountText.text = inv.GetCollectibleCount(CollectibleType.AttackPlusPotion).ToString();

        if (defensePotionCountText != null)
            defensePotionCountText.text = inv.GetCollectibleCount(CollectibleType.DefensePlusPotion).ToString();

        if (invulnPotionCountText != null)
            invulnPotionCountText.text = inv.GetCollectibleCount(CollectibleType.InvulnerabilityPotion).ToString();
    }
}