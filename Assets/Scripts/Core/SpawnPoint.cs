using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Where the player appears when arriving in this scene. Put one in front of each door, facing into
/// the room, and set "From Scene" to the scene that door leads to. Example: in Level 1 Hub, the spawn
/// in front of the Kitchen door gets From Scene = "Kitchen_Scene".
/// Tick "Is Default" on one spawn for the start of a run, or when no spawn matches.
/// If a scene has no SpawnPoints, the player stays where the scene places them.
/// </summary>
public class SpawnPoint : MonoBehaviour
{
    [Tooltip("Exact scene name the player arrives FROM to use this spawn, e.g. Kitchen_Scene. Leave empty on a default-only spawn.")]
    public string fromScene;

    [Tooltip("Used for the first scene of a run, or when no spawn matches the previous scene.")]
    public bool isDefault;

    /// <summary>Best spawn in <paramref name="scene"/> for a player arriving from <paramref name="cameFrom"/>, or null.</summary>
    public static SpawnPoint Find(Scene scene, string cameFrom)
    {
        SpawnPoint fallback = null;
        var spawns = FindObjectsByType<SpawnPoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var s in spawns)
        {
            if (s.gameObject.scene != scene) continue;

            if (!string.IsNullOrEmpty(cameFrom) && !string.IsNullOrEmpty(s.fromScene) &&
                string.Equals(s.fromScene.Trim(), cameFrom, System.StringComparison.OrdinalIgnoreCase))
            {
                return s;
            }
            if (s.isDefault && fallback == null) fallback = s;
        }

        if (fallback == null && !string.IsNullOrEmpty(cameFrom) && spawns.Length > 0)
        {
            Debug.LogWarning($"[SpawnPoint] No spawn in '{scene.name}' for arrivals from '{cameFrom}' and no default spawn.");
        }
        return fallback;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = isDefault ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.2f, 0.6f, 1f);
        Vector3 p = transform.position;
        Gizmos.DrawWireSphere(p + Vector3.up * 0.9f, 0.4f);
        Gizmos.DrawLine(p, p + Vector3.up * 1.8f);
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Gizmos.DrawLine(p + Vector3.up * 0.9f, p + Vector3.up * 0.9f + fwd * 1.0f);
    }
}
