using System.Collections;
using UnityEngine;
using TMPro;
using StealthGame;

public class MerchantShopUI : MonoBehaviour
{
    [Header("Shop Feedback UI")]
    public TextMeshProUGUI merchantFeedbackText;

    [Header("Collectible Counters (Keys, Bones, Slime, Hearts)")]
    [SerializeField] private TextMeshProUGUI keyCountText;
    [SerializeField] private TextMeshProUGUI boneCountText;
    [SerializeField] private TextMeshProUGUI slimeCountText;
    [SerializeField] private TextMeshProUGUI heartCountText;

    [Header("Recipe Book Animator")]
    [SerializeField] private Animator bookAnimator;
    [SerializeField] private string magicTriggerName = "magic";

    [Header("Shop Dialogue Messages")]
    [TextArea]
    public string notEnoughResourcesMessage = "Sorry, but the magic recipe book says I need more ingredients to make this for you.";
    public string maxCapacityMessage = "You cannot carry any more of that potion!";
    public string purchaseSuccessMessage = "Pleasure doing business with you! ^-^";

    private int _magicTriggerHash;
    private Coroutine _resetTriggerCoroutine;

    private void Awake()
    {
        _magicTriggerHash = Animator.StringToHash(magicTriggerName);

        if (bookAnimator != null)
        {
            bookAnimator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }
    }

    private void OnEnable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        EnemyCombatTarget.HideAllHealthBars = true;

        if (merchantFeedbackText != null)
        {
            merchantFeedbackText.text = "Select a potion or buff to craft:";
        }

        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent += OnCollectibleChanged;
        }

        RefreshCollectibleCounts();
    }

    private void OnDisable()
    {
        EnemyCombatTarget.HideAllHealthBars = false;
        if (PlayerInventory.Instance != null)
        {
            PlayerInventory.Instance.OnCollectibleChangedEvent -= OnCollectibleChanged;
        }

        if (_resetTriggerCoroutine != null)
        {
            StopCoroutine(_resetTriggerCoroutine);
            _resetTriggerCoroutine = null;
        }

        if (bookAnimator != null)
        {
            bookAnimator.ResetTrigger(_magicTriggerHash);
        }
    }

    private void Update()
    {
        if (Cursor.lockState != CursorLockMode.None || !Cursor.visible)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void OnCollectibleChanged(CollectibleType type, int newAmount)
    {
        RefreshCollectibleCounts();
    }

    public void TryPurchaseItem(MerchantItemData item)
    {
        if (item == null || PlayerInventory.Instance == null) return;
        var inv = PlayerInventory.Instance;

        bool hasEnough = inv.GetCollectibleCount(CollectibleType.Bone) >= item.bonesCost &&
                         inv.GetCollectibleCount(CollectibleType.Slime) >= item.slimeCost &&
                         inv.GetCollectibleCount(CollectibleType.Heart) >= item.heartsCost;

        if (!hasEnough)
        {
            if (merchantFeedbackText != null) merchantFeedbackText.text = notEnoughResourcesMessage;
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.5f);
            return;
        }

        if (!inv.CanCarryMore(item.collectibleType, item.maxCarryLimit))
        {
            if (merchantFeedbackText != null) merchantFeedbackText.text = maxCapacityMessage;
            AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.5f);
            return;
        }

        if (item.bonesCost > 0) inv.ConsumeCollectible(CollectibleType.Bone, item.bonesCost);
        if (item.slimeCost > 0) inv.ConsumeCollectible(CollectibleType.Slime, item.slimeCost);
        if (item.heartsCost > 0) inv.ConsumeCollectible(CollectibleType.Heart, item.heartsCost);
        inv.AddCollectible(item.collectibleType, 1);

        if (AudioManager.Instance != null)
        {
            AudioClip craftSfx = AudioManager.Instance.potionCraftClip != null
                ? AudioManager.Instance.potionCraftClip
                : AudioManager.Instance.potionPickupClip;
            AudioManager.Instance.PlaySFX(craftSfx, 0.85f, randomizePitch: true);
        }

        if (bookAnimator != null)
        {
            bookAnimator.ResetTrigger(_magicTriggerHash);
            bookAnimator.SetTrigger(_magicTriggerHash);

            if (_resetTriggerCoroutine != null) StopCoroutine(_resetTriggerCoroutine);
            _resetTriggerCoroutine = StartCoroutine(ResetMagicTriggerAfterClip());
        }

        if (merchantFeedbackText != null)
        {
            merchantFeedbackText.text = $"{purchaseSuccessMessage} (+1 {item.itemName})";
        }

        RefreshCollectibleCounts();
    }

    private IEnumerator ResetMagicTriggerAfterClip()
    {
        // Wait one unscaled frame for the Animator to transition into the magic state
        yield return null;

        if (bookAnimator != null)
        {
            AnimatorStateInfo stateInfo = bookAnimator.GetCurrentAnimatorStateInfo(0);
            float waitDuration = Mathf.Max(0.1f, stateInfo.length);
            yield return new WaitForSecondsRealtime(waitDuration);

            bookAnimator.ResetTrigger(_magicTriggerHash);
        }

        _resetTriggerCoroutine = null;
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