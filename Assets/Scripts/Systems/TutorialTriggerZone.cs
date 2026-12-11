using UnityEngine;

[RequireComponent(typeof(Collider))]
public class TutorialTriggerZone : MonoBehaviour
{
    [SerializeField] private TutorialID tutorialToTrigger;
    [SerializeField] private bool destroyAfterTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        TutorialManager.Instance?.TriggerTutorial(tutorialToTrigger);

        if (destroyAfterTrigger)
        {
            Destroy(gameObject);
        }
    }
}