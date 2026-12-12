using UnityEngine;
using StealthGame;

public enum EnemyAudioType
{
    StandardZombie, // Uses zombieAlertClip, zombieAttackClip, creatureHitPopClips
    ToxicZombie,    // Uses zombieAlertClip, slimeSplatClip on attack/death, creatureHitPopClips
    Brute           // Uses bruteRoarClip on alert/attack, creatureHitPopClips on hit
}

/// <summary>
/// Attach to any Enemy prefab (Zombie, Toxic, Brute).
/// Automatically plays 3D spatial audio via AudioManager.Play3D / PlayRandom3D
/// on aggro, attack wind-up, taking damage, and death.
/// </summary>
public class ZombieAudioEmitter : MonoBehaviour
{
    [Header("Enemy Audio Profile")]
    [SerializeField] private EnemyAudioType audioType = EnemyAudioType.StandardZombie;

    [Header("Volume & Ambient Groan Timing")]
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.85f;
    [SerializeField] private float idleGroanInterval = 9f; // Set to 0 to disable ambient groans

    [Header("Optional Per-Prefab Clip Overrides")]
    [SerializeField] private AudioClip overrideAlertClip;
    [SerializeField] private AudioClip overrideAttackClip;
    [SerializeField] private AudioClip overrideDeathClip;

    private EnemyCombatTarget _combatTarget;
    private EnemyDetection _detection;

    private int _lastKnownHealth = -1;
    private bool _wasDead;
    private bool _wasWindingUp;
    private bool _wasAlerted;
    private float _nextGroanTime;

    private void Start()
    {
        _combatTarget = GetComponent<EnemyCombatTarget>();
        _detection = GetComponent<EnemyDetection>();

        if (_combatTarget != null)
        {
            _lastKnownHealth = _combatTarget.currentHealth;
        }

        _nextGroanTime = Time.time + Random.Range(2f, Mathf.Max(3f, idleGroanInterval));
    }

    private void Update()
    {
        var audio = AudioManager.Instance;
        if (audio == null) return;

        // Lazily grab EnemyCombatTarget if PlayerCombat attaches it at runtime
        if (_combatTarget == null)
        {
            _combatTarget = GetComponent<EnemyCombatTarget>();
            if (_combatTarget != null) _lastKnownHealth = _combatTarget.currentHealth;
            else return;
        }

        // 1. Death sound (fires once)
        if (_combatTarget.IsDead)
        {
            if (!_wasDead)
            {
                _wasDead = true;
                PlayDeathSFX(audio);
            }
            return;
        }

        // 2. Hurt sound whenever currentHealth drops
        if (_combatTarget.currentHealth < _lastKnownHealth)
        {
            _lastKnownHealth = _combatTarget.currentHealth;
            audio.PlayRandom3D(audio.creatureHitPopClips, transform.position, sfxVolume * 0.9f, randomizePitch: true);
        }
        else if (_combatTarget.currentHealth > _lastKnownHealth)
        {
            _lastKnownHealth = _combatTarget.currentHealth;
        }

        // 3. Attack wind-up sound (fires once per swing)
        if (_combatTarget._isWindingUpAttack && !_wasWindingUp)
        {
            _wasWindingUp = true;
            PlayAttackSFX(audio);
        }
        else if (!_combatTarget._isWindingUpAttack)
        {
            _wasWindingUp = false;
        }

        // 4. Periodic ambient groan while alive (AudioManager.Play3D handles 2m–22m 3D falloff automatically)
        if (idleGroanInterval > 0f && Time.time >= _nextGroanTime)
        {
            _nextGroanTime = Time.time + idleGroanInterval + Random.Range(-2f, 3f);
            PlayAlertSFX(audio, volumeScale: 0.55f);
        }
    }

    /// <summary>
    /// Call from EnemyDetection when the enemy spots the player, or via Animation Events.
    /// </summary>
    public void TriggerAlertSound()
    {
        if (_wasAlerted || AudioManager.Instance == null) return;
        _wasAlerted = true;
        PlayAlertSFX(AudioManager.Instance, volumeScale: 0.9f);
    }

    public void TriggerAttackSound()
    {
        if (AudioManager.Instance == null) return;
        PlayAttackSFX(AudioManager.Instance, volumeScale: 0.95f);
    }

    private void PlayAlertSFX(AudioManager audio, float volumeScale = 0.85f)
    {
        AudioClip clip = overrideAlertClip;
        if (clip == null)
        {
            clip = (audioType == EnemyAudioType.Brute && audio.bruteRoarClip != null)
                ? audio.bruteRoarClip
                : audio.zombieAlertClip;
        }

        audio.Play3D(clip, transform.position, sfxVolume * volumeScale, randomizePitch: true);
    }

    private void PlayAttackSFX(AudioManager audio, float volumeScale = 0.95f)
    {
        AudioClip clip = overrideAttackClip;
        if (clip == null)
        {
            switch (audioType)
            {
                case EnemyAudioType.Brute:
                    clip = audio.bruteRoarClip != null ? audio.bruteRoarClip : audio.zombieAttackClip;
                    break;
                case EnemyAudioType.ToxicZombie:
                    clip = audio.slimeSplatClip != null ? audio.slimeSplatClip : audio.zombieAttackClip;
                    break;
                default:
                    clip = audio.zombieAttackClip;
                    break;
            }
        }

        audio.Play3D(clip, transform.position, sfxVolume * volumeScale, randomizePitch: true);
    }

    private void PlayDeathSFX(AudioManager audio)
    {
        if (overrideDeathClip != null)
        {
            audio.Play3D(overrideDeathClip, transform.position, sfxVolume, randomizePitch: true);
            return;
        }

        if (audioType == EnemyAudioType.ToxicZombie && audio.slimeSplatClip != null)
        {
            audio.Play3D(audio.slimeSplatClip, transform.position, sfxVolume, randomizePitch: true);
        }
        else if (audioType == EnemyAudioType.Brute && audio.bruteRoarClip != null)
        {
            audio.Play3D(audio.bruteRoarClip, transform.position, sfxVolume, randomizePitch: true);
        }
        else
        {
            audio.PlayRandom3D(audio.creatureHitPopClips, transform.position, sfxVolume, randomizePitch: true);
            if (audio.zombieAlertClip != null)
            {
                audio.Play3D(audio.zombieAlertClip, transform.position, sfxVolume * 0.75f, randomizePitch: true);
            }
        }
    }
}