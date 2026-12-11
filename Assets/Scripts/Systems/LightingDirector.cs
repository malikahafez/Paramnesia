using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace StealthGame
{
    /// <summary>
    /// Sets each room's lighting mood and gives the lights nearest the camera realtime shadows. It creates itself when the
    /// game starts, so no scene needs to contain it and no scene file changes.
    /// Mood (from Resources/LightingMoods), per scene: a fixed manor ambient indoors (or the sky's, scaled), sky
    /// reflections, fog, and fake one-bounce light: each lamp gets a soft shadowless light where its beam lands, shining
    /// back into the room and following the lamp's flicker. Shadows: most decorative point lights have shadows off to keep
    /// big levels fast; the few closest to the camera get them back, fading in and out so nothing pops, so the cost stays
    /// fixed however many lights a level has.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class LightingDirector : MonoBehaviour
    {
        static LightingDirector instance;
        static bool nearbyShadows = true, roomMood = true;

        /// <summary>Switched by Tools/Paramnesia/Graphics in the Editor; also usable from an options menu.</summary>
        public static bool NearbyShadows { get => nearbyShadows; set => nearbyShadows = value; }
        public static bool RoomMood { get => roomMood; set { roomMood = value; if (instance != null) instance.ApplyMood(); } }

        LightingMoods moods;
        readonly List<Light> candidates = new List<Light>();
        readonly Dictionary<Light, bool> managed = new Dictionary<Light, bool>(); // light -> wanted (false = fading out)
        readonly List<Light> scratch = new List<Light>();
        float nextPick;
        int budget;
        Scene moodScene;
        SphericalHarmonicsL2 baseAmbient;
        float baseReflection;
        bool baseFog;
        Color baseFogColor;
        FogMode baseFogMode;
        float baseFogDensity;
        GameObject bounceRoot;
        Light moon;
        float baseMoonIntensity;
        readonly Dictionary<Light, float> baseRanges = new Dictionary<Light, float>();
        Volume gradeVolume;
        ColorAdjustments gradeColor;
        WhiteBalance gradeBalance;
        const float MinShadowLightRange = 3f; // smaller lights are candles sitting inside their holder's mesh: a shadow would black it out
        readonly List<(Light source, Light bounce, float factor)> bounces = new List<(Light, Light, float)>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null) return;
            var go = new GameObject("Lighting Director");
            DontDestroyOnLoad(go);
            go.AddComponent<LightingDirector>();
        }

        void Awake()
        {
            instance = this;
            moods = Resources.Load<LightingMoods>("LightingMoods");
            if (moods == null) moods = LightingMoods.CreateDefault();
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this) instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) { managed.Clear(); candidates.Clear(); bounces.Clear(); baseRanges.Clear(); bounceRoot = null; gradeVolume = null; }
            foreach (var root in scene.GetRootGameObjects())
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                    if ((light.type == LightType.Point || light.type == LightType.Spot) && light.shadows == LightShadows.None
                        && light.range <= moods.maxShadowLightRange && light.range >= MinShadowLightRange
                        && !(light.bakingOutput.isBaked && light.bakingOutput.lightmapBakeType == LightmapBakeType.Baked))
                        candidates.Add(light);
            nextPick = 0f;
            if (mode == LoadSceneMode.Single || scene == SceneManager.GetActiveScene())
            {
                moodScene = scene;
                baseAmbient = RenderSettings.ambientProbe;
                baseReflection = RenderSettings.reflectionIntensity;
                baseFog = RenderSettings.fog; baseFogColor = RenderSettings.fogColor; baseFogMode = RenderSettings.fogMode; baseFogDensity = RenderSettings.fogDensity;
                moon = RenderSettings.sun != null && RenderSettings.sun.gameObject.scene == scene ? RenderSettings.sun : null;
                if (moon == null)
                    foreach (var root in scene.GetRootGameObjects())
                        foreach (var light in root.GetComponentsInChildren<Light>(false))
                            if (light.type == LightType.Directional && light.enabled) { moon = light; break; }
                if (moon != null) baseMoonIntensity = moon.intensity;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var light in root.GetComponentsInChildren<Light>(true))
                        if (light.type == LightType.Point || light.type == LightType.Spot) baseRanges[light] = light.range;
                ApplyMood();
            }
        }

        void ApplyMood()
        {
            if (!moodScene.IsValid()) return;
            var mood = roomMood ? moods.Find(moodScene.name) : null;
            budget = moods.maxShadowedLights;
            var ambient = baseAmbient;
            if (mood != null && mood.fixedAmbient)
            {
                ambient = new SphericalHarmonicsL2();
                ambient.AddAmbientLight(mood.ambientColor.linear * mood.ambientIntensity);
                ambient.AddDirectionalLight(Vector3.down, mood.floorBounce.linear * mood.ambientIntensity, 1f);
            }
            else if (mood != null)
                for (int channel = 0; channel < 3; channel++)
                    for (int i = 0; i < 9; i++)
                        ambient[channel, i] *= mood.ambientScale * mood.ambientTint[channel];
            RenderSettings.ambientProbe = ambient;
            if (moon != null) moon.intensity = mood != null ? baseMoonIntensity * mood.moonScale : baseMoonIntensity;
            foreach (var pair in baseRanges)
                if (pair.Key != null) pair.Key.range = mood != null ? Mathf.Max(pair.Value, mood.lampReach) : pair.Value;
            if (mood != null && bounceRoot == null && (mood.bounceStrength > 0f || mood.moonBounce > 0f || mood.windowGlow > 0f)) CreateFakeGI(mood);
            UpdateBounces();
            RenderSettings.reflectionIntensity = mood != null ? baseReflection * mood.reflectionScale : baseReflection;
            ApplyGrade(mood);
            bool fog = mood != null && mood.fog;
            RenderSettings.fog = fog || baseFog;
            RenderSettings.fogMode = fog ? FogMode.ExponentialSquared : baseFogMode;
            RenderSettings.fogColor = fog ? mood.fogColor : baseFogColor;
            RenderSettings.fogDensity = fog ? mood.fogDensity : baseFogDensity;
            var sceneMood = moods.Find(moodScene.name);
            if (sceneMood != null && sceneMood.shadowedLights >= 0) budget = sceneMood.shadowedLights;
        }

        // One soft light per lamp where its beam lands (spot lights along their beam, point lights straight down). The floor
        // or wall it hits "re-emits" some of the lamp's light back into the room, tinted by that surface. A lamp h metres
        // above a matte floor lights a pool about h wide, which re-emits about albedo x the lamp's intensity whatever h is;
        // the fake light sits h behind the surface so it spreads like that pool instead of making a hot spot.
        const float MoonBackOff = 2f;
        const int MaxBounces = 24;
        readonly RaycastHit[] hits = new RaycastHit[8];

        // Fake global illumination, built once per room: lamp bounce, moon bounce and window glow. All shadowless, so each
        // costs about as much as one small unshadowed light.
        void CreateFakeGI(LightingMoods.SceneMood mood)
        {
            bounceRoot = new GameObject("Bounce Lights");
            SceneManager.MoveGameObjectToScene(bounceRoot, moodScene);
            var room = new Bounds(); bool any = false;
            foreach (var root in moodScene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
                    if (any) room.Encapsulate(r.bounds); else { room = r.bounds; any = true; }
            if (mood.bounceStrength > 0f) CreateLampBounces(mood);
            if (moon != null && any && mood.moonBounce > 0f) CreateMoonBounces(mood, room);
            if (moon != null && any && mood.windowGlow > 0f) CreateWindowGlow(mood, room);
        }

        Light AddFakeLight(string name, Vector3 position, Vector3 facing, float spotAngle, float range, Color color, Light source, float factor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bounceRoot.transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing));
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.spotAngle = spotAngle;
            light.innerSpotAngle = spotAngle * 0.4f;
            light.range = range;
            light.color = color;
            light.shadows = LightShadows.None;
            bounces.Add((source, light, factor));
            return light;
        }

        static Color Normalised(Color c) { float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); return peak > 0f ? c / peak : Color.white; }

        void CreateLampBounces(LightingMoods.SceneMood mood)
        {
            var found = new List<(Light source, Vector3 point, Vector3 normal, Color color, float factor, float backOff)>();
            foreach (var root in moodScene.GetRootGameObjects())
                foreach (var light in root.GetComponentsInChildren<Light>(true))
                {
                    if ((light.type != LightType.Point && light.type != LightType.Spot) || light.range < 3f || light.intensity <= 0f) continue;
                    Vector3 dir = light.type == LightType.Spot ? light.transform.forward : Vector3.down;
                    int count = Physics.RaycastNonAlloc(light.transform.position, dir, hits, light.range, ~0, QueryTriggerInteraction.Ignore);
                    // Skip the lamp's own frame and shade: the first hit at least 0.75 m away is the surface it lights.
                    RaycastHit hit = default; float best = float.MaxValue;
                    for (int i = 0; i < count; i++)
                        if (hits[i].distance >= 0.75f && hits[i].distance < best && hits[i].collider.attachedRigidbody == null) { best = hits[i].distance; hit = hits[i]; }
                    if (best == float.MaxValue) continue;
                    float ratio = best * best / (light.range * light.range);
                    float window = Mathf.Clamp01(1f - ratio * ratio); // URP's range falloff
                    var surface = hit.collider.GetComponent<Renderer>();
                    var material = surface != null ? surface.sharedMaterial : null;
                    Color albedo = material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                    Color color = light.color * albedo * mood.bounceTint;
                    float peak = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
                    float factor = mood.bounceStrength * window * window * peak;
                    if (peak > 0.01f && factor * light.intensity > 0.1f) found.Add((light, hit.point, hit.normal, color / peak, factor, Mathf.Clamp(best, 1f, 6f)));
                }
            // Keep the strongest; a room full of candles doesn't need a bounce per candle.
            found.Sort((a, b) => (b.factor * b.source.intensity).CompareTo(a.factor * a.source.intensity));
            for (int i = 0; i < found.Count && i < MaxBounces; i++)
            {
                var (source, point, normal, color, factor, backOff) = found[i];
                AddFakeLight("Bounce " + source.name, point - normal * backOff, normal, 160f, Mathf.Clamp(source.range, 4f, 12f) + backOff, color, source, factor);
            }
        }

        // Pseudo ray-traced moon bounce: a grid of rays shot along the moonlight finds where it lands indoors (a hit with a
        // ceiling above it came in through a window). Hits are grouped into 3 m patches, and each bright patch re-emits a
        // little moonlight, tinted by the floor, back into the room. About 14k rays for the Ballroom: under 10 ms, once.
        const float MoonRaySpacing = 0.75f, Albedo = 0.3f;
        const int MaxMoonPatches = 8;

        void CreateMoonBounces(LightingMoods.SceneMood mood, Bounds room)
        {
            Vector3 dir = moon.transform.forward;
            Vector3 right = Vector3.Cross(dir, Vector3.up).normalized, up = Vector3.Cross(right, dir);
            float ext = room.extents.magnitude;
            var patches = new Dictionary<Vector3Int, (Vector3 point, Vector3 normal, int hits)>();
            for (float u = -ext; u <= ext; u += MoonRaySpacing)
                for (float v = -ext; v <= ext; v += MoonRaySpacing)
                {
                    var origin = room.center - dir * (ext + 5f) + right * u + up * v;
                    if (!Physics.Raycast(origin, dir, out var hit, ext * 2f + 10f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.attachedRigidbody != null) continue; // characters move; only the room counts
                    if (!Physics.Raycast(hit.point + hit.normal * 0.05f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore)) continue; // open sky: outside
                    var key = Vector3Int.FloorToInt(hit.point / 3f);
                    patches.TryGetValue(key, out var p);
                    patches[key] = (p.point + hit.point, p.normal + hit.normal, p.hits + 1);
                }
            var sorted = new List<(Vector3 point, Vector3 normal, int hits)>(patches.Values);
            sorted.Sort((a, b) => b.hits.CompareTo(a.hits));
            var chosen = new List<Vector3>();
            Color color = Normalised(moon.color * mood.bounceTint);
            foreach (var (sum, normalSum, count) in sorted)
            {
                if (chosen.Count >= MaxMoonPatches || count < 4) break;
                Vector3 point = sum / count, normal = normalSum.normalized;
                bool crowded = false;
                foreach (var c in chosen) if ((c - point).sqrMagnitude < 25f) { crowded = true; break; }
                if (crowded) continue;
                chosen.Add(point);
                // Moonlight caught by the patch (rays x their cross-section) re-emitted as a matte surface: area x albedo / pi.
                float factor = mood.moonBounce * count * MoonRaySpacing * MoonRaySpacing * Albedo / Mathf.PI;
                AddFakeLight("Moon Bounce", point - normal * MoonBackOff, normal, 160f, 10f + MoonBackOff, color, moon, factor);
            }
        }

        // Windows and curtains glow faintly with the night sky: one soft cool light just inside each window group.
        const int MaxWindowGlows = 6;

        void CreateWindowGlow(LightingMoods.SceneMood mood, Bounds room)
        {
            var groups = new List<Bounds>();
            foreach (var root in moodScene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(false))
                {
                    var name = r.name.ToLowerInvariant();
                    if (!name.Contains("window") && !name.Contains("curtain")) continue;
                    int merged = -1;
                    for (int i = 0; i < groups.Count; i++)
                    {
                        var grown = groups[i]; grown.Expand(4f);
                        if (grown.Intersects(r.bounds)) { var g = groups[i]; g.Encapsulate(r.bounds); groups[i] = g; merged = i; break; }
                    }
                    if (merged < 0) groups.Add(r.bounds);
                }
            groups.Sort((a, b) => (b.size.x * b.size.y + b.size.z * b.size.y).CompareTo(a.size.x * a.size.y + a.size.z * a.size.y));
            Color color = Normalised(Color.Lerp(moon.color, Color.white, 0.4f));
            for (int i = 0; i < groups.Count && i < MaxWindowGlows; i++)
            {
                var g = groups[i];
                Vector3 inward = room.center - g.center; inward.y = 0f;
                if (inward.sqrMagnitude < 0.01f) continue;
                inward.Normalize();
                float area = Mathf.Min(Mathf.Max(g.size.x, g.size.z) * g.size.y, 20f);
                AddFakeLight("Window Glow", g.center + inward * 0.8f, inward + Vector3.down * 0.35f, 120f, 12f, color, moon, mood.windowGlow * area * 0.08f);
            }
        }

        // Bounce lights follow their lamp: flicker, switch off with it, and go dark when the mood is turned off.
        void UpdateBounces()
        {
            foreach (var (source, bounce, factor) in bounces)
            {
                if (bounce == null) continue;
                bool on = roomMood && source != null && source.isActiveAndEnabled;
                if (bounce.enabled != on) bounce.enabled = on;
                if (on) bounce.intensity = source.intensity * factor;
            }
        }

        /// <summary>How many fake bounce lights the current room has (for tests).</summary>
        public static int BounceCount => instance == null ? 0 : instance.bounces.Count;

        void Update()
        {
            UpdateBounces();
            if (Time.unscaledTime >= nextPick) { nextPick = Time.unscaledTime + 0.25f; PickShadowedLights(); }
            FadeShadows();
        }

        // The lights whose reach comes closest to the camera get shadows. Lights already shadowed count as a little closer,
        // so two lights at similar distances don't swap back and forth.
        // A per-room colour grade on top of the shared post-processing profile, e.g. to pull a red cast out of the Dining
        // Room without changing the other rooms. Only the values a room sets are overridden.
        void ApplyGrade(LightingMoods.SceneMood mood)
        {
            bool on = mood != null && mood.grade;
            if (on && gradeVolume == null)
            {
                var go = new GameObject("Room Grade");
                SceneManager.MoveGameObjectToScene(go, moodScene);
                gradeVolume = go.AddComponent<Volume>();
                gradeVolume.isGlobal = true;
                gradeVolume.priority = 50f; // above the scene's own volumes
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                gradeColor = profile.Add<ColorAdjustments>();
                gradeBalance = profile.Add<WhiteBalance>();
                gradeVolume.sharedProfile = profile;
            }
            if (gradeVolume == null) return;
            gradeVolume.enabled = on;
            if (!on) return;
            gradeColor.postExposure.Override(mood.exposure);
            gradeColor.saturation.Override(mood.saturation);
            gradeColor.contrast.Override(mood.contrast);
            gradeBalance.temperature.Override(mood.temperature);
        }

        void PickShadowedLights()
        {
            var cam = ActiveCamera();
            int count = nearbyShadows && cam != null ? budget : 0;
            scratch.Clear();
            if (count > 0)
            {
                Vector3 eye = cam.transform.position;
                candidates.RemoveAll(l => l == null);
                foreach (var light in candidates)
                {
                    if (!light.isActiveAndEnabled || light.intensity <= 0f) continue;
                    if (Vector3.Distance(light.transform.position, eye) - light.range > ReachMargin) continue;
                    scratch.Add(light);
                }
                scratch.Sort((a, b) => Score(a, eye).CompareTo(Score(b, eye)));
                if (scratch.Count > count) scratch.RemoveRange(count, scratch.Count - count);
            }
            foreach (var light in scratch)
                if (!managed.ContainsKey(light)) { light.shadowStrength = 0f; light.shadows = LightShadows.Soft; }
            var keys = new List<Light>(managed.Keys);
            foreach (var light in keys) managed[light] = false;
            foreach (var light in scratch) managed[light] = true;
        }

        // Distance from the camera to the edge of the light's reach: 0 when the camera is inside it.
        float Score(Light light, Vector3 eye)
        {
            float gap = Mathf.Max(0f, Vector3.Distance(light.transform.position, eye) - light.range) + light.range * 0.25f;
            return gap * (managed.TryGetValue(light, out bool on) && on ? 0.75f : 1f);
        }

        void FadeShadows()
        {
            if (managed.Count == 0) return;
            float step = Time.unscaledDeltaTime / Mathf.Max(0.01f, moods.fadeSeconds);
            scratch.Clear();
            foreach (var pair in managed)
            {
                var light = pair.Key;
                if (light == null) { scratch.Add(light); continue; }
                light.shadowStrength = Mathf.MoveTowards(light.shadowStrength, pair.Value ? 1f : 0f, step);
                if (!pair.Value && light.shadowStrength <= 0f)
                {
                    light.shadows = LightShadows.None;
                    light.shadowStrength = 1f;
                    scratch.Add(light);
                }
            }
            foreach (var light in scratch) managed.Remove(light);
        }

        // Lights whose reach ends further than this from the camera are too far for their shadows to matter.
        const float ReachMargin = 20f;

        // The main camera, or whichever enabled camera draws on top (cutscene or capture cameras).
        static Camera ActiveCamera()
        {
            var main = Camera.main;
            if (main != null && main.isActiveAndEnabled) return main;
            Camera best = null;
            foreach (var cam in Camera.allCameras)
                if (cam.cameraType == CameraType.Game && (best == null || cam.depth > best.depth)) best = cam;
            return best;
        }

        /// <summary>How many lights currently have budget shadows (for tests and debug overlays).</summary>
        public static int ShadowedCount => instance == null ? 0 : instance.managed.Count;
    }
}
