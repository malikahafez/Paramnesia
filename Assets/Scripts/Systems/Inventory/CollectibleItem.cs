using UnityEngine;
using StealthGame.Player;

public class CollectibleItem : MonoBehaviour
{
    [Header("Collectible Settings")]
    [SerializeField] private CollectibleType collectibleType;
    [SerializeField] private int dropAmount = 1;

    [Tooltip("Played in place when picked up; outlives the collectible.")]
    [SerializeField] private ParticleSystem pickupBurst;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (PlayerInventory.Instance != null)
            {
                PlayerInventory.Instance.AddCollectible(collectibleType, dropAmount);
            }

            if (AudioManager.Instance != null)
            {
                AudioClip clip = collectibleType == CollectibleType.Key
                    ? AudioManager.Instance.keyPickupClip
                    : (IsPotionType(collectibleType)
                        ? AudioManager.Instance.potionPickupClip
                        : AudioManager.Instance.itemPickupClip);

                AudioManager.Instance.PlaySFX(clip, 0.8f, randomizePitch: true);
            }

            if (pickupBurst != null)
            {
                pickupBurst.transform.SetParent(null, true);
                pickupBurst.Play(true);
                Destroy(pickupBurst.gameObject, 1.5f);
            }

            Destroy(gameObject);
        }
    }

    private bool IsPotionType(CollectibleType type)
    {
        return type == CollectibleType.HealthPotion ||
               type == CollectibleType.AttackPlusPotion ||
               type == CollectibleType.DefensePlusPotion ||
               type == CollectibleType.InvulnerabilityPotion;
    }
}