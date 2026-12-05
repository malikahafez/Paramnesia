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

            var profile = PlayerCombatAudioProfile.Load();
            if (profile != null)
            {
                AudioClip clip;
                if (collectibleType == CollectibleType.Key)
                {
                    clip = profile.keyPickupClip;
                }
                else if (IsPotionType(collectibleType))
                {
                    clip = profile.potionPickupClip;
                }
                else
                {
                    clip = profile.itemPickupClip;
                }

                PlayerCombatAudioProfile.Play2D(clip, 0.72f, Random.Range(0.96f, 1.05f));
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