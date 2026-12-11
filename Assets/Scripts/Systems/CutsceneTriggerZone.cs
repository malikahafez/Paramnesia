using UnityEngine;

[RequireComponent(typeof(Collider))]
public class CutsceneTriggerZone : MonoBehaviour
{
    [SerializeField] private CutsceneID cutsceneToPlay = CutsceneID.BossArenaIntro;
    [SerializeField] private bool destroyAfterTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;

        CutsceneManager.Instance?.PlayCutscene(cutsceneToPlay);

        if (destroyAfterTrigger)
        {
            Destroy(gameObject);
        }
    }
}