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
        // Check if the player collided with it (assuming player has tag "Player")
        if (other.CompareTag("Player"))
        {
            // Add to the inventory manager
            if (PlayerInventory.Instance != null)
            {
                PlayerInventory.Instance.AddCollectible(collectibleType, dropAmount);
            }

            var profile = PlayerCombatAudioProfile.Load();
            if (profile != null)
            {
                AudioClip clip = collectibleType == CollectibleType.Key
                    ? profile.keyPickupClip
                    : (collectibleType == CollectibleType.Potion ? profile.potionPickupClip : profile.itemPickupClip);
                PlayerCombatAudioProfile.Play2D(clip, 0.72f, Random.Range(0.96f, 1.05f));
            }

            // Play pickup effect if assigned
            if (pickupBurst != null)
            {
                pickupBurst.transform.SetParent(null, true);
                pickupBurst.Play(true);
                Destroy(pickupBurst.gameObject, 1.5f);
            }

            // Destroy the pickup object from the world
            Destroy(gameObject);
        }
    }
}