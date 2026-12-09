using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class InventorySlotUI : MonoBehaviour
{
    [Header("Slot UI References (Assign in Slot Prefab)")]
    [SerializeField] private Image itemIconImage;
    [SerializeField] private TextMeshProUGUI itemNameText;
    [SerializeField] private TextMeshProUGUI itemCountText;
    [SerializeField] private GameObject selectedHighlight;
    [SerializeField] private Button slotButton;

    private ScriptableObject _itemData;
    private CollectibleType _collectibleType;
    private InventoryManager _manager;

    private void Awake()
    {
        if (slotButton == null) slotButton = GetComponent<Button>();
        if (slotButton != null)
        {
            slotButton.onClick.RemoveAllListeners();
            slotButton.onClick.AddListener(OnSlotClicked);
        }
    }

    public void SetupGeneric(ScriptableObject item, CollectibleType type, int count, InventoryManager manager)
    {
        _itemData = item;
        _collectibleType = type;
        _manager = manager;

        string displayName = type.ToString();
        Sprite icon = null;

        if (item is MerchantItemData merchant)
        {
            displayName = !string.IsNullOrEmpty(merchant.itemName) ? merchant.itemName : merchant.name;
            icon = merchant.itemIcon;
        }
        else if (item is ItemData data)
        {
            displayName = !string.IsNullOrEmpty(data.itemName) ? data.itemName : data.name;
            icon = data.icon;
        }

        if (itemNameText != null) itemNameText.text = displayName;
        if (itemCountText != null) itemCountText.text = $"x{count}";

        if (itemIconImage != null)
        {
            itemIconImage.sprite = icon;
            itemIconImage.enabled = (icon != null);
        }

        SetSelected(false);
    }

    public void SetSelected(bool isSelected)
    {
        if (selectedHighlight != null)
        {
            selectedHighlight.SetActive(isSelected);
        }
    }

    private void OnSlotClicked()
    {
        if (_manager != null)
        {
            _manager.SelectGenericItem(_itemData, _collectibleType, this);
        }
    }
}