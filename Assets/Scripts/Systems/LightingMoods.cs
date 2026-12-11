using System.Collections.Generic;
using UnityEngine;

namespace StealthGame
{
    /// <summary>
    /// Per-scene lighting mood and the nearby-light shadow budget used by <see cref="LightingDirector"/>.
    /// Edit Assets/Resources/LightingMoods to tune a room; values apply in Play mode and in builds.
    /// </summary>
    [CreateAssetMenu(menuName = "Paramnesia/Lighting Moods", fileName = "LightingMoods")]
    public class LightingMoods : ScriptableObject
    {
        [System.Serializable]
        public class SceneMood
        {
            public string sceneName;

            [Header("Ambient")]
            [Tooltip("Use the fixed manor ambient below instead of the scene's sky, so every indoor room starts from the same tone.")]
            public bool fixedAmbient;
            [Tooltip("Base light that reaches everywhere (fixed ambient only).")]
            public Color ambientColor = new Color(0.34f, 0.29f, 0.27f);
            [Tooltip("Extra light from below, as if bounced off the lit floor and rugs onto faces and the undersides of things (fixed ambient only).")]
            public Color floorBounce = new Color(0.30f, 0.20f, 0.12f);
            [Tooltip("Multiplies the fixed ambient and floor bounce, so rooms keep their hue while the whole manor gets brighter or darker together.")]
            [Range(0f, 4f)] public float ambientIntensity = 1f;
            [Tooltip("Multiplies the sky's ambient light when fixed ambient is off.")]
            [Range(0f, 1.5f)] public float ambientScale = 1f;
            [Tooltip("Tints the sky's ambient light when fixed ambient is off.")]
            public Color ambientTint = Color.white;
            [Tooltip("Multiplies sky reflections on surfaces. Indoors the sky should barely show.")]
            [Range(0f, 1f)] public float reflectionScale = 1f;

            [Header("Lamps")]
            [Tooltip("Lamps and candles reaching less than this many metres are stretched to it, so a visible flame lights the table and wall around it instead of only itself. Brightness is unchanged (flicker scripts own it). 0 = leave as placed.")]
            [Range(0f, 8f)] public float lampReach;

            [Header("Bounce light")]
            [Tooltip("Each lamp gets a soft, shadowless light where its beam lands, shining back into the room like light bouncing off the floor or wall. Roughly the surfaces' albedo: 0.2 dark wood, 0.5 pale stone. 0 = off.")]
            [Range(0f, 1f)] public float bounceStrength;
            [Tooltip("Colour the bounced light picks up from the room's surfaces (wood, rugs, wallpaper).")]
            public Color bounceTint = new Color(1f, 0.72f, 0.5f);

            [Header("Moon")]
            [Tooltip("Multiplies the moonlight in this room. Indoors it only gets in through windows, so a little extra makes the window light and its shadows read.")]
            [Range(0f, 3f)] public float moonScale = 1f;
            [Tooltip("Pseudo ray-traced moon bounce: rays along the moonlight find the patches of floor it lights through the windows, and each patch softly lights the room around it. 0 = off.")]
            [Range(0f, 2f)] public float moonBounce;
            [Tooltip("Soft cool light just inside windows and curtains, as if the night sky glows through them. 0 = off.")]
            [Range(0f, 2f)] public float windowGlow;

            [Header("Colour grade")]
            [Tooltip("Adds a room-only grade on top of the shared post-processing profile.")]
            public bool grade;
            [Tooltip("Brightness in stops (0.3 = about 23% brighter).")]
            [Range(-1f, 1f)] public float exposure;
            [Tooltip("Absolute saturation for this room; the shared profile uses +6.")]
            [Range(-50f, 30f)] public float saturation = 6f;
            [Tooltip("Absolute contrast for this room; the shared profile uses +12, which crushes dark interiors to black.")]
            [Range(-30f, 30f)] public float contrast = 12f;
            [Tooltip("White balance: negative is cooler (cancels a warm or red cast), positive is warmer.")]
            [Range(-30f, 30f)] public float temperature;

            [Header("Shadows and fog")]
            [Tooltip("Nearby lights given shadows in this room; -1 uses the default below. Rooms lit by many overlapping lights need more, or each light fills in the others' shadows.")]
            public int shadowedLights = -1;
            public bool fog;
            public Color fogColor = new Color(0.12f, 0.12f, 0.18f);
            [Range(0f, 0.1f)] public float fogDensity = 0.02f;
        }

        public List<SceneMood> scenes = new List<SceneMood>();

        [Header("Nearby-light shadows")]
        [Tooltip("How many point/spot lights near the camera get realtime shadows on top of the ones that always have them.")]
        [Range(0, 16)] public int maxShadowedLights = 6;
        [Tooltip("Lights reaching further than this are skipped: their shadows would redraw most of the level.")]
        public float maxShadowLightRange = 40f;
        [Tooltip("Seconds a shadow takes to fade in or out when a light joins or leaves the budget.")]
        public float fadeSeconds = 0.5f;

        public SceneMood Find(string sceneName)
        {
            foreach (var mood in scenes) if (mood.sceneName == sceneName) return mood;
            return null;
        }

        /// <summary>The tuned defaults, used when the asset is missing and to fill a new asset.</summary>
        public static LightingMoods CreateDefault()
        {
            var moods = CreateInstance<LightingMoods>();
            var night = new Color(0.10f, 0.10f, 0.16f);
            // Manor rooms share one brightness (the ambient colours below have the same luminance, about 0.3) and the same
            // warm-lamps-against-cool-moon contrast, so walking between them feels like one house; each keeps its own hue.
            SceneMood Manor(string name, Color ambient, Color floor)
            {
                var mood = new SceneMood { sceneName = name, fixedAmbient = true, ambientColor = ambient, floorBounce = floor, reflectionScale = 0.35f, lampReach = 4f, bounceStrength = 0.35f, windowGlow = 0.25f };
                moods.scenes.Add(mood);
                return mood;
            }
            // Outdoor lights reach 15-20 m over dense props, so each shadow costs more: 4 instead of 6.
            void Outdoor(string name, float density) => moods.scenes.Add(new SceneMood { sceneName = name, ambientScale = 0.85f, reflectionScale = 1f, fog = true, fogColor = night, fogDensity = density, shadowedLights = 4 });
            Manor("Level 1 Base", new Color(0.34f, 0.30f, 0.28f), new Color(0.30f, 0.20f, 0.12f));
            Manor("Level 1 Hub", new Color(0.34f, 0.30f, 0.28f), new Color(0.30f, 0.20f, 0.12f));
            // The red walls already make the room red; a red ambient on top turned it murky. A near-neutral, slightly stronger
            // ambient, cool light from the windows, a cooler white balance and a touch of exposure keep the red rich but
            // readable without lifting it to the flat look of the old sky ambient.
            var dining = Manor("DiningRoom_Scene", new Color(0.32f, 0.31f, 0.31f), new Color(0.28f, 0.21f, 0.15f));
            dining.windowGlow = 0.6f;
            dining.ambientIntensity = 1.4f;
            dining.grade = true; dining.exposure = 0.3f; dining.contrast = 10f; dining.saturation = -4f; dining.temperature = -8f;
            Manor("Kitchen_Scene", new Color(0.35f, 0.30f, 0.26f), new Color(0.30f, 0.21f, 0.12f));
            // The hall is lit by the moon through its tall windows and curtains as much as by its chandeliers.
            var ballroom = Manor("Ballroom_Scene", new Color(0.28f, 0.29f, 0.36f), new Color(0.30f, 0.22f, 0.14f));
            ballroom.moonScale = 1.6f; ballroom.moonBounce = 1.5f; ballroom.windowGlow = 0.5f;
            ballroom.bounceStrength = 0.25f; // dark wood floor under bright chandeliers
            Manor("Bedroom_Scene", new Color(0.30f, 0.28f, 0.36f), new Color(0.26f, 0.18f, 0.12f)); // cool, lamp-lit corners
            Outdoor("Level 2 Base", 0.018f);
            Outdoor("Graveyard_Scene", 0.022f);
            Outdoor("Fencedyard_Scene", 0.02f);
            Outdoor("BossArena", 0.015f);
            return moods;
        }
    }
}
