using UnityEngine;

namespace StealthGame.Player
{
    /// <summary>
    /// Central runtime asset and SFX profile loaded from Resources/PlayerCombatAudioProfile.
    /// Ensures every scene (Level 1 Base, Kitchen, Dining Room, Main Menu) automatically shares
    /// the latest AnimatorController, weapon prefabs/materials, 1st-person arm mesh, and SFX.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerCombatAudioProfile", menuName = "Paramnesia/Player Combat & Audio Profile")]
    public class PlayerCombatAudioProfile : ScriptableObject
    {
        private static PlayerCombatAudioProfile _cached;

        [Header("Player Rig, Weapons & Animation")]
        public RuntimeAnimatorController animatorController;
        public Mesh fpRightArmMesh;
        public GameObject[] weaponPrefabs = new GameObject[3];
        public Material steelMaterial;
        public Material woodMaterial;

        [Header("Weapon Swings & Switching")]
        public AudioClip[] swingWhooshClips;
        public AudioClip weaponSwitchClip;
        public AudioClip[] lightMeleeHitClips;
        public AudioClip[] heavyMeleeHitClips;
        public AudioClip stealthCritHitClip;
        public AudioClip surfaceHitClip;

        [Header("Parry, Block, Hurt & Death")]
        public AudioClip blockRaiseClip;
        public AudioClip blockImpactClip;
        public AudioClip perfectParryClip;
        public AudioClip[] playerHurtClips;
        public AudioClip playerDeathClip;
        public AudioClip victoryClip;

        [Header("Movement, Potions, Pickups & UI")]
        public AudioClip jumpClip;
        public AudioClip landClip;
        public AudioClip[] footstepClips;
        public AudioClip[] potionDrinkClips;
        public AudioClip uiTickClip;
        public AudioClip itemPickupClip;
        public AudioClip keyPickupClip;
        public AudioClip potionPickupClip;
        public AudioClip weaponUnlockFanfareClip;
        public AudioClip[] creatureHitPopClips;

        public static PlayerCombatAudioProfile Load()
        {
            if (_cached == null)
            {
                _cached = Resources.Load<PlayerCombatAudioProfile>("PlayerCombatAudioProfile");
            }
            return _cached;
        }

        public static void ClearCache()
        {
            _cached = null;
        }

        public static void Play2D(AudioClip clip, float volume = 0.7f, float pitch = 1.0f)
        {
            if (clip == null) return;
            PlayInternal(clip, Vector3.zero, 0f, volume, pitch);
        }

        public static void Play3D(AudioClip clip, Vector3 pos, float volume = 0.8f, float pitch = 1.0f)
        {
            if (clip == null) return;
            PlayInternal(clip, pos, 0.75f, volume, pitch);
        }

        public static AudioClip PickRandom(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            int idx = Random.Range(0, clips.Length);
            return clips[idx];
        }

        private static void PlayInternal(AudioClip clip, Vector3 pos, float spatialBlend, float volume, float pitch)
        {
            var go = new GameObject("OneShotSFX");
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.spatialBlend = spatialBlend;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = Mathf.Clamp(pitch, 0.2f, 2.5f);
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 2.0f;
            src.maxDistance = 22.0f;
            src.Play();
            Object.Destroy(go, clip.length / Mathf.Max(0.2f, src.pitch) + 0.1f);
        }
    }
}
