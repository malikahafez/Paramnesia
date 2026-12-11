using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using StealthGame;

public class InventoryManager : MonoBehaviour
{
    [Header("Item Database")]
    [Tooltip("Drag all your MerchantItemData / ItemData assets here (potions, bones, keys, slime, hearts).")]
    [SerializeField] private List<ScriptableObject> allGameItems = new List<ScriptableObject>();

    [Header("UI Panels & Setup")]
    [SerializeField] private GameObject inventoryCanvasPanel; // Main UI panel toggled with 'I'
    [SerializeField] private Transform gridContainer;
    [SerializeField] private GameObject slotPrefab;

    [Header("Lore & Details Panel (Right Side)")]
    [SerializeField] private GameObject detailsPanelGroup;
    [SerializeField] private Image detailItemImage;
    [SerializeField] private TextMeshProUGUI detailItemName;
    [SerializeField] private TextMeshProUGUI detailItemDescription;
    [SerializeField] private TextMeshProUGUI detailItemCount;

    [Header("Tab Buttons")]
    [SerializeField] private Button allTabButton;
    [SerializeField] private Button potionsTabButton;
    [SerializeField] private Button droppingsTabButton;

    [Header("Camera Control (Optional)")]
    [SerializeField] private MonoBehaviour cameraController;

    private ItemCategory currentCategory = ItemCategory.All;
    private ScriptableObject selectedRawItem;
    private CollectibleType selectedType;
    private InventorySlotUI selectedSlot;
    private bool isOpen = false;

    private void Awake()
    {
        if (allTabButton) allTabButton.onClick.AddListener(() => FilterCategory(ItemCategory.All));
        if (potionsTabButton) potionsTabButton.onClick.AddListener(() => FilterCategory(ItemCategory.Potion));
        if (droppingsTabButton) droppingsTabButton.onClick.AddListener(() => FilterCategory(ItemCategory.Dropping));

        if (inventoryCanvasPanel != null)
        {
            inventoryCanvasPanel.SetActive(false);
        }

        if (detailsPanelGroup != null)
        {
            detailsPanelGroup.SetActive(false);
        }
    }

    private void Start()
    {
        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent += OnInventoryChanged;
        }
        else
        {
            Debug.LogError("[InventoryManager] PlayerInventory.Instance is NULL! Make sure PlayerInventory exists in the scene.");
        }
    }

    private void OnDestroy()
    {
        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent -= OnInventoryChanged;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.I))
        {
            ToggleInventory();
        }
    }

    public void ToggleInventory()
    {
        isOpen = !isOpen;

        if (inventoryCanvasPanel != null)
        {
            inventoryCanvasPanel.SetActive(isOpen);
            EnemyCombatTarget.HideAllHealthBars = isOpen;

        }
        Time.timeScale = isOpen ? 0f : 1f;
        Cursor.lockState = isOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isOpen;

        if (cameraController != null)
        {
            cameraController.enabled = !isOpen;
        }

        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.6f);

        if (isOpen)
        {
            RefreshGrid();
        }
        else
        {
            DeselectItem();
        }
    }

    public void FilterCategory(ItemCategory category)
    {
        currentCategory = category;
        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.55f);
        DeselectItem();
        RefreshGrid();
    }

    private void OnInventoryChanged(CollectibleType type, int newAmount)
    {
        if (isOpen)
        {
            RefreshGrid();
        }

        if (selectedRawItem != null && selectedType == type)
        {
            if (newAmount <= 0)
            {
                DeselectItem();
            }
            else if (detailItemCount != null)
            {
                detailItemCount.text = $"Owned: {newAmount}";
            }
        }
    }

    public void RefreshGrid()
    {
        if (gridContainer == null || slotPrefab == null || PlayerInventory.Instance == null) return;

        foreach (Transform child in gridContainer)
        {
            Destroy(child.gameObject);
        }

        foreach (ScriptableObject itemObj in allGameItems)
        {
            if (itemObj == null) continue;

            CollectibleType itemType = GetCollectibleType(itemObj);
            int count = PlayerInventory.Instance.GetCollectibleCount(itemType);

            // Only show items the player has actually collected
            if (count <= 0) continue;

            ItemCategory itemCategory = GetItemCategory(itemObj);
            bool matchesCategory = (currentCategory == ItemCategory.All) || (itemCategory == currentCategory);

            if (matchesCategory)
            {
                GameObject slotObj = Instantiate(slotPrefab, gridContainer);
                InventorySlotUI slotUI = slotObj.GetComponent<InventorySlotUI>();
                if (slotUI != null)
                {
                    slotUI.SetupGeneric(itemObj, itemType, count, this);
                }
            }
        }
    }

    private CollectibleType GetCollectibleType(ScriptableObject item)
    {
        if (item is MerchantItemData merchant) return merchant.collectibleType;
        if (item is ItemData data) return data.collectibleType;
        return default;
    }

    private ItemCategory GetItemCategory(ScriptableObject item)
    {
        if (item is MerchantItemData merchantItem) return merchantItem.category;
        if (item is ItemData data) return data.category;
        return ItemCategory.Dropping;
    }

    public void SelectGenericItem(ScriptableObject item, CollectibleType type, InventorySlotUI slot)
    {
        if (selectedSlot != null) selectedSlot.SetSelected(false);

        selectedRawItem = item;
        selectedType = type;
        selectedSlot = slot;

        if (selectedSlot != null) selectedSlot.SetSelected(true);
        if (detailsPanelGroup != null) detailsPanelGroup.SetActive(true);

        AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.55f);

        string itemName = type.ToString();
        string itemLore = $"Collected item: {type}";
        Sprite sprite = null;

        if (item is MerchantItemData merchant)
        {
            itemName = !string.IsNullOrEmpty(merchant.itemName) ? merchant.itemName : merchant.name;
            itemLore = merchant.itemDescription;
            sprite = merchant.itemIcon;
        }
        else if (item is ItemData data)
        {
            itemName = !string.IsNullOrEmpty(data.itemName) ? data.itemName : data.name;
            itemLore = data.description;
            sprite = data.icon;
        }

        if (detailItemName != null) detailItemName.text = itemName;
        if (detailItemDescription != null) detailItemDescription.text = itemLore;

        if (detailItemImage != null)
        {
            if (sprite != null)
            {
                detailItemImage.gameObject.SetActive(true);
                detailItemImage.sprite = sprite;
            }
            else
            {
                detailItemImage.gameObject.SetActive(false);
            }
        }

        int count = PlayerInventory.Instance != null ? PlayerInventory.Instance.GetCollectibleCount(type) : 0;
        if (detailItemCount != null) detailItemCount.text = $"Owned: {count}";
    }

    public void FilterAll()
    {
        FilterCategory(ItemCategory.All);
    }

    public void FilterPotions()
    {
        FilterCategory(ItemCategory.Potion);
    }

    public void FilterDroppings()
    {
        FilterCategory(ItemCategory.Dropping);
    }

    private void DeselectItem()
    {
        if (selectedSlot != null) selectedSlot.SetSelected(false);
        selectedRawItem = null;
        selectedSlot = null;

        if (detailsPanelGroup != null) detailsPanelGroup.SetActive(false);
    }
}