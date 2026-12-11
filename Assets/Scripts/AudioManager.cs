using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Audio Sources & Mixer Routing")]
    public AudioSource bgmSource; // Output -> MainAudioMixer/Music
    public AudioSource sfxSource; // Output -> MainAudioMixer/SFX
    [Tooltip("Assign your SFX Mixer Group so 3D spatial sounds also obey the Options SFX slider.")]
    public AudioMixerGroup sfxMixerGroup;

    [Header("Background Music (BGM)")]
    public AudioClip mainMenuBGM;
    public AudioClip level1HauntedHouseBGM;
    public AudioClip level2CemeteryBGM;
    public AudioClip bossBattleBGM;

    [Header("Room & Progression Fanfare")]
    public AudioClip victoryClip;              // Assets/Audio/SFXWin.wav
    public AudioClip weaponSwitchClip;         // Assets/Epic Game Hits SFX/Change Weapon.wav
    public AudioClip weaponUnlockFanfareClip;  // Assets/Epic Game Hits SFX/Recharge Energy or Skill UI Sound 7.wav

    [Header("Player Melee & Parry SFX")]
    public AudioClip[] swingWhooshClips;       // Organice Ice Next Page Slide Transition 1 & 2
    public AudioClip[] lightMeleeHitClips;     // Mech Game Item hit 11, 14, 15
    public AudioClip[] heavyMeleeHitClips;     // Play Game Mech Hit 4, Mech Game Item hit 3
    public AudioClip stealthCritHitClip;       // Simulate TrophyOnWinner Impact.wav
    public AudioClip surfaceHitClip;           // Wooden Game Item Hit.wav
    public AudioClip blockRaiseClip;           // DM-CGS-20.wav
    public AudioClip blockImpactClip;          // Animation Block impact2.wav
    public AudioClip perfectParryClip;         // Play Game Mech Hit 3.wav

    [Header("Player Hurt, Death & Locomotion SFX")]
    public AudioClip[] playerHurtClips;        // Mech Game Item hit 10, DM-CGS-35
    public AudioClip playerDeathClip;          // Dedicated player death vocal/SFX
    public AudioClip loseClip;                 // Assets/Audio/SFXLose.wav (Game Over / Lose fanfare)
    public AudioClip jumpClip;                 // DM-CGS-07.wav
    public AudioClip landClip;                 // Player_Land.wav
    public AudioClip[] footstepClips;          // Player_Footstep_01 .. Player_Footstep_10

    [Header("Potions, Pickups & UI SFX")]
    public AudioClip[] potionDrinkClips;       // Recharge Energy1, 2, 3
    public AudioClip potionCraftClip; // Assign potion crafting/bubbling SFX in Inspector
    public AudioClip uiTickClip;               // DM-CGS-01.wav
    public AudioClip itemPickupClip;           // Quick Game Item Pick Up.wav
    public AudioClip keyPickupClip;            // Quick Magic Game Item Pick Up.wav
    public AudioClip potionPickupClip;         // Sweet Tech Game Item Pick Up Sound.wav

    [Header("Enemy 3D Spatial SFX")]
    public AudioClip[] creatureHitPopClips;    // Arcade Creature Hit Pop 3 & 4
    public AudioClip zombieAlertClip;
    public AudioClip zombieAttackClip;
    public AudioClip bruteRoarClip;
    public AudioClip slimeSplatClip;

    // Backwards-compatible read-only aliases (hidden from Inspector, zero duplicate slots)
    public AudioClip uiClickClip => uiTickClip;
    public AudioClip parryClangClip => perfectParryClip;
    public AudioClip potionDrinkClip => PickRandom(potionDrinkClips);
    public AudioClip playerHurtClip => PickRandom(playerHurtClips);
    public AudioClip[] weaponSwingClips => swingWhooshClips;
    public AudioClip[] weaponHitClips => lightMeleeHitClips;
    public AudioClip[] footstepAudioClips => footstepClips;
    public AudioClip landingAudioClip => landClip;
    public AudioClip jumpAudioClip => jumpClip;
    public AudioClip weaponSwitchAudioClip => weaponSwitchClip;
    public AudioClip surfaceHitAudioClip => surfaceHitClip;
    public AudioClip playerDeathAudioClip => playerDeathClip;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (sfxMixerGroup == null && sfxSource != null)
            {
                sfxMixerGroup = sfxSource.outputAudioMixerGroup;
            }
        }
        else
        {
            Destroy(gameObject);
        }
    }
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    private void Start()
    {
        // Play initial BGM for whichever scene you start Play Mode in
        PlayBGMForScene(SceneManager.GetActiveScene().name);
    }
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlayBGMForScene(scene.name);
    }
    public void PlayBGMForScene(string sceneName)
    {
        string lower = sceneName.ToLowerInvariant();

        if (lower.Contains("menu"))
        {
            PlayBGM(mainMenuBGM);
        }
        else if (lower.Contains("level2") || lower.Contains("cemetery"))
        {
            PlayBGM(level2CemeteryBGM);
        }
        else if (lower.Contains("boss"))
        {
            PlayBGM(bossBattleBGM);
        }
        else if (lower.Contains("level1") || lower.Contains("hub") || lower.Contains("haunted") || lower.Contains("room"))
        {
            PlayBGM(level1HauntedHouseBGM);
        }
    }
    public void PlayBGM(AudioClip clip)
    {
        if (bgmSource == null || clip == null) return;
        if (bgmSource.clip == clip && bgmSource.isPlaying) return;

        bgmSource.clip = clip;
        bgmSource.loop = true;
        bgmSource.Play();
    }
    public void PlayUIClick()
    {
        PlaySFX(uiTickClip, 0.75f);
    }

    public void PlaySFX(AudioClip clip, float volumeScale = 1f, bool randomizePitch = false)
    {
        if (sfxSource == null || clip == null) return;
        sfxSource.pitch = randomizePitch ? Random.Range(0.94f, 1.06f) : 1f;
        sfxSource.PlayOneShot(clip, volumeScale);
    }

    public void PlayRandomSFX(AudioClip[] clips, float volumeScale = 1f, bool randomizePitch = true)
    {
        AudioClip chosen = PickRandom(clips);
        if (chosen != null)
        {
            PlaySFX(chosen, volumeScale, randomizePitch);
        }
    }

    public void PlaySFXWithPitch(AudioClip clip, float volumeScale, float basePitch, float pitchVariance = 0.05f)
    {
        if (sfxSource == null || clip == null) return;
        float variance = pitchVariance > 0f ? Random.Range(-pitchVariance, pitchVariance) : 0f;
        sfxSource.pitch = Mathf.Clamp(basePitch + variance, 0.55f, 1.5f);
        sfxSource.PlayOneShot(clip, volumeScale);
    }

    public void PlayRandomSFXWithPitch(AudioClip[] clips, float volumeScale, float basePitch, float pitchVariance = 0.05f)
    {
        AudioClip chosen = PickRandom(clips);
        if (chosen != null)
        {
            PlaySFXWithPitch(chosen, volumeScale, basePitch, pitchVariance);
        }
    }
    /// <summary>
    /// Plays both the dedicated player death SFX and the lose fanfare simultaneously.
    /// </summary>
    public void PlayPlayerDeathSound(float deathVolume = 0.85f, float loseVolume = 0.85f)
    {
        if (playerDeathClip != null)
        {
            PlaySFX(playerDeathClip, deathVolume);
        }

        if (loseClip != null)
        {
            PlaySFX(loseClip, loseVolume);
        }
    }
    /// <summary>
    /// Plays a 3D spatial SFX at a world position routed through the SFX Mixer Group.
    /// </summary>
    public void Play3D(AudioClip clip, Vector3 worldPos, float volumeScale = 1f, bool randomizePitch = true)
    {
        if (clip == null) return;

        GameObject tempObj = new GameObject($"SFX_3D_{clip.name}");
        tempObj.transform.position = worldPos;

        AudioSource src = tempObj.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = volumeScale;
        src.pitch = randomizePitch ? Random.Range(0.94f, 1.06f) : 1f;
        src.spatialBlend = 1.0f;
        src.minDistance = 2.0f;
        src.maxDistance = 22.0f;
        src.rolloffMode = AudioRolloffMode.Linear;
        if (sfxMixerGroup != null)
        {
            src.outputAudioMixerGroup = sfxMixerGroup;
        }

        src.Play();
        Destroy(tempObj, clip.length / Mathf.Max(0.1f, src.pitch) + 0.1f);
    }

    public void PlayRandom3D(AudioClip[] clips, Vector3 worldPos, float volumeScale = 1f, bool randomizePitch = true)
    {
        AudioClip chosen = PickRandom(clips);
        if (chosen != null)
        {
            Play3D(chosen, worldPos, volumeScale, randomizePitch);
        }
    }

    public static AudioClip PickRandom(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }
}