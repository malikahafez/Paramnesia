using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StealthGame.Editor
{
    /// <summary>
    /// Switches under Tools/Paramnesia/Graphics that turn off anti-aliasing, SSAO, post-processing, realtime shadows,
    /// the nearby-light shadows or the per-room lighting mood (see StealthGame.LightingDirector)
    /// in Play mode, for slower PCs and for before/after comparisons. Each choice is stored per machine (EditorPrefs),
    /// so nothing in the project changes and nothing shows up in git; builds always use the project's settings.
    /// Camera settings are changed only on the game's cameras while playing. SSAO lives on the renderer asset, so it is
    /// switched off for the session and switched back on when Play mode ends.
    /// </summary>
    [InitializeOnLoad]
    static class GraphicsToggles
    {
        const string Menu = "Tools/Paramnesia/Graphics/";
        const string AAItem = Menu + "Anti-aliasing (MSAA)", SsaoItem = Menu + "Ambient Occlusion (SSAO)",
            PostItem = Menu + "Post-processing (bloom, tonemapping)", ShadowItem = Menu + "Realtime Shadows",
            NearbyItem = Menu + "Nearby Light Shadows", MoodItem = Menu + "Room Mood (ambient light, fog)";
        const string Prefix = "Paramnesia.Graphics.";
        const string SsaoChangedKey = Prefix + "SsaoSwitchedOff"; // SessionState: survives script reloads mid-play

        struct CameraDefaults { public bool msaa, post, shadows; public AntialiasingMode aa; }
        static readonly Dictionary<Camera, CameraDefaults> defaults = new Dictionary<Camera, CameraDefaults>();

        static bool AA { get => EditorPrefs.GetBool(Prefix + "AA", true); set => EditorPrefs.SetBool(Prefix + "AA", value); }
        static bool Ssao { get => EditorPrefs.GetBool(Prefix + "SSAO", true); set => EditorPrefs.SetBool(Prefix + "SSAO", value); }
        static bool Post { get => EditorPrefs.GetBool(Prefix + "Post", true); set => EditorPrefs.SetBool(Prefix + "Post", value); }
        static bool Shadows { get => EditorPrefs.GetBool(Prefix + "Shadows", true); set => EditorPrefs.SetBool(Prefix + "Shadows", value); }
        static bool Nearby { get => EditorPrefs.GetBool(Prefix + "Nearby", true); set => EditorPrefs.SetBool(Prefix + "Nearby", value); }
        static bool Mood { get => EditorPrefs.GetBool(Prefix + "Mood", true); set => EditorPrefs.SetBool(Prefix + "Mood", value); }

        static GraphicsToggles()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            // A script reload or crash outside Play mode must never leave SSAO switched off in the project.
            if (!EditorApplication.isPlayingOrWillChangePlaymode) RestoreSsao();
            else ApplySsao();
        }

        [MenuItem(AAItem, priority = 200)] static void ToggleAA() { AA = !AA; Refresh(); }
        [MenuItem(SsaoItem, priority = 201)] static void ToggleSsao() { Ssao = !Ssao; Refresh(); }
        [MenuItem(PostItem, priority = 202)] static void TogglePost() { Post = !Post; Refresh(); }
        [MenuItem(ShadowItem, priority = 203)] static void ToggleShadows() { Shadows = !Shadows; Refresh(); }
        [MenuItem(NearbyItem, priority = 204)] static void ToggleNearby() { Nearby = !Nearby; Refresh(); }
        [MenuItem(MoodItem, priority = 205)] static void ToggleMood() { Mood = !Mood; Refresh(); }

        [MenuItem(Menu + "Turn Everything Off (fastest)", priority = 300)]
        static void AllOff() { AA = Ssao = Post = Shadows = Nearby = Mood = false; Refresh(); }

        [MenuItem(Menu + "Reset to Project Settings", priority = 301)]
        static void AllOn() { AA = Ssao = Post = Shadows = Nearby = Mood = true; Refresh(); }

        // Checkmarks are read when the menu opens.
        [MenuItem(AAItem, true)] static bool CheckAA() { UnityEditor.Menu.SetChecked(AAItem, AA); return true; }
        [MenuItem(SsaoItem, true)] static bool CheckSsao() { UnityEditor.Menu.SetChecked(SsaoItem, Ssao); return true; }
        [MenuItem(PostItem, true)] static bool CheckPost() { UnityEditor.Menu.SetChecked(PostItem, Post); return true; }
        [MenuItem(ShadowItem, true)] static bool CheckShadows() { UnityEditor.Menu.SetChecked(ShadowItem, Shadows); return true; }
        [MenuItem(NearbyItem, true)] static bool CheckNearby() { UnityEditor.Menu.SetChecked(NearbyItem, Nearby); return true; }
        [MenuItem(MoodItem, true)] static bool CheckMood() { UnityEditor.Menu.SetChecked(MoodItem, Mood); return true; }

        /// <summary>Short summary for logs and scripts, e.g. "AA on, SSAO off, Post on, Shadows on".</summary>
        public static string Describe() =>
            $"AA {(AA ? "on" : "off")}, SSAO {(Ssao ? "on" : "off")}, Post {(Post ? "on" : "off")}, Shadows {(Shadows ? "on" : "off")}, " +
            $"Nearby shadows {(Nearby ? "on" : "off")}, Mood {(Mood ? "on" : "off")}";

        static void Refresh()
        {
            if (EditorApplication.isPlaying) { ApplySsao(); ApplyLighting(); }
            Debug.Log("[Graphics] " + Describe() + (EditorApplication.isPlaying ? "" : " (applies in Play mode)"));
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredPlayMode) { defaults.Clear(); ApplySsao(); ApplyLighting(); }
            else if (change == PlayModeStateChange.ExitingPlayMode || change == PlayModeStateChange.EnteredEditMode) { RestoreSsao(); defaults.Clear(); }
        }

        // Runs before URP reads the camera's settings for this frame, so a change shows up straight away.
        static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!Application.isPlaying || camera.cameraType != CameraType.Game) return;
            var data = camera.GetUniversalAdditionalCameraData();
            if (!defaults.TryGetValue(camera, out var d))
            {
                d = new CameraDefaults { msaa = camera.allowMSAA, post = data.renderPostProcessing, shadows = data.renderShadows, aa = data.antialiasing };
                defaults[camera] = d;
            }
            camera.allowMSAA = AA && d.msaa;
            data.antialiasing = AA ? d.aa : AntialiasingMode.None;
            data.renderPostProcessing = Post && d.post;
            data.renderShadows = Shadows && d.shadows;
        }

        static void ApplyLighting()
        {
            StealthGame.LightingDirector.NearbyShadows = Nearby;
            StealthGame.LightingDirector.RoomMood = Mood;
        }

        static IEnumerable<ScriptableRendererFeature> SsaoFeatures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData"))
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
                if (data == null) continue;
                foreach (var feature in data.rendererFeatures)
                    if (feature != null && feature.GetType().Name == "ScreenSpaceAmbientOcclusion") yield return feature;
            }
        }

        static void ApplySsao()
        {
            if (Ssao) { RestoreSsao(); return; }
            var switched = new List<string>();
            foreach (var feature in SsaoFeatures())
            {
                if (!feature.isActive) continue; // already off in the project: leave it alone
                feature.SetActive(false);
                switched.Add(GlobalObjectId.GetGlobalObjectIdSlow(feature).ToString());
            }
            if (switched.Count > 0)
            {
                var earlier = SessionState.GetString(SsaoChangedKey, "");
                SessionState.SetString(SsaoChangedKey, string.Join("|", switched) + (earlier.Length > 0 ? "|" + earlier : ""));
            }
        }

        static void RestoreSsao()
        {
            var ids = SessionState.GetString(SsaoChangedKey, "");
            if (ids.Length == 0) return;
            var wanted = new HashSet<string>(ids.Split('|'));
            foreach (var feature in SsaoFeatures())
                if (wanted.Contains(GlobalObjectId.GetGlobalObjectIdSlow(feature).ToString())) feature.SetActive(true);
            SessionState.EraseString(SsaoChangedKey);
        }
    }
}
