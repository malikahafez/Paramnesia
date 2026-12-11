using UnityEngine;
using StealthGame;

/// <summary>
/// Attach to a unique tutorial or story enemy (such as the Level 1 Hub tutorial zombie).
/// Once defeated, records its ID in GameProgressManager so it stays defeated on future visits
/// to the Hub, and resets automatically when starting a New Game.
/// </summary>
public class PersistentTutorialEnemy : MonoBehaviour
{
    [Tooltip("Unique ID saved in GameProgressManager when this enemy is defeated.")]
    [SerializeField] private string enemyPersistenceID = "Level1Hub_TutorialZombie";

    [Tooltip("Optional: Trigger a tutorial (e.g., CollectiblesAndShop) the first time this zombie is defeated.")]
    [SerializeField] private bool triggerTutorialOnDefeat = false;
    [SerializeField] private TutorialID tutorialOnDefeat = TutorialID.CollectiblesAndShop;

    private EnemyCombatTarget _combatTarget;
    private bool _recordedDefeat;

    private void Start()
    {
        // If already defeated earlier in this playthrough, remove immediately before it renders or aggros
        if (GameProgressManager.Instance != null &&
            GameProgressManager.Instance.IsRoomCleared(enemyPersistenceID))
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        _combatTarget = GetComponent<EnemyCombatTarget>();
    }

    private void Update()
    {
        if (_recordedDefeat) return;

        // EnemyCombatTarget may be attached at runtime by PlayerCombat, so grab it lazily if null
        if (_combatTarget == null)
        {
            _combatTarget = GetComponent<EnemyCombatTarget>();
            if (_combatTarget == null) return;
        }

        if (_combatTarget.IsDead)
        {
            _recordedDefeat = true;

            if (GameProgressManager.Instance != null)
            {
                GameProgressManager.Instance.MarkRoomCleared(enemyPersistenceID);
            }

            if (triggerTutorialOnDefeat && TutorialManager.Instance != null)
            {
                TutorialManager.Instance.TriggerTutorial(tutorialOnDefeat);
            }
        }
    }
}