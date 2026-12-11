using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using StealthGame.Player;

/// <summary>
/// Runtime bootstrap that spawns glowing WeaponPickup pedestals in appropriate campaign scenes
/// whenever the corresponding melee weapon (Sword -> Spear -> Battle Axe) is not yet unlocked.
/// Ensures zero softlocks across all 13 scenes without requiring manual .unity scene edits.
/// </summary>
public class WeaponProgressionBootstrap : MonoBehaviour
{
    private static bool _bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        if (_bootstrapped) return;
        _bootstrapped = true;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        string lower = scene.name.ToLowerInvariant();
        if (lower.Contains("menu") || lower.Contains("loading")) return;

        var runner = new GameObject("WeaponProgressionRunner");
        SceneManager.MoveGameObjectToScene(runner, scene);
        var comp = runner.AddComponent<WeaponProgressionBootstrap>();
        comp.StartCoroutine(comp.InitializeScenePickups(scene));
    }

    private IEnumerator InitializeScenePickups(Scene scene)
    {
        // Let Awake/Start of PlayerStateBridge, PlayerCharacterController, and RoomController complete first.
        yield return null;

        var player = FindFirstObjectByType<PlayerCharacterController>();
        if (player == null || !player.progressiveWeaponUnlocks)
        {
            Destroy(gameObject);
            yield break;
        }

        string lower = scene.name.ToLowerInvariant();

        // Sword is the starter weapon; guarantee it if a test/skip state somehow started locked.
        if (!player.IsWeaponUnlocked(PlayerCharacterController.WeaponType.Sword))
        {
            player.UnlockWeapon(PlayerCharacterController.WeaponType.Sword, true);
        }

        bool needsSpear = !player.IsWeaponUnlocked(PlayerCharacterController.WeaponType.Spear);
        bool needsAxe = !player.IsWeaponUnlocked(PlayerCharacterController.WeaponType.Axe);

        if (lower.Contains("dining") || lower.Contains("kitchen"))
        {
            if (needsSpear)
            {
                EnsurePickupInScene(scene, player, PlayerCharacterController.WeaponType.Spear,
                    new Vector3(0f, 0f, 3.2f), new Color(0.40f, 0.88f, 1.0f));
            }
        }
        else if (lower.Contains("ballroom"))
        {
            if (needsSpear)
            {
                EnsurePickupInScene(scene, player, PlayerCharacterController.WeaponType.Spear,
                    new Vector3(-1.8f, 0f, 2.4f), new Color(0.40f, 0.88f, 1.0f));
            }
            if (needsAxe)
            {
                EnsurePickupInScene(scene, player, PlayerCharacterController.WeaponType.Axe,
                    new Vector3(1.6f, 0f, 2.8f), new Color(1.0f, 0.55f, 0.25f));
            }
        }
        else if (lower.Contains("bedroom") || lower.Contains("level 2") || lower.Contains("graveyard") || lower.Contains("fenced") || lower.Contains("boss"))
        {
            // Safety net: ensure late-game players can never reach Level 2 or the Boss missing Spear or Axe.
            if (needsSpear)
            {
                EnsurePickupInScene(scene, player, PlayerCharacterController.WeaponType.Spear,
                    new Vector3(-1.4f, 0f, 2.2f), new Color(0.40f, 0.88f, 1.0f));
            }
            if (needsAxe)
            {
                EnsurePickupInScene(scene, player, PlayerCharacterController.WeaponType.Axe,
                    new Vector3(1.4f, 0f, 2.2f), new Color(1.0f, 0.55f, 0.25f));
            }
        }

        Destroy(gameObject);
    }

    private static void EnsurePickupInScene(
        Scene scene,
        PlayerCharacterController player,
        PlayerCharacterController.WeaponType weaponType,
        Vector3 localPlayerOffset,
        Color glowColor)
    {
        var existingPickups = FindObjectsByType<WeaponPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < existingPickups.Length; i++)
        {
            if (existingPickups[i] != null && existingPickups[i].gameObject.scene == scene && existingPickups[i].weaponType == weaponType)
            {
                return;
            }
        }

        Vector3 candidate = player.transform.TransformPoint(localPlayerOffset);
        if (NavMesh.SamplePosition(candidate, out NavMeshHit navHit, 4.0f, NavMesh.AllAreas))
        {
            candidate = navHit.position;
        }
        else
        {
            candidate.y = player.transform.position.y;
        }

        // Lift nicely to chest/pedestal height for visibility.
        Vector3 spawnPos = candidate + Vector3.up * 0.95f;

        var pickupGo = new GameObject($"WeaponPickup_{weaponType}");
        SceneManager.MoveGameObjectToScene(pickupGo, scene);
        pickupGo.transform.position = spawnPos;

        var pickup = pickupGo.AddComponent<WeaponPickup>();
        pickup.weaponType = weaponType;
        pickup.autoPickupOnTouch = true;

        BuildVisualForPickup(pickupGo, player, weaponType, glowColor);
        Debug.Log($"[WeaponProgressionBootstrap] Spawned {weaponType} pickup in '{scene.name}' at {spawnPos}");
    }

    private static void BuildVisualForPickup(
        GameObject pickupGo,
        PlayerCharacterController player,
        PlayerCharacterController.WeaponType weaponType,
        Color glowColor)
    {
        int idx = (int)weaponType;
        bool clonedMesh = false;

        if (player.thirdPersonWeapons != null && idx >= 0 && idx < player.thirdPersonWeapons.Length && player.thirdPersonWeapons[idx] != null)
        {
            GameObject source = player.thirdPersonWeapons[idx];
            GameObject visual = Instantiate(source, pickupGo.transform, false);
            visual.name = $"{weaponType}_Model";
            visual.SetActive(true);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = weaponType == PlayerCharacterController.WeaponType.Spear
                ? Quaternion.Euler(25f, 0f, 0f)
                : Quaternion.Euler(20f, 0f, -15f);
            visual.transform.localScale = Vector3.one * 1.35f;

            // Remove weapon trail / colliders so only visual renderers remain.
            foreach (var trail in visual.GetComponentsInChildren<TrailRenderer>(true))
            {
                Destroy(trail.gameObject);
            }
            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
            {
                Destroy(col);
            }
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            clonedMesh = true;
        }

        if (!clonedMesh)
        {
            var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fallback.transform.SetParent(pickupGo.transform, false);
            fallback.transform.localScale = new Vector3(0.28f, 0.75f, 0.28f);
            Destroy(fallback.GetComponent<Collider>());
        }

        var lightObj = new GameObject("PickupGlow");
        lightObj.transform.SetParent(pickupGo.transform, false);
        lightObj.transform.localPosition = Vector3.up * 0.25f;
        var pointLight = lightObj.AddComponent<Light>();
        pointLight.type = LightType.Point;
        pointLight.color = glowColor;
        pointLight.range = 3.6f;
        pointLight.intensity = 2.2f;
    }
}
