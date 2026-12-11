using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using StealthGame;
using StealthGame.Player;

/// <summary>
/// Scales enemy health, attack damage, attack cooldowns, movement speed, and detection reach across
/// rooms and acts (Tier I -> Tier V), working alongside player-selected Easy (0.6x) vs. Hard (1.0x)
/// difficulty modes. Runs automatically after scene load so no manual scene wiring is required.
/// </summary>
public class CombatDifficultyProgression : MonoBehaviour
{
    public struct DifficultyTierProfile
    {
        public int TierIndex;
        public string TierName;
        public float HealthMult;
        public float DamageMult;
        public float CooldownMult;
        public float SpeedMult;
        public float VisionBonus;
    }

    public static float CurrentVisionBonus { get; private set; }
    public static int CurrentTierIndex { get; private set; } = 1;
    public static string CurrentTierName { get; private set; } = "Tier I: Mansion Entry";

    private static DifficultyTierProfile _activeProfile;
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
        if (lower.Contains("menu") || lower.Contains("loading"))
        {
            CurrentVisionBonus = 0f;
            return;
        }

        _activeProfile = ResolveProfileForScene(scene.name);
        CurrentTierIndex = _activeProfile.TierIndex;
        CurrentTierName = _activeProfile.TierName;
        CurrentVisionBonus = _activeProfile.VisionBonus;

        var runner = new GameObject("CombatDifficultyRunner");
        SceneManager.MoveGameObjectToScene(runner, scene);
        var comp = runner.AddComponent<CombatDifficultyProgression>();
        comp.StartCoroutine(comp.ApplyWhenSceneReady(scene, _activeProfile));
    }

    public static DifficultyTierProfile ResolveProfileForScene(string sceneName)
    {
        string lower = string.IsNullOrEmpty(sceneName) ? "" : sceneName.ToLowerInvariant();

        if (lower.Contains("boss"))
        {
            return new DifficultyTierProfile
            {
                TierIndex = 5,
                TierName = "Tier V: Boss Domain",
                HealthMult = 1.30f,
                DamageMult = 1.25f,
                CooldownMult = 0.82f,
                SpeedMult = 1.12f,
                VisionBonus = 1.5f
            };
        }

        if (lower.Contains("level 2") || lower.Contains("graveyard") || lower.Contains("fenced"))
        {
            return new DifficultyTierProfile
            {
                TierIndex = 4,
                TierName = "Tier IV: Cemetery Gauntlet",
                HealthMult = 1.25f,
                DamageMult = 1.20f,
                CooldownMult = 0.85f,
                SpeedMult = 1.12f,
                VisionBonus = 1.5f
            };
        }

        if (lower.Contains("bedroom"))
        {
            return new DifficultyTierProfile
            {
                TierIndex = 3,
                TierName = "Tier III: Haunted Wing",
                HealthMult = 1.15f,
                DamageMult = 1.12f,
                CooldownMult = 0.90f,
                SpeedMult = 1.08f,
                VisionBonus = 1.0f
            };
        }

        if (lower.Contains("kitchen") || lower.Contains("ballroom"))
        {
            return new DifficultyTierProfile
            {
                TierIndex = 2,
                TierName = "Tier II: Deeper Mansion",
                HealthMult = 1.10f,
                DamageMult = 1.08f,
                CooldownMult = 0.94f,
                SpeedMult = 1.05f,
                VisionBonus = 0.5f
            };
        }

        return new DifficultyTierProfile
        {
            TierIndex = 1,
            TierName = "Tier I: Mansion Entry",
            HealthMult = 1.00f,
            DamageMult = 1.00f,
            CooldownMult = 1.00f,
            SpeedMult = 1.00f,
            VisionBonus = 0.0f
        };
    }

    private IEnumerator ApplyWhenSceneReady(Scene scene, DifficultyTierProfile profile)
    {
        // Wait 2 frames so PlayerCharacterController.Start() (EnsureSceneEnemiesHaveCombatTargets)
        // and PlayerStateBridge.LateUpdate() (difficulty sync) have already run.
        yield return null;
        yield return null;

        var player = FindFirstObjectByType<PlayerCharacterController>();
        ApplyProfileToSceneEnemies(scene, profile, player);

        if (player != null && profile.TierIndex >= 2)
        {
            string modeLabel = player.difficultyMode == PlayerCharacterController.DifficultyMode.Hard
                ? "Hard Mode (1.0x)"
                : "Easy Mode (0.6x)";
            player.ShowStatusMessage(
                $"{profile.TierName} — {profile.HealthMult:0.00}x Enemy HP | {profile.DamageMult:0.00}x Dmg | {modeLabel}");
        }

        Destroy(gameObject);
    }

    public static void RefreshDifficultyAggression(PlayerCharacterController player)
    {
        if (player == null) return;
        Scene scene = player.gameObject.scene;
        if (!scene.IsValid()) return;

        DifficultyTierProfile profile = ResolveProfileForScene(scene.name);
        ApplyProfileToSceneEnemies(scene, profile, player);
    }

    private static void ApplyProfileToSceneEnemies(
        Scene scene,
        DifficultyTierProfile profile,
        PlayerCharacterController player)
    {
        bool isHard = player != null && player.difficultyMode == PlayerCharacterController.DifficultyMode.Hard;
        float cooldownMult = profile.CooldownMult * (isHard ? 0.90f : 1.0f);

        var targets = FindObjectsByType<EnemyCombatTarget>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        int scaledCount = 0;
        for (int i = 0; i < targets.Length; i++)
        {
            var t = targets[i];
            if (t == null || t.gameObject.scene != scene || t.isBoss) continue;

            t.ApplyDifficultyScaling(profile.HealthMult, profile.DamageMult, cooldownMult, profile.SpeedMult);
            scaledCount++;
        }

        if (profile.VisionBonus > 0.01f)
        {
            bool crouching = player != null && player.IsCrouching;
            float baseRange = crouching ? 5.0f : 10.0f;
            float targetRange = baseRange + profile.VisionBonus * (crouching ? 0.5f : 1.0f);
            var detectors = FindObjectsByType<EnemyDetection>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < detectors.Length; i++)
            {
                if (detectors[i] != null && detectors[i].gameObject.scene == scene)
                {
                    detectors[i].viewRange = targetRange;
                }
            }
        }

        Debug.Log($"[CombatDifficultyProgression] Applied {profile.TierName} ({(isHard ? "Hard" : "Easy")}) to {scaledCount} enemies in '{scene.name}'.");
    }
}
