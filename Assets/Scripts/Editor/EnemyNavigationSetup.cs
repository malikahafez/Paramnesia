using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

namespace StealthGame.Editor
{
    /// <summary>
    /// Gives each level scene its own zombie NavMesh, baked from what the player can walk on (physics colliders), so
    /// zombies roam, chase and attack across the current layout. A zombie standing off the NavMesh does nothing at all,
    /// so rerun this after moving floors, walls or props, or after copying a scene (a copied scene still points at the
    /// original's NavMesh).
    /// </summary>
    public static class EnemyNavigationSetup
    {
        public const string SurfaceName = "Zombie Navigation", BossSurfaceName = "Boss Navigation", BossAgentName = "Boss";
        public const float BossRadius = 1.2f, BossHeight = 4.5f;
        public static readonly string[] LevelScenes =
        {
            "Assets/Scenes/DiningRoom_Scene.unity", "Assets/Scenes/Kitchen_Scene.unity", "Assets/Scenes/Ballroom_Scene.unity",
            "Assets/Scenes/Bedroom_Scene.unity", "Assets/Scenes/Fencedyard_Scene.unity", "Assets/Scenes/Graveyard_Scene.unity",
            "Assets/Scenes/BossArena.unity",
        };
        // The player rig is on NPC and the ghosts on NPC/Merchant: none of them should cut holes in the floor.
        static readonly string[] IgnoredLayers = { "UI", "NPC", "Merchant" };

        [MenuItem("Tools/Paramnesia/Bake Enemy Navigation (Open Scene)")]
        public static void BakeOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            string report = Bake(scene, out int problems);
            EditorSceneManager.SaveScene(scene);
            Log(report, problems);
        }

        [MenuItem("Tools/Paramnesia/Bake Enemy Navigation (All Level Scenes)")]
        public static void BakeAllLevelsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string previous = SceneManager.GetActiveScene().path;
            string report = BakeAllLevels(out int problems);
            if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
            Log(report, problems);
        }

        public static string BakeAllLevels(out int problems)
        {
            var report = new StringBuilder();
            problems = 0;
            foreach (string path in LevelScenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                report.Append(Bake(scene, out int found));
                problems += found;
                EditorSceneManager.SaveScene(scene);
            }
            return report.ToString();
        }

        [MenuItem("Tools/Paramnesia/Check Enemy Navigation (Open Scene)")]
        public static void CheckOpenScene()
        {
            string report = Check(SceneManager.GetActiveScene(), out int problems);
            Log(report, problems);
        }

        /// <summary>
        /// Bakes the scene's zombie NavMesh, plus the boss's wider one when a boss stands in it, each into its own asset
        /// next to the scene; then checks every zombie on its NavMesh.
        /// </summary>
        public static string Bake(Scene scene, out int problems)
        {
            int humanoid = NavMesh.GetSettingsByIndex(0).agentTypeID;
            bool hasBoss = scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<BossBruteAI>(true) != null);
            int boss = hasBoss ? BossAgentType() : int.MinValue;
            var surfaces = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NavMeshSurface>(true)).ToList();
            var zombieSurface = surfaces.FirstOrDefault(s => s.name == SurfaceName)
                ?? surfaces.FirstOrDefault(s => s.agentTypeID == humanoid) ?? surfaces.FirstOrDefault(s => s.agentTypeID != boss);
            var bossSurface = hasBoss ? surfaces.FirstOrDefault(s => s != zombieSurface && s.agentTypeID == boss) : null;
            // Any other surface would stack another NavMesh (often an old copy from another room) on top of these.
            foreach (var extra in surfaces.Where(s => s != zombieSurface && s != bossSurface))
            {
                extra.RemoveData();
                UnityEngine.Object.DestroyImmediate(extra);
            }
            BakeSurface(scene, zombieSurface, SurfaceName, humanoid);
            if (hasBoss) BakeSurface(scene, bossSurface, BossSurfaceName, boss);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            return Check(scene, out problems);
        }

        static void BakeSurface(Scene scene, NavMeshSurface surface, string name, int agentTypeID)
        {
            if (surface == null)
            {
                var go = new GameObject(name);
                SceneManager.MoveGameObjectToScene(go, scene);
                surface = go.AddComponent<NavMeshSurface>();
            }
            surface.name = name;
            // Baked data follows the surface's transform: a moved surface drags its NavMesh away from the floor it was baked on.
            surface.transform.SetParent(null, false);
            surface.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            surface.transform.localScale = Vector3.one;
            surface.agentTypeID = agentTypeID;
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders; // the same ground the player walks on
            surface.layerMask = ~LayerMask.GetMask(IgnoredLayers);
            surface.ignoreNavMeshAgent = true; // the zombies themselves
            surface.defaultArea = 0;
            surface.overrideTileSize = false;
            surface.overrideVoxelSize = false;
            // No height mesh: it rides up over thin props (branches, rails) and lifts zombies 0.7 m into the air there.
            surface.buildHeightMesh = false;
            var existing = surface.navMeshData;
            surface.RemoveData();
            surface.navMeshData = null;
            surface.BuildNavMesh();
            var baked = surface.navMeshData;
            if (baked == null) throw new InvalidOperationException(scene.name + ": the " + name + " bake produced nothing (no colliders to walk on?).");

            // Where the surface's own Bake button saves, so baking from the Inspector later overwrites this same file.
            string folder = scene.path.Substring(0, scene.path.Length - ".unity".Length);
            string path = folder + "/NavMesh-" + name + ".asset";
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(scene.path).Replace('\\', '/'), scene.name);
            var target = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            surface.RemoveData();
            if (target != null)
            {
                // Same file and GUID: anything already pointing at it stays wired.
                EditorUtility.CopySerialized(baked, target);
                UnityEngine.Object.DestroyImmediate(baked);
                EditorUtility.SetDirty(target);
            }
            else
            {
                AssetDatabase.CreateAsset(baked, path);
                target = baked;
            }
            surface.navMeshData = target;
            surface.AddData();
            EditorUtility.SetDirty(surface);
            if (existing != null && existing != target)
                Debug.Log(scene.name + " no longer uses " + AssetDatabase.GetAssetPath(existing) + "; it now has its own " + path + ".");
        }

        /// <summary>
        /// The boss's NavMesh agent type, created (or corrected) in the project's navigation settings: as wide as its body
        /// swings, so its NavMesh keeps it clear of walls, tombs and fences instead of sinking half its bulk into them.
        /// </summary>
        public static int BossAgentType()
        {
            var settingsAsset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").First(a => a != null);
            var so = new SerializedObject(settingsAsset);
            var names = so.FindProperty("m_SettingNames");
            int Find(string wanted)
            {
                for (int i = 0; i < names.arraySize; i++) if (names.GetArrayElementAtIndex(i).stringValue == wanted) return i;
                return -1;
            }
            int index = Find(BossAgentName);
            if (index < 0) index = Find("New Agent"); // an unnamed leftover from the Navigation window
            if (index < 0)
            {
                NavMesh.CreateSettings();
                so.Update();
                index = so.FindProperty("m_Settings").arraySize - 1;
            }
            var entry = so.FindProperty("m_Settings").GetArrayElementAtIndex(index);
            bool changed = names.GetArrayElementAtIndex(index).stringValue != BossAgentName
                || !Mathf.Approximately(entry.FindPropertyRelative("agentRadius").floatValue, BossRadius)
                || !Mathf.Approximately(entry.FindPropertyRelative("agentHeight").floatValue, BossHeight)
                || !Mathf.Approximately(entry.FindPropertyRelative("agentClimb").floatValue, 0.75f)
                || !Mathf.Approximately(entry.FindPropertyRelative("agentSlope").floatValue, 45f);
            if (changed)
            {
                names.GetArrayElementAtIndex(index).stringValue = BossAgentName;
                entry.FindPropertyRelative("agentRadius").floatValue = BossRadius;
                entry.FindPropertyRelative("agentHeight").floatValue = BossHeight;
                entry.FindPropertyRelative("agentClimb").floatValue = 0.75f;
                entry.FindPropertyRelative("agentSlope").floatValue = 45f;
                so.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
            }
            return entry.FindPropertyRelative("agentTypeID").intValue;
        }

        /// <summary>One line per zombie: whether it stands on its NavMesh and whether it can walk to where the player starts.</summary>
        public static string Check(Scene scene, out int problems)
        {
            problems = 0;
            var report = new StringBuilder();
            var triangles = NavMesh.CalculateTriangulation();
            report.AppendLine(scene.name + ": " + triangles.indices.Length / 3 + " NavMesh triangles");
            var player = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.CompareTag("Player"));
            if (player == null) report.AppendLine("  no Player-tagged object");
            var brains = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ZombieBrain>(true));
            foreach (var brain in brains)
            {
                var agent = brain.GetComponent<NavMeshAgent>();
                var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = NavMesh.AllAreas };
                var position = brain.transform.position;
                if (!NavMesh.SamplePosition(position, out var hit, 1f, filter))
                {
                    problems++;
                    report.AppendLine("  PROBLEM " + brain.name + " at " + position + " is off its NavMesh (" + NavMesh.GetSettingsNameFromID(agent.agentTypeID) + "): it will stand still forever");
                    continue;
                }
                string reach = "";
                if (player != null && NavMesh.SamplePosition(player.position, out var playerHit, 2.5f, filter))
                {
                    var path = new NavMeshPath();
                    NavMesh.CalculatePath(hit.position, playerHit.position, filter, path);
                    reach = path.status == NavMeshPathStatus.PathComplete ? ", can reach the player's start" : ", walled off from the player's start";
                }
                int roamable = 0;
                for (int i = 0; i < 16; i++)
                {
                    var offset = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * (brain.roamRadius * (i % 2 == 0 ? 0.5f : 0.9f));
                    if (NavMesh.SamplePosition(hit.position + offset, out _, 1f, filter)) roamable++;
                }
                report.AppendLine("  ok " + brain.name + " (" + brain.GetType().Name + ")" + reach + ", roam area " + roamable * 100 / 16 + "% walkable");
            }
            return report.ToString();
        }

        static void Log(string report, int problems)
        {
            if (problems > 0) Debug.LogWarning("Enemy navigation: " + problems + " problem(s).\n" + report);
            else Debug.Log("Enemy navigation baked and checked.\n" + report);
        }
    }
}
