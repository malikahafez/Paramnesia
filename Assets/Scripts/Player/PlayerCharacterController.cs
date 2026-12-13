using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using StarterAssets;
using GanzSe;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace StealthGame.Player
{
    /// <summary>
    /// Controls the 3D Player Character, Mixamo Humanoid Animations (Idle, Walk, Run, Jump, Crouch Idle,
    /// Crouch Walk, and Weapon-Specific Melee Attacks for Sword, Spear, and Axe), Attack Cooldown & Input
    /// Buffer, Weapon Placement in the Right Hand, and 1st/3rd-Person Camera Positioning.
    /// UI and Audio are decoupled and driven via Inspector-assigned managers (AudioManager & GameplayHUDController).
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerCharacterController : MonoBehaviour
    {
        public enum WeaponType { Sword = 0, Spear = 1, Axe = 2 }
        public enum DifficultyMode { Easy = 0, Hard = 1 }
        public enum PotionBuffType { Health = 0, AttackPlus = 1, DefensePlus = 2, Invulnerability = 3 }

        private const string DifficultyPlayerPrefKey = "Paramnesia_Difficulty";

        public static DifficultyMode CurrentDifficulty
        {
            get => (DifficultyMode)PlayerPrefs.GetInt(DifficultyPlayerPrefKey, (int)DifficultyMode.Easy);
            set
            {
                PlayerPrefs.SetInt(DifficultyPlayerPrefKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        [Header("Difficulty Mode (Easy = 0.6x Enemy Dmg, Parry/Block & Stealth Backstab | Hard = 1.0x Dmg)")]
        public DifficultyMode difficultyMode = DifficultyMode.Easy;

        [Header("Setup Version (Auto-Managed)")]
        public int setupVersion = 0;

        [Header("References")]
        public FirstPersonController firstPersonController;
        public CharacterController characterController;
        public StarterAssetsInputs starterInputs;
        public Animator characterAnimator;
        public Transform characterModelRoot;
        public ModularHeroController modularHeroController;
        public Transform cameraRoot;
        public Camera mainCamera;
        public CinemachineThirdPersonFollow followCameraComponent;

        [Header("Player Health")]
        public int maxHealth = 100;
        public int currentHealth = 100;

        [Header("Weapons (1 = Sword, 2 = Spear, 3 = Axe)")]
        public WeaponType equippedWeapon = WeaponType.Sword;
        [Tooltip("When enabled, weapons must be unlocked via WeaponPickup in rooms before switching to them.")]
        public bool progressiveWeaponUnlocks = false;
        public bool[] unlockedWeapons = new bool[] { true, true, true };
        [Tooltip("Weapon socket attached to the 3D humanoid's right hand palm.")]
        public Transform rightHandWeaponSocket;
        [Tooltip("Weapons attached to the character's right hand (used in both 1st-person and 3rd-person).")]
        public GameObject[] thirdPersonWeapons = new GameObject[3];
        [Tooltip("Legacy FP weapon array (kept disabled so the real hand-held weapon is used).")]
        public GameObject[] firstPersonWeapons = new GameObject[3];
        public Transform firstPersonWeaponPivot;

        [Header("First-Person & Third-Person Character Meshes")]
        public SkinnedMeshRenderer bodySkinnedMeshRenderer;
        public Mesh fullBodyMesh;
        public Mesh firstPersonRightArmMesh;

        [Header("Movement & Crouch Settings (Walk, Run, Jump, Crouch)")]
        public float normalWalkSpeed = 4.0f;
        public float normalSprintSpeed = 6.0f;
        public float crouchMoveSpeed = 2.0f;
        public float standingHeight = 2.0f;
        public float crouchingHeight = 1.2f;
        public float standingCameraY = 1.50f;
        public float crouchingCameraY = 0.90f;
        public float crouchTransitionSpeed = 10.0f;
        public Vector3 standingDetectionOffset = new Vector3(0f, 1.0f, 0f);
        public Vector3 crouchingDetectionOffset = new Vector3(0f, 0.45f, 0f);

        [Header("Melee Combat, Multi-Hit Combos & Parry/Block (Easy Mode)")]
        public float swordAttackRange = 2.2f;
        public float spearAttackRange = 3.2f;
        public float spearWhirlwindRadius = 2.8f;
        public float axeAttackRange = 2.5f;
        public float attackRadius = 1.0f;
        public int[] swordComboDamage = new int[] { 30, 35, 40 };
        public int[] spearComboDamage = new int[] { 25, 25, 45 };
        public int[] axeComboDamage = new int[] { 65, 85 };
        public int swordDamage = 30;
        public int spearDamage = 25;
        public int axeDamage = 65;
        [Tooltip("Time window after a swing finishes before the combo counter resets back to Hit 1.")]
        public float comboResetWindow = 1.40f;
        [Tooltip("Perfect Parry window in seconds from pressing RMB in Easy Mode (0 dmg + 1.8s enemy stagger).")]
        public float perfectParryWindow = 0.30f;
        [Tooltip("Minimum recovery pause after an attack finishes before the next attack can start (prevents spam).")]
        public float attackCooldownBuffer = 0.16f;
        [Tooltip("If the player presses attack slightly before cooldown ends, buffer 1 attack within this window.")]
        public float attackInputBufferWindow = 0.28f;
        public LayerMask enemyHitLayers = ~0;

        [Header("Potions & Powerups (Tab = Cycle Slot, R / H = Use Active Potion)")]
        public PotionBuffType selectedPotion = PotionBuffType.Health;
        public int[] potionCounts = new int[] { 2, 1, 1, 1 };

        [Header("Camera View Mode & Pan/Tilt Limits (Press V to Toggle)")]
        public bool isThirdPersonView = false;
        public float thirdPersonCameraDistance = 2.25f;
        public Vector3 thirdPersonShoulderOffset = new Vector3(0.48f, 0.16f, 0f);
        public float firstPersonTopClamp = 70.0f;
        public float firstPersonBottomClamp = -65.0f;
        public float thirdPersonTopClamp = 50.0f;
        public float thirdPersonBottomClamp = -38.0f;

        [Header("Audio Volume Settings")]
        [Range(0f, 1f)] public float footstepVolume = 0.5f;

        // Public Read-Only Properties for GameplayHUDController (Inspector-driven Canvas UI)
        public bool IsDead { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsAttacking { get; private set; }
        public bool IsBlocking { get; private set; }
        public bool IsInParryWindow => difficultyMode == DifficultyMode.Easy && _parryWindowTimer > 0f;
        public int CurrentComboStep => _currentComboStep;
        public float CurrentHealth => currentHealth;
        public float MaxHealth => maxHealth;
        public string CurrentWeaponName => equippedWeapon.ToString();
        public string SelectedPotionName => GetPotionDisplayName(selectedPotion);
        public float DamageFlashRatio => Mathf.Clamp01(_damageFlashTimer / 0.30f);
        public float DeathFadeRatio => IsDead ? Mathf.Clamp01(_deathTimer * 0.85f) : 0f;
        public bool ShowDeathMenu => IsDead && _deathTimer > 0.65f;
        public bool IsStealthBackstabReady => difficultyMode == DifficultyMode.Easy && IsCrouching && IsStealthBackstabTargetInFront();
        public string LastHitMessage { get; private set; } = "";
        public bool HasRecentHitMessage => !string.IsNullOrEmpty(LastHitMessage) && (Time.time - _lastHitMessageTime < 2.6f);

        public string ActiveBuffStatusText
        {
            get
            {
                string buffStr = "";
                if (_invulnerabilityBuffTimer > 0f) buffStr += $"[INVULN {_invulnerabilityBuffTimer:0.0}s] ";
                if (_attackBuffTimer > 0f) buffStr += $"[ATK+50% {_attackBuffTimer:0.0}s] ";
                if (_defenseBuffTimer > 0f) buffStr += $"[DEF+50% {_defenseBuffTimer:0.0}s]";
                return buffStr.Trim();
            }
        }

        private float _lastHitMessageTime;
        private float _deathTimer;
        private bool _wasThirdPersonBeforeDeath;
        private Vector3 _checkpointPos;
        private Quaternion _checkpointRot;
        private float _shakeTimer;
        private float _shakeDuration = 0.2f;
        private float _shakeIntensity;
        private bool _hasEquippedOnce;

        private float _animationBlend;
        private float _moveXBlend;
        private float _moveZBlend;
        private float _currentHeight;
        private float _currentCameraY;
        private float _crouchWeight;

        private float _attackTimer;
        private float _attackDuration;
        private float _attackCooldownTimer;
        private float _bufferedAttackTimer;
        private bool _hasTriggeredHitThisSwing;
        private int _currentComboStep = 0;
        private float _comboResetTimer;
        private bool _isWhirlwindSpinning;

        private float _parryWindowTimer;
        private float _parryAnimTimer;
        private float _blockBlendWeight;
        private float _fpWallPushback;
        private float _attackBuffTimer;
        private float _defenseBuffTimer;
        private float _invulnerabilityBuffTimer;
        private float _damageFlashTimer;

        private bool _wasGrounded = true;
        private float _stepCycleTimer;
        private int _liveReloadVersion = 0;
        private const int CurrentLiveReloadVersion = 17;
        private bool _hasAuthoredArmedAnims;

        private readonly TrailRenderer[] _weaponTrails = new TrailRenderer[3];
        private static Material _sharedTrailMaterial;

        // First-Person right-hand weapon ready poses per weapon type (Sword, Spear, Axe)
        private readonly Vector3 _fpSwordBaseLocalPos = new Vector3(0.32f, -0.27f, 0.52f);
        private readonly Quaternion _fpSwordBaseLocalRot = Quaternion.Euler(18f, -10f, -6f);
        private readonly Vector3 _fpSpearBaseLocalPos = new Vector3(0.34f, -0.29f, 0.48f);
        private readonly Quaternion _fpSpearBaseLocalRot = Quaternion.Euler(36f, -8f, -4f);
        private readonly Vector3 _fpAxeBaseLocalPos = new Vector3(0.32f, -0.26f, 0.50f);
        private readonly Quaternion _fpAxeBaseLocalRot = Quaternion.Euler(16f, -12f, -6f);

        // First-Person procedural bob & look sway state
        private float _fpBobBlend;
        private float _fpBobPhase;
        private Vector3 _fpSwayOffset;
        private Vector3 _fpSwayAngles;
        private float _lastCamYaw;
        private float _lastCamPitch;
        private bool _camAnglesInitialized;

        // Animator parameter hashes
        private int _animIDSpeed;
        private int _animIDMoveX;
        private int _animIDMoveZ;
        private int _animIDGrounded;
        private int _animIDJump;
        private int _animIDFreeFall;
        private int _animIDMotionSpeed;
        private int _animIDIsCrouching;
        private int _animIDWeaponType;
        private int _animIDComboStep;
        private int _animIDIsBlocking;
        private int _animIDParry;
        private int _animIDAttack;
        private int _animIDFullBodyAttack;
        private int _animIDHit;
        private int _animIDHitIndex;
        private int _animIDDeath;
        private int _animIDDeathIndex;

        // Cached humanoid bones
        private Transform _hipsBone;
        private Transform _spineBone;
        private Transform _chestBone;
        private Transform _neckBone;
        private Transform _headBone;
        private Transform _rightUpperArmBone;
        private Transform _rightLowerArmBone;
        private Transform _rightHandBone;
        private Transform _leftUpperArmBone;
        private Transform _leftLowerArmBone;
        private Transform _leftHandBone;
        private Transform _leftUpperLegBone;
        private Transform _leftLowerLegBone;
        private Transform _rightUpperLegBone;
        private Transform _rightLowerLegBone;
        private readonly List<Transform> _rightFingerBones = new List<Transform>();
        private readonly List<Transform> _rightThumbBones = new List<Transform>();
        private readonly List<Transform> _leftFingerBones = new List<Transform>();

        private float _tpCarryPoseWeight = 1f;
        private Vector3 _lastPlanarPosition;
        private bool _hasLastPlanarPosition;
        private float _hitstopRemaining;
        private float _hitstopTargetScale = 0.08f;
        private bool _hitstopActive;

        private void Awake()
        {
            if (firstPersonController == null) firstPersonController = GetComponent<FirstPersonController>();
            if (characterController == null) characterController = GetComponent<CharacterController>();
            if (starterInputs == null) starterInputs = GetComponent<StarterAssetsInputs>();
            if (cameraRoot == null && firstPersonController != null && firstPersonController.CinemachineCameraTarget != null)
                cameraRoot = firstPersonController.CinemachineCameraTarget.transform;
            if (characterAnimator == null) characterAnimator = GetComponentInChildren<Animator>();
            if (characterAnimator != null) characterAnimator.applyRootMotion = false;
            if (modularHeroController == null) modularHeroController = GetComponentInChildren<ModularHeroController>();
            if (mainCamera == null) mainCamera = Camera.main;
            if (followCameraComponent == null)
            {
                var followCamObj = GameObject.Find("PlayerFollowCamera");
                if (followCamObj != null) followCameraComponent = followCamObj.GetComponent<CinemachineThirdPersonFollow>();
            }

            if (characterAnimator != null && characterAnimator.GetComponent<PlayerAnimationEventReceiver>() == null)
            {
                var receiver = characterAnimator.gameObject.AddComponent<PlayerAnimationEventReceiver>();
                receiver.owner = this;
            }

            if (PlayerPrefs.HasKey(DifficultyPlayerPrefKey))
            {
                difficultyMode = CurrentDifficulty;
            }
            else
            {
                CurrentDifficulty = difficultyMode;
            }

            crouchMoveSpeed = 2.0f;
            swordAttackRange = 2.2f;
            spearAttackRange = 3.2f;
            axeAttackRange = 2.5f;
            perfectParryWindow = 0.30f;

            if (swordComboDamage == null || swordComboDamage.Length < 3) swordComboDamage = new int[] { 30, 35, 40 };
            if (spearComboDamage == null || spearComboDamage.Length < 3) spearComboDamage = new int[] { 25, 25, 45 };
            if (axeComboDamage == null || axeComboDamage.Length < 2) axeComboDamage = new int[] { 65, 85 };
            if (potionCounts == null || potionCounts.Length < 4) potionCounts = new int[] { 2, 1, 1, 1 };

            if (firstPersonController != null)
            {
                firstPersonController.JumpHeight = 1.35f;
            }

            AssignAnimatorHashes();
            CacheHumanoidBones();
        }

        public void SetDifficulty(DifficultyMode mode)
        {
            difficultyMode = mode;
            CurrentDifficulty = mode;
            if (mode == DifficultyMode.Hard)
            {
                IsBlocking = false;
                _parryWindowTimer = 0f;
            }

            CombatDifficultyProgression.RefreshDifficultyAggression(this);

            LastHitMessage = mode == DifficultyMode.Easy
                ? "Difficulty: EASY MODE (0.6x Enemy Dmg | RMB Parry/Block | Crouch Stealth Backstab)"
                : "Difficulty: HARD MODE (1.0x Enemy Dmg | No Parry/Block | No Stealth One-Shot)";
            _lastHitMessageTime = Time.time;
        }

        private void Start()
        {
            currentHealth = maxHealth;
            _currentHeight = standingHeight;
            _currentCameraY = standingCameraY;
            _checkpointPos = transform.position;
            _checkpointRot = transform.rotation;
            _lastPlanarPosition = transform.position;
            _hasLastPlanarPosition = true;
            // Inside Start(), right after: if (characterAnimator != null) characterAnimator.applyRootMotion = false;
            if (characterAnimator != null)
            {
                characterAnimator.applyRootMotion = false;
                characterAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            AssignAnimatorHashes();

            if (mainCamera != null && mainCamera.nearClipPlane > 0.05f)
            {
                mainCamera.nearClipPlane = 0.04f;
            }

            RemoveAnyLeftoverShield();
            ClearStaticAndColliders(firstPersonWeapons);
            ClearStaticAndColliders(thirdPersonWeapons);
            EnsureFirstPersonArmMeshReady();
            EnsureRuntimeWeaponPlacement();
            EnsureWeaponSwingTrails();
            EnsureSceneEnemiesHaveCombatTargets();

            if (firstPersonWeaponPivot != null)
            {
                firstPersonWeaponPivot.gameObject.SetActive(false);
            }

            EquipWeapon(equippedWeapon);
            _hasEquippedOnce = true;
            ApplyCameraViewMode();
        }

        public void SetCheckpoint(Vector3 pos, Quaternion rot)
        {
            _checkpointPos = pos;
            _checkpointRot = rot;
            LastHitMessage = "Checkpoint Saved!";
            _lastHitMessageTime = Time.time;
        }

        public void ShowStatusMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            LastHitMessage = message;
            _lastHitMessageTime = Time.time;
        }

        public bool IsWeaponUnlocked(WeaponType w)
        {
            if (!progressiveWeaponUnlocks) return true;
            if (unlockedWeapons == null || unlockedWeapons.Length < 3) return true;
            return unlockedWeapons[(int)w];
        }

        public void UnlockWeapon(WeaponType w, bool autoEquip = true)
        {
            if (unlockedWeapons == null || unlockedWeapons.Length < 3)
            {
                unlockedWeapons = new bool[] { true, false, false };
            }

            unlockedWeapons[(int)w] = true;
            if (autoEquip)
            {
                EquipWeapon(w);
            }

            if (GameProgressManager.Instance != null)
            {
                GameProgressManager.Instance.SavePlayerState(currentHealth, maxHealth, (int)equippedWeapon, unlockedWeapons);
            }

            LastHitMessage = $"Unlocked & Equipped {w}!";
            _lastHitMessageTime = Time.time;
        }

        public void HealFromInventory(int amount)
        {
            if (IsDead || amount <= 0) return;

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            AudioManager.Instance?.PlayRandomSFX(AudioManager.Instance.potionDrinkClips, 0.75f);

            LastHitMessage = $"Used Health Potion (+{amount} HP -> {currentHealth}/{maxHealth} HP)!";
            _lastHitMessageTime = Time.time;
        }

        public void ApplyBuffFromInventory(PotionBuffType type)
        {
            if (IsDead) return;

            switch (type)
            {
                case PotionBuffType.AttackPlus:
                    _attackBuffTimer = 10.0f;
                    LastHitMessage = "Used Attack+ Potion (+50% Melee Damage for 10s)!";
                    break;
                case PotionBuffType.DefensePlus:
                    _defenseBuffTimer = 10.0f;
                    LastHitMessage = "Used Defense+ Potion (-50% Incoming Damage for 10s)!";
                    break;
                case PotionBuffType.Invulnerability:
                    _invulnerabilityBuffTimer = 10.0f;
                    LastHitMessage = "Used Invulnerability Potion (0 Damage Taken for 10s)!";
                    break;
                default:
                    return;
            }

            AudioManager.Instance?.PlayRandomSFX(AudioManager.Instance.potionDrinkClips, 0.75f);
            _lastHitMessageTime = Time.time;
        }

        public void TriggerCameraShake(float intensity, float duration = 0.2f)
        {
            if (intensity >= _shakeIntensity || _shakeTimer <= 0f)
            {
                _shakeIntensity = intensity;
                _shakeDuration = Mathf.Max(0.05f, duration);
                _shakeTimer = _shakeDuration;
            }
        }

        private void EnsureFirstPersonArmMeshReady()
        {
#if UNITY_EDITOR
            if (characterModelRoot != null)
            {
                Material urpBodyMat = null;
                foreach (var smr in characterModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr != null && smr.gameObject.activeInHierarchy && smr.sharedMaterial != null)
                    {
                        urpBodyMat = smr.sharedMaterial;
                        break;
                    }
                }

                foreach (var mf in characterModelRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null) continue;
                    if (rightHandWeaponSocket != null && mf.transform.IsChildOf(rightHandWeaponSocket)) continue;
                    mf.gameObject.SetActive(true);
                    if (mf.sharedMesh == null)
                    {
                        string attachPath = $"Assets/PolygonApocalypse/Models/{mf.gameObject.name}.fbx";
                        Mesh loadedMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(attachPath);
                        if (loadedMesh != null)
                        {
                            mf.sharedMesh = loadedMesh;
                        }
                    }

                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null && urpBodyMat != null &&
                        (mr.sharedMaterial == null || mr.sharedMaterial.shader == null || !mr.sharedMaterial.shader.name.StartsWith("Universal Render Pipeline")))
                    {
                        mr.sharedMaterial = urpBodyMat;
                    }
                }
            }
#endif
            if (bodySkinnedMeshRenderer == null && characterModelRoot != null)
            {
                foreach (var smr in characterModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr != null && smr.gameObject.activeInHierarchy && smr.sharedMesh != null)
                    {
                        bodySkinnedMeshRenderer = smr;
                        break;
                    }
                }
            }

            if (bodySkinnedMeshRenderer != null)
            {
                if (fullBodyMesh == null && bodySkinnedMeshRenderer.sharedMesh != null && !bodySkinnedMeshRenderer.sharedMesh.name.EndsWith("_FPArm"))
                {
                    fullBodyMesh = bodySkinnedMeshRenderer.sharedMesh;
                }

                if (firstPersonRightArmMesh == null && fullBodyMesh != null && _rightLowerArmBone != null)
                {
                    firstPersonRightArmMesh = BuildFirstPersonRightArmMesh(bodySkinnedMeshRenderer, fullBodyMesh, _rightLowerArmBone);
                }
            }
        }

        public static Mesh BuildFirstPersonRightArmMesh(SkinnedMeshRenderer bodySmr, Mesh sourceMesh, Transform rightLowerArmBone)
        {
            if (bodySmr == null || sourceMesh == null || rightLowerArmBone == null || !sourceMesh.isReadable) return null;

            Transform[] bones = bodySmr.bones;
            if (bones == null || bones.Length == 0) return null;

            int elbowBoneIdx = System.Array.IndexOf(bones, rightLowerArmBone);
            if (elbowBoneIdx < 0) return null;

            HashSet<int> rightForearmAndHandBoneIndices = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
            {
                if (bones[i] != null && (bones[i] == rightLowerArmBone || bones[i].IsChildOf(rightLowerArmBone)))
                {
                    rightForearmAndHandBoneIndices.Add(i);
                }
            }

            BoneWeight[] srcWeights = sourceMesh.boneWeights;
            if (srcWeights == null || srcWeights.Length != sourceMesh.vertexCount) return null;

            bool[] keepVertex = new bool[srcWeights.Length];
            BoneWeight[] remappedWeights = new BoneWeight[srcWeights.Length];

            for (int v = 0; v < srcWeights.Length; v++)
            {
                BoneWeight bw = srcWeights[v];
                float forearmWeight = 0f;
                if (rightForearmAndHandBoneIndices.Contains(bw.boneIndex0)) forearmWeight += bw.weight0;
                if (rightForearmAndHandBoneIndices.Contains(bw.boneIndex1)) forearmWeight += bw.weight1;
                if (rightForearmAndHandBoneIndices.Contains(bw.boneIndex2)) forearmWeight += bw.weight2;
                if (rightForearmAndHandBoneIndices.Contains(bw.boneIndex3)) forearmWeight += bw.weight3;

                if (forearmWeight >= 0.45f)
                {
                    keepVertex[v] = true;
                    if (bw.weight0 > 0f && !rightForearmAndHandBoneIndices.Contains(bw.boneIndex0)) bw.boneIndex0 = elbowBoneIdx;
                    if (bw.weight1 > 0f && !rightForearmAndHandBoneIndices.Contains(bw.boneIndex1)) bw.boneIndex1 = elbowBoneIdx;
                    if (bw.weight2 > 0f && !rightForearmAndHandBoneIndices.Contains(bw.boneIndex2)) bw.boneIndex2 = elbowBoneIdx;
                    if (bw.weight3 > 0f && !rightForearmAndHandBoneIndices.Contains(bw.boneIndex3)) bw.boneIndex3 = elbowBoneIdx;
                }

                remappedWeights[v] = bw;
            }

            Mesh fpMesh = Object.Instantiate(sourceMesh);
            fpMesh.name = sourceMesh.name + "_FPArm";
            fpMesh.boneWeights = remappedWeights;

            int subMeshCount = sourceMesh.subMeshCount;
            int totalKeptTris = 0;
            for (int s = 0; s < subMeshCount; s++)
            {
                int[] tris = sourceMesh.GetTriangles(s);
                List<int> keptTris = new List<int>(tris.Length / 4);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    int i0 = tris[t];
                    int i1 = tris[t + 1];
                    int i2 = tris[t + 2];
                    if (keepVertex[i0] && keepVertex[i1] && keepVertex[i2])
                    {
                        keptTris.Add(i0);
                        keptTris.Add(i1);
                        keptTris.Add(i2);
                    }
                }

                totalKeptTris += keptTris.Count;
                fpMesh.SetTriangles(keptTris, s);
            }

            if (totalKeptTris == 0)
            {
                Object.DestroyImmediate(fpMesh);
                return null;
            }

            fpMesh.RecalculateBounds();
            return fpMesh;
        }

        private void RemoveAnyLeftoverShield()
        {
            if (_leftHandBone != null)
            {
                Transform oldShieldSocket = _leftHandBone.Find("ShieldSocket_TP");
                if (oldShieldSocket != null)
                {
                    Destroy(oldShieldSocket.gameObject);
                }
            }

            if (characterModelRoot != null)
            {
                foreach (var t in characterModelRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t != null && (t.name == "ShieldSocket_TP" || t.name == "Shield_OffHand"))
                    {
                        Destroy(t.gameObject);
                    }
                }
            }
        }

        private static void EnsureSceneEnemiesHaveCombatTargets()
        {
            var enemies = FindObjectsByType<EnemyDetection>(FindObjectsSortMode.None);
            foreach (var det in enemies)
            {
                if (det != null && det.GetComponent<EnemyCombatTarget>() == null)
                {
                    det.gameObject.AddComponent<EnemyCombatTarget>();
                }
            }
        }

        private void EnsureRuntimeWeaponPlacement()
        {
            if (rightHandWeaponSocket == null && _rightHandBone != null)
            {
                rightHandWeaponSocket = _rightHandBone.Find("WeaponSocket_TP");
            }

            if (rightHandWeaponSocket != null && _rightHandBone != null)
            {
                ConfigureWeaponSocketForHandBone(rightHandWeaponSocket, _rightHandBone, characterAnimator);
            }

            if (thirdPersonWeapons == null) return;

            for (int i = 0; i < thirdPersonWeapons.Length && i < 3; i++)
            {
                var holder = thirdPersonWeapons[i];
                if (holder == null || holder.transform.childCount == 0) continue;

                Transform meshObj = holder.transform.GetChild(0);
                if (meshObj.name == "BladeTrail" && holder.transform.childCount > 1)
                {
                    meshObj = holder.transform.GetChild(1);
                }

                ApplyExactWeaponMeshAlignment(meshObj, i);
            }
        }

        public static void ApplyExactWeaponMeshAlignment(Transform meshObj, int weaponIndex)
        {
            if (meshObj == null) return;
            var mf = meshObj.GetComponentInChildren<MeshFilter>();
            Mesh m = mf != null ? mf.sharedMesh : null;

            if (weaponIndex == 0)
            {
                if (m != null && m.bounds.center.y < -0.1f)
                {
                    meshObj.localRotation = Quaternion.Euler(0f, 90f, 180f);
                    meshObj.localScale = Vector3.one * 0.94f;
                    meshObj.localPosition = new Vector3(0f, -0.02f, 0f);
                }
                else
                {
                    meshObj.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                    meshObj.localScale = Vector3.one * 0.88f;
                    meshObj.localPosition = new Vector3(0f, 0.12f, 0f);
                }
            }
            else if (weaponIndex == 1)
            {
                meshObj.localRotation = Quaternion.Euler(0f, 90f, 0f);
                meshObj.localScale = Vector3.one * 0.84f;
                meshObj.localPosition = new Vector3(0f, 0.22f, 0f);
            }
            else
            {
                float maxDim = m != null ? Mathf.Max(m.bounds.size.x, m.bounds.size.y, m.bounds.size.z) : 0.80f;
                float scale = maxDim > 5.0f ? (0.84f / maxDim) : 1.05f;
                float yRot = (m != null && m.bounds.center.x > 0.001f) ? -90f : 90f;
                meshObj.localRotation = Quaternion.Euler(0f, yRot, 0f);
                meshObj.localScale = Vector3.one * scale;
                meshObj.localPosition = new Vector3(0f, -0.06f, 0f);
            }
        }

        public static void ConfigureWeaponSocketForHandBone(Transform weaponSocket, Transform rightHand, Animator animator)
        {
            if (weaponSocket == null || rightHand == null) return;

            bool isSyntyXAxisRig = Mathf.Abs(rightHand.localPosition.x) > Mathf.Abs(rightHand.localPosition.y);
            if (isSyntyXAxisRig)
            {
                weaponSocket.localPosition = new Vector3(0.076f, 0.036f, 0.0f);
                weaponSocket.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.back) * Quaternion.Euler(18f, 0f, 0f);
            }
            else
            {
                weaponSocket.localPosition = new Vector3(-0.032f, 0.078f, 0.0f);
                weaponSocket.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back) * Quaternion.Euler(18f, 0f, 0f);
            }
        }

        private void EnsureWeaponSwingTrails()
        {
            if (thirdPersonWeapons == null) return;
            float[] tipHeights = new float[] { 0.72f, 1.05f, 0.62f };

            if (_sharedTrailMaterial == null)
            {
                Shader trailShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ??
                                     Shader.Find("Universal Render Pipeline/Unlit") ??
                                     Shader.Find("Sprites/Default");
                if (trailShader != null)
                {
                    _sharedTrailMaterial = new Material(trailShader);
                    if (_sharedTrailMaterial.HasProperty("_BaseColor"))
                        _sharedTrailMaterial.SetColor("_BaseColor", new Color(0.85f, 0.95f, 1f, 0.75f));
                }
            }

            for (int i = 0; i < thirdPersonWeapons.Length && i < 3; i++)
            {
                var holder = thirdPersonWeapons[i];
                if (holder == null) continue;

                Transform trailTransform = holder.transform.Find("BladeTrail");
                if (trailTransform == null)
                {
                    var trailObj = new GameObject("BladeTrail");
                    trailTransform = trailObj.transform;
                    trailTransform.SetParent(holder.transform, false);
                }

                trailTransform.localPosition = new Vector3(0f, tipHeights[i], 0f);
                trailTransform.localRotation = Quaternion.identity;

                var trail = trailTransform.GetComponent<TrailRenderer>();
                if (trail == null) trail = trailTransform.gameObject.AddComponent<TrailRenderer>();
                trail.time = 0.16f;
                trail.minVertexDistance = 0.02f;
                trail.startWidth = 0.12f;
                trail.endWidth = 0.0f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                if (_sharedTrailMaterial != null)
                {
                    trail.sharedMaterial = _sharedTrailMaterial;
                }

                Gradient grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(new Color(0.9f, 0.96f, 1f), 0f), new GradientColorKey(new Color(0.45f, 0.78f, 1f), 1f) },
                    new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.0f, 1f) });
                trail.colorGradient = grad;
                trail.emitting = false;
                _weaponTrails[i] = trail;
            }
        }

        private static void ClearStaticAndColliders(GameObject[] weapons)
        {
            if (weapons == null) return;
            foreach (var w in weapons)
            {
                if (w == null) continue;
                foreach (var t in w.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.isStatic = false;
                }
                foreach (var c in w.GetComponentsInChildren<Collider>(true))
                {
                    c.enabled = false;
                }
            }
        }

        private void AssignAnimatorHashes()
        {
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDMoveX = Animator.StringToHash("MoveX");
            _animIDMoveZ = Animator.StringToHash("MoveZ");
            _animIDGrounded = Animator.StringToHash("Grounded");
            _animIDJump = Animator.StringToHash("Jump");
            _animIDFreeFall = Animator.StringToHash("FreeFall");
            _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
            _animIDIsCrouching = Animator.StringToHash("IsCrouching");
            _animIDWeaponType = Animator.StringToHash("WeaponType");
            _animIDComboStep = Animator.StringToHash("ComboStep");
            _animIDIsBlocking = Animator.StringToHash("IsBlocking");
            _animIDParry = Animator.StringToHash("Parry");
            _animIDAttack = Animator.StringToHash("Attack");
            _animIDFullBodyAttack = Animator.StringToHash("FullBodyAttack");
            _animIDHit = Animator.StringToHash("Hit");
            _animIDHitIndex = Animator.StringToHash("HitIndex");
            _animIDDeath = Animator.StringToHash("Death");
            _animIDDeathIndex = Animator.StringToHash("DeathIndex");

            _hasAuthoredArmedAnims = characterAnimator != null && characterAnimator.layerCount > 1 &&
                                     characterAnimator.HasState(1, Animator.StringToHash("Upper Block Idle"));
        }

        private void CacheHumanoidBones()
        {
            if (characterAnimator == null || !characterAnimator.isHuman) return;

            _hipsBone = characterAnimator.GetBoneTransform(HumanBodyBones.Hips);
            _spineBone = characterAnimator.GetBoneTransform(HumanBodyBones.Spine);
            _chestBone = characterAnimator.GetBoneTransform(HumanBodyBones.Chest);
            _neckBone = characterAnimator.GetBoneTransform(HumanBodyBones.Neck);
            _headBone = characterAnimator.GetBoneTransform(HumanBodyBones.Head);
            _rightUpperArmBone = characterAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rightLowerArmBone = characterAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rightHandBone = characterAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            _leftUpperArmBone = characterAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _leftLowerArmBone = characterAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _leftHandBone = characterAnimator.GetBoneTransform(HumanBodyBones.LeftHand);
            _leftUpperLegBone = characterAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            _leftLowerLegBone = characterAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            _rightUpperLegBone = characterAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            _rightLowerLegBone = characterAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);

            if (rightHandWeaponSocket == null && _rightHandBone != null)
            {
                rightHandWeaponSocket = _rightHandBone.Find("WeaponSocket_TP");
            }

            CacheFingerBones();
        }

        private void CacheFingerBones()
        {
            _rightFingerBones.Clear();
            _rightThumbBones.Clear();
            _leftFingerBones.Clear();

            HumanBodyBones[] rFingers = new HumanBodyBones[]
            {
                HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
                HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
                HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
                HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
            };
            foreach (var b in rFingers)
            {
                var t = characterAnimator.GetBoneTransform(b);
                if (t != null) _rightFingerBones.Add(t);
            }

            HumanBodyBones[] rThumbs = new HumanBodyBones[]
            {
                HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal
            };
            foreach (var b in rThumbs)
            {
                var t = characterAnimator.GetBoneTransform(b);
                if (t != null) _rightThumbBones.Add(t);
            }

            HumanBodyBones[] lFingers = new HumanBodyBones[]
            {
                HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
            };
            foreach (var b in lFingers)
            {
                var t = characterAnimator.GetBoneTransform(b);
                if (t != null) _leftFingerBones.Add(t);
            }
        }

        private void OnDisable()
        {
            if (_hitstopActive)
            {
                if (Time.timeScale > 0f) Time.timeScale = 1f;
                _hitstopActive = false;
                _hitstopRemaining = 0f;
            }
        }

        private void OnDestroy()
        {
            if (_hitstopActive)
            {
                if (Time.timeScale > 0f) Time.timeScale = 1f;
                _hitstopActive = false;
                _hitstopRemaining = 0f;
            }
        }

        private void TriggerHitstop(float duration, float slowScale = 0.08f)
        {
            if (Time.timeScale <= 0f || duration <= 0f) return;
            _hitstopRemaining = Mathf.Max(_hitstopRemaining, duration);
            _hitstopTargetScale = Mathf.Clamp(slowScale, 0.02f, 0.5f);
            _hitstopActive = true;
            Time.timeScale = _hitstopTargetScale;
        }

        private void UpdateHitstop()
        {
            if (!_hitstopActive) return;

            if (Time.timeScale == 0f)
            {
                _hitstopActive = false;
                _hitstopRemaining = 0f;
                return;
            }

            _hitstopRemaining -= Time.unscaledDeltaTime;
            if (_hitstopRemaining <= 0f)
            {
                _hitstopActive = false;
                _hitstopRemaining = 0f;
                Time.timeScale = 1f;
            }
        }

        private static float GetWeaponAudioPitch(WeaponType weapon, int comboStep)
        {
            switch (weapon)
            {
                case WeaponType.Sword: return comboStep == 3 ? 1.02f : 1.12f;
                case WeaponType.Spear: return comboStep == 3 ? 1.06f : 0.98f;
                case WeaponType.Axe: return comboStep == 2 ? 0.70f : 0.76f;
                default: return 1.0f;
            }
        }

        private void Update()
        {
            UpdateHitstop();

            if (_animIDSpeed == 0) AssignAnimatorHashes();
            if (_hipsBone == null) CacheHumanoidBones();

            if (_liveReloadVersion != CurrentLiveReloadVersion)
            {
                _liveReloadVersion = CurrentLiveReloadVersion;
                _hasAuthoredArmedAnims = characterAnimator != null && characterAnimator.layerCount > 1 &&
                                         characterAnimator.HasState(1, Animator.StringToHash("Upper Block Idle"));
                CacheHumanoidBones();
                EnsureFirstPersonArmMeshReady();
                EnsureRuntimeWeaponPlacement();
                EnsureWeaponSwingTrails();
                EquipWeapon(equippedWeapon);
                ApplyCameraViewMode();
            }

            UpdateCameraShake();

            if (IsDead)
            {
                _deathTimer += Time.deltaTime;
                if (_deathTimer >= 0.85f)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }

                if (Time.timeScale > 0f && WasKeyPressed(KeyCode.R
#if ENABLE_INPUT_SYSTEM
                    , Key.R
#endif
                ))
                {
                    RespawnAtCheckpoint();
                }

                return;
            }

            if (Time.timeScale == 0f) return;

            if (_damageFlashTimer > 0f) _damageFlashTimer -= Time.deltaTime;
            if (_attackBuffTimer > 0f) _attackBuffTimer -= Time.deltaTime;
            if (_defenseBuffTimer > 0f) _defenseBuffTimer -= Time.deltaTime;
            if (_invulnerabilityBuffTimer > 0f) _invulnerabilityBuffTimer -= Time.deltaTime;

            HandleCameraViewToggleInput();
            HandleDifficultyAndPotionInput();
            HandleWeaponSwitchInput();
            HandleCrouchInput();
            HandleParryAndBlockInput();
            HandleMeleeAttackWithBuffer();
            UpdateWeaponTrailState();
            UpdateLocomotionAndAnimator();
            UpdateFootstepAudio();
        }

        private void UpdateCameraShake()
        {
            if (followCameraComponent == null) return;
            var perlin = followCameraComponent.GetComponent<CinemachineBasicMultiChannelPerlin>();
            if (perlin == null) return;

            float baseAmp = isThirdPersonView ? 0.10f : 0.04f;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float weight = Mathf.Clamp01(_shakeTimer / Mathf.Max(0.05f, _shakeDuration));
                perlin.AmplitudeGain = baseAmp + _shakeIntensity * weight;
            }
            else
            {
                perlin.AmplitudeGain = baseAmp;
            }
        }

        private void LateUpdate()
        {
            if (_hipsBone == null) CacheHumanoidBones();
            ApplyProceduralModelAndFingerGrip();
            UpdateFirstPersonArmsAndWeaponPose();
        }

        private static bool WasKeyPressed(KeyCode legacyKey
#if ENABLE_INPUT_SYSTEM
            , Key newInputKey
#endif
        )
        {
            if (Input.GetKeyDown(legacyKey)) return true;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current[newInputKey].wasPressedThisFrame) return true;
#endif
            return false;
        }

        private static bool WasAttackPressed()
        {
            if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.F)) return true;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) return true;
#endif
            return false;
        }

        private static bool WasParryPressed()
        {
            if (Input.GetMouseButtonDown(1)) return true;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) return true;
#endif
            return false;
        }

        private static bool IsParryHeld()
        {
            if (Input.GetMouseButton(1)) return true;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.rightButton.isPressed) return true;
#endif
            return false;
        }

        private void HandleDifficultyAndPotionInput()
        {
            if (WasKeyPressed(KeyCode.F1
#if ENABLE_INPUT_SYSTEM
                , Key.F1
#endif
            ))
            {
                SetDifficulty(difficultyMode == DifficultyMode.Easy ? DifficultyMode.Hard : DifficultyMode.Easy);
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.55f);
            }

            if (WasKeyPressed(KeyCode.Tab
#if ENABLE_INPUT_SYSTEM
                , Key.Tab
#endif
            ))
            {
                selectedPotion = (PotionBuffType)(((int)selectedPotion + 1) % 4);
                LastHitMessage = $"Selected Potion: {GetPotionDisplayName(selectedPotion)} (Press [R] or [H] to use)";
                _lastHitMessageTime = Time.time;
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.55f);
            }

            if (WasKeyPressed(KeyCode.R
#if ENABLE_INPUT_SYSTEM
                , Key.R
#endif
            ) || WasKeyPressed(KeyCode.H
#if ENABLE_INPUT_SYSTEM
                , Key.H
#endif
            ))
            {
                TryUseSelectedPotion();
            }
        }

        private CollectibleType MapPotionToCollectibleType(PotionBuffType potion)
        {
            switch (potion)
            {
                case PotionBuffType.Health: return CollectibleType.HealthPotion;
                case PotionBuffType.AttackPlus: return CollectibleType.AttackPlusPotion;
                case PotionBuffType.DefensePlus: return CollectibleType.DefensePlusPotion;
                case PotionBuffType.Invulnerability: return CollectibleType.InvulnerabilityPotion;
                default: return CollectibleType.HealthPotion;
            }
        }

        public void TryUseSelectedPotion()
        {
            if (potionCounts == null || potionCounts.Length < 4)
            {
                potionCounts = new int[] { 2, 1, 1, 1 };
            }

            int idx = (int)selectedPotion;
            int owned = potionCounts[idx];
            CollectibleType mappedType = MapPotionToCollectibleType(selectedPotion);

            if (PlayerInventory.Instance != null)
            {
                int invPotions = PlayerInventory.Instance.GetCollectibleCount(mappedType);
                if (invPotions > owned)
                {
                    owned = invPotions;
                }
            }

            if (owned <= 0)
            {
                LastHitMessage = $"No {GetPotionDisplayName(selectedPotion)} remaining!";
                _lastHitMessageTime = Time.time;
                return;
            }

            if (selectedPotion == PotionBuffType.Health && currentHealth >= maxHealth)
            {
                LastHitMessage = "Health is already full (100/100 HP)!";
                _lastHitMessageTime = Time.time;
                return;
            }

            potionCounts[idx] = Mathf.Max(0, potionCounts[idx] - 1);
            if (PlayerInventory.Instance != null && PlayerInventory.Instance.GetCollectibleCount(mappedType) > 0)
            {
                PlayerInventory.Instance.ConsumeCollectible(mappedType, 1);
            }

            switch (selectedPotion)
            {
                case PotionBuffType.Health:
                    currentHealth = Mathf.Min(maxHealth, currentHealth + 50);
                    LastHitMessage = $"Used Health Potion (+50 HP -> {currentHealth}/{maxHealth} HP)!";
                    break;

                case PotionBuffType.AttackPlus:
                    _attackBuffTimer = 10.0f;
                    LastHitMessage = "Used Attack+ Potion (+50% Melee Damage for 10s)!";
                    break;

                case PotionBuffType.DefensePlus:
                    _defenseBuffTimer = 10.0f;
                    LastHitMessage = "Used Defense+ Potion (-50% Incoming Damage for 10s)!";
                    break;

                case PotionBuffType.Invulnerability:
                    _invulnerabilityBuffTimer = 10.0f;
                    LastHitMessage = "Used Invulnerability Potion (0 Damage Taken for 10s)!";
                    break;
            }

            AudioManager.Instance?.PlayRandomSFX(AudioManager.Instance.potionDrinkClips, 0.75f);
            _lastHitMessageTime = Time.time;
        }

        private string GetPotionDisplayName(PotionBuffType type)
        {
            if (potionCounts == null || potionCounts.Length < 4) potionCounts = new int[] { 2, 1, 1, 1 };
            int count = potionCounts[(int)type];

            if (PlayerInventory.Instance != null)
            {
                int invCount = PlayerInventory.Instance.GetCollectibleCount(MapPotionToCollectibleType(type));
                if (invCount > count) count = invCount;
            }

            switch (type)
            {
                case PotionBuffType.Health: return $"Health Potion +50HP (x{count})";
                case PotionBuffType.AttackPlus: return $"Attack+ +50% 10s (x{count})";
                case PotionBuffType.DefensePlus: return $"Defense+ -50% 10s (x{count})";
                case PotionBuffType.Invulnerability: return $"Invulnerability 10s (x{count})";
                default: return type.ToString();
            }
        }

        private void HandleParryAndBlockInput()
        {
            if (_parryWindowTimer > 0f) _parryWindowTimer -= Time.deltaTime;
            if (_parryAnimTimer > 0f) _parryAnimTimer -= Time.deltaTime;

            if (difficultyMode == DifficultyMode.Hard)
            {
                IsBlocking = false;
                _parryWindowTimer = 0f;
                _blockBlendWeight = Mathf.MoveTowards(_blockBlendWeight, 0f, Time.deltaTime * 10f);
                if (characterAnimator != null)
                {
                    characterAnimator.SetBool(_animIDIsBlocking, false);
                }

                if (WasParryPressed())
                {
                    LastHitMessage = "Parry & Block are disabled in HARD MODE (Press [F1] for Easy Mode)";
                    _lastHitMessageTime = Time.time;
                }

                return;
            }

            if (WasParryPressed() && !IsAttacking)
            {
                _parryWindowTimer = perfectParryWindow;
                _parryAnimTimer = 0.32f;
                IsBlocking = true;

                if (firstPersonController != null && isThirdPersonView)
                {
                    transform.rotation = Quaternion.Euler(0f, firstPersonController.CameraYaw, 0f);
                    firstPersonController.SyncCameraYawWithBody(false);
                }

                if (characterAnimator != null)
                {
                    characterAnimator.SetBool(_animIDIsBlocking, true);
                    characterAnimator.ResetTrigger(_animIDParry);
                    characterAnimator.SetTrigger(_animIDParry);
                }

                AudioManager.Instance?.PlaySFX(AudioManager.Instance.blockRaiseClip, 0.45f);
                LastHitMessage = $"Parry Guard Active ({perfectParryWindow:0.00}s Perfect Parry Window)";
                _lastHitMessageTime = Time.time;
            }
            else
            {
                IsBlocking = IsParryHeld() && !IsAttacking;
                if (characterAnimator != null)
                {
                    characterAnimator.SetBool(_animIDIsBlocking, IsBlocking);
                }
            }

            float targetBlockWeight = (IsBlocking || _parryAnimTimer > 0f) ? 1f : 0f;
            _blockBlendWeight = Mathf.MoveTowards(_blockBlendWeight, targetBlockWeight, Time.deltaTime * 12f);
        }

        private void HandleCameraViewToggleInput()
        {
            if (WasKeyPressed(KeyCode.V
#if ENABLE_INPUT_SYSTEM
                , Key.V
#endif
            ))
            {
                isThirdPersonView = !isThirdPersonView;
                ApplyCameraViewMode();
            }
        }

        public void ApplyCameraViewMode()
        {
            if (thirdPersonShoulderOffset.x < 0.35f || thirdPersonShoulderOffset.x > 0.65f ||
                thirdPersonShoulderOffset.y < 0.05f || thirdPersonShoulderOffset.y > 0.30f)
            {
                thirdPersonShoulderOffset = new Vector3(0.46f, 0.14f, 0f);
            }

            if (thirdPersonCameraDistance > 2.45f || thirdPersonCameraDistance < 1.85f)
            {
                thirdPersonCameraDistance = 2.15f;
            }

            if (thirdPersonTopClamp > 45f)
            {
                thirdPersonTopClamp = 42f;
            }

            if (firstPersonController != null)
            {
                firstPersonController.TopClamp = isThirdPersonView ? thirdPersonTopClamp : firstPersonTopClamp;
                firstPersonController.BottomClamp = isThirdPersonView ? thirdPersonBottomClamp : firstPersonBottomClamp;
                firstPersonController.DecoupleCameraYawFromBody = isThirdPersonView;
                firstPersonController.RotateBodyTowardMoveInThirdPerson = false;
                firstPersonController.JumpHeight = 1.35f;
                firstPersonController.SyncCameraYawWithBody(!isThirdPersonView);
            }

            if (mainCamera != null)
            {
                mainCamera.nearClipPlane = 0.03f;
            }

            if (followCameraComponent != null)
            {
                followCameraComponent.CameraDistance = isThirdPersonView ? thirdPersonCameraDistance : 0f;
                followCameraComponent.ShoulderOffset = isThirdPersonView ? thirdPersonShoulderOffset : Vector3.zero;
                followCameraComponent.VerticalArmLength = isThirdPersonView ? 0.08f : 0f;
                followCameraComponent.CameraSide = isThirdPersonView ? 0.80f : 0.50f;

                var vcam = followCameraComponent.GetComponent<CinemachineCamera>();
                if (vcam != null)
                {
                    var lens = vcam.Lens;
                    lens.FieldOfView = isThirdPersonView ? 62f : 60f;
                    lens.NearClipPlane = 0.03f;
                    vcam.Lens = lens;
                }

                var perlin = followCameraComponent.GetComponent<CinemachineBasicMultiChannelPerlin>();
                if (perlin != null)
                {
                    perlin.PivotOffset = Vector3.zero;
                    perlin.AmplitudeGain = isThirdPersonView ? 0.10f : 0.04f;
                }
            }

            if (rightHandWeaponSocket != null)
            {
                if (_rightHandBone != null && characterAnimator != null)
                {
                    ConfigureWeaponSocketForHandBone(rightHandWeaponSocket, _rightHandBone, characterAnimator);
                }
                rightHandWeaponSocket.localScale = isThirdPersonView ? Vector3.one : Vector3.one * 0.82f;
            }

            if (firstPersonWeaponPivot != null)
            {
                firstPersonWeaponPivot.gameObject.SetActive(false);
            }

            EnsureFirstPersonArmMeshReady();

            if (characterModelRoot != null)
            {
                foreach (var smr in characterModelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.updateWhenOffscreen = true;
                    if (smr == bodySkinnedMeshRenderer && fullBodyMesh != null && firstPersonRightArmMesh != null)
                    {
                        if (isThirdPersonView)
                        {
                            smr.sharedMesh = fullBodyMesh;
                            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                            smr.enabled = true;
                        }
                        else
                        {
                            smr.sharedMesh = firstPersonRightArmMesh;
                            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                            smr.enabled = true;
                        }
                        continue;
                    }

                    bool isHeadOrChestPart = IsUnderNamedParent(smr.transform, "HEADS") ||
                                             IsUnderNamedParent(smr.transform, "FACE DETAILS PARTS") ||
                                             IsUnderNamedParent(smr.transform, "CHESTS");
                    if (!isThirdPersonView && isHeadOrChestPart)
                    {
                        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    }
                    else
                    {
                        smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    }
                }

                foreach (var mr in characterModelRoot.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (rightHandWeaponSocket != null && mr.transform.IsChildOf(rightHandWeaponSocket)) continue;
                    mr.enabled = isThirdPersonView;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }

            if (thirdPersonWeapons != null)
            {
                for (int i = 0; i < thirdPersonWeapons.Length; i++)
                {
                    if (thirdPersonWeapons[i] == null) continue;
                    foreach (var r in thirdPersonWeapons[i].GetComponentsInChildren<Renderer>(true))
                    {
                        r.enabled = true;
                    }
                }
            }
        }

        private static bool IsUnderNamedParent(Transform t, string parentName)
        {
            Transform curr = t;
            while (curr != null)
            {
                if (curr.name == parentName) return true;
                curr = curr.parent;
            }
            return false;
        }

        private void HandleWeaponSwitchInput()
        {
            if (IsAttacking) return;

            if (WasKeyPressed(KeyCode.Alpha1
#if ENABLE_INPUT_SYSTEM
                , Key.Digit1
#endif
            ) || WasKeyPressed(KeyCode.Keypad1
#if ENABLE_INPUT_SYSTEM
                , Key.Numpad1
#endif
            ))
            {
                TrySwitchWeapon(WeaponType.Sword);
            }
            else if (WasKeyPressed(KeyCode.Alpha2
#if ENABLE_INPUT_SYSTEM
                , Key.Digit2
#endif
            ) || WasKeyPressed(KeyCode.Keypad2
#if ENABLE_INPUT_SYSTEM
                , Key.Numpad2
#endif
            ))
            {
                TrySwitchWeapon(WeaponType.Spear);
            }
            else if (WasKeyPressed(KeyCode.Alpha3
#if ENABLE_INPUT_SYSTEM
                , Key.Digit3
#endif
            ) || WasKeyPressed(KeyCode.Keypad3
#if ENABLE_INPUT_SYSTEM
                , Key.Numpad3
#endif
            ))
            {
                TrySwitchWeapon(WeaponType.Axe);
            }
            else
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
#if ENABLE_INPUT_SYSTEM
                if (Mathf.Abs(scroll) < 0.01f && Mouse.current != null)
                {
                    scroll = Mouse.current.scroll.ReadValue().y * 0.01f;
                }
#endif
                if (scroll > 0.04f) TryCycleUnlockedWeapon(1);
                else if (scroll < -0.04f) TryCycleUnlockedWeapon(2);
            }
        }

        private void TrySwitchWeapon(WeaponType target)
        {
            if (!IsWeaponUnlocked(target))
            {
                LastHitMessage = target == WeaponType.Spear
                    ? "Spear [2] is locked! Find it in the Dining Room wing."
                    : (target == WeaponType.Axe
                        ? "Battle Axe [3] is locked! Find it in the Ballroom wing."
                        : $"{target} is locked! Find it in the rooms first.");
                _lastHitMessageTime = Time.time;
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.uiTickClip, 0.45f);
                return;
            }

            EquipWeapon(target);
        }

        private void TryCycleUnlockedWeapon(int stepOffset)
        {
            for (int k = 1; k <= 3; k++)
            {
                WeaponType candidate = (WeaponType)(((int)equippedWeapon + k * stepOffset) % 3);
                if (IsWeaponUnlocked(candidate))
                {
                    if (candidate != equippedWeapon) EquipWeapon(candidate);
                    return;
                }
            }
        }

        public void EquipWeapon(WeaponType weapon)
        {
            bool changed = _hasEquippedOnce && equippedWeapon != weapon;
            equippedWeapon = weapon;
            int activeIdx = (int)weapon;

            if (thirdPersonWeapons != null)
            {
                for (int i = 0; i < thirdPersonWeapons.Length; i++)
                {
                    if (thirdPersonWeapons[i] != null) thirdPersonWeapons[i].SetActive(i == activeIdx);
                }
            }

            if (characterAnimator != null)
            {
                characterAnimator.SetInteger(_animIDWeaponType, activeIdx);
            }

            if (changed)
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.weaponSwitchClip, 0.55f);
            }
        }

        private void UpdateWeaponTrailState()
        {
            int activeIdx = (int)equippedWeapon;
            for (int i = 0; i < _weaponTrails.Length; i++)
            {
                if (_weaponTrails[i] != null)
                {
                    _weaponTrails[i].emitting = IsAttacking && (i == activeIdx);
                }
            }
        }

        private void HandleCrouchInput()
        {
            bool crouchPressed = WasKeyPressed(KeyCode.C
#if ENABLE_INPUT_SYSTEM
                , Key.C
#endif
            ) || WasKeyPressed(KeyCode.LeftControl
#if ENABLE_INPUT_SYSTEM
                , Key.LeftCtrl
#endif
            );

            if (crouchPressed)
            {
                IsCrouching = !IsCrouching;
                UpdateEnemyDetectionTargetOffset();
            }

            if (firstPersonController != null && starterInputs != null && starterInputs.jump && IsCrouching)
            {
                IsCrouching = false;
                UpdateEnemyDetectionTargetOffset();
            }

            float targetHeight = IsCrouching ? crouchingHeight : standingHeight;
            float standingRootY = isThirdPersonView ? 1.28f : Mathf.Max(1.46f, standingCameraY);
            float crouchingRootY = isThirdPersonView ? 0.88f : Mathf.Max(0.85f, crouchingCameraY);
            float targetCamY = IsCrouching ? crouchingRootY : standingRootY;
            float targetCrouchWeight = IsCrouching ? 1f : 0f;

            _currentHeight = Mathf.Lerp(_currentHeight, targetHeight, Time.deltaTime * crouchTransitionSpeed);
            _currentCameraY = Mathf.Lerp(_currentCameraY, targetCamY, Time.deltaTime * crouchTransitionSpeed);
            _crouchWeight = Mathf.MoveTowards(_crouchWeight, targetCrouchWeight, Time.deltaTime * 6f);

            if (characterController != null)
            {
                characterController.height = _currentHeight;
                characterController.center = new Vector3(0f, _currentHeight * 0.5f, 0f);
            }

            if (cameraRoot != null)
            {
                cameraRoot.localPosition = new Vector3(0f, _currentCameraY, 0f);
            }

            if (followCameraComponent != null && isThirdPersonView && followCameraComponent.VerticalArmLength > 0.10f)
            {
                ApplyCameraViewMode();
            }

            if (firstPersonController != null)
            {
                firstPersonController.MoveSpeed = IsCrouching ? crouchMoveSpeed : normalWalkSpeed;
                firstPersonController.SprintSpeed = IsCrouching ? crouchMoveSpeed : normalSprintSpeed;
            }
        }

        private void UpdateEnemyDetectionTargetOffset()
        {
            Vector3 offset = IsCrouching ? crouchingDetectionOffset : standingDetectionOffset;
            float baseRange = IsCrouching ? 5.0f : 10.0f;
            float bonus = CombatDifficultyProgression.CurrentVisionBonus * (IsCrouching ? 0.5f : 1.0f);
            float detectionRange = baseRange + bonus;
            var detectors = FindObjectsByType<EnemyDetection>(FindObjectsSortMode.None);
            foreach (var detector in detectors)
            {
                if (detector != null)
                {
                    detector.targetOffset = offset;
                    detector.viewRange = detectionRange;
                }
            }
        }

        private void HandleMeleeAttackWithBuffer()
        {
            if (_bufferedAttackTimer > 0f)
            {
                _bufferedAttackTimer -= Time.deltaTime;
            }

            if (_attackCooldownTimer > 0f)
            {
                _attackCooldownTimer -= Time.deltaTime;
            }

            if (!IsAttacking && _comboResetTimer > 0f)
            {
                _comboResetTimer -= Time.deltaTime;
                if (_comboResetTimer <= 0f)
                {
                    _currentComboStep = 0;
                }
            }

            if (WasAttackPressed())
            {
                _bufferedAttackTimer = attackInputBufferWindow;
            }

            if (IsAttacking)
            {
                _attackTimer += Time.deltaTime;
                if (!_hasTriggeredHitThisSwing && _attackTimer >= _attackDuration * 0.40f)
                {
                    _hasTriggeredHitThisSwing = true;
                    PerformMeleeHitDetection();
                }

                if (_attackTimer >= _attackDuration)
                {
                    IsAttacking = false;
                    _isWhirlwindSpinning = false;
                    _attackCooldownTimer = attackCooldownBuffer;
                    _comboResetTimer = comboResetWindow;
                }

                return;
            }

            if (_bufferedAttackTimer > 0f && _attackCooldownTimer <= 0f)
            {
                _bufferedAttackTimer = 0f;
                StartWeaponAttack();
            }
        }

        public static float GetComboDuration(WeaponType w, int step)
        {
            float[] table = w == WeaponType.Sword
                ? new[] { 0.70f, 0.75f, 0.95f }
                : (w == WeaponType.Spear ? new[] { 0.75f, 0.80f, 1.10f } : new[] { 1.05f, 1.25f });
            int idx = Mathf.Clamp(step - 1, 0, table.Length - 1);
            return table[idx];
        }

        private void StartWeaponAttack()
        {
            IsAttacking = true;
            IsBlocking = false;
            _parryWindowTimer = 0f;
            _attackTimer = 0f;
            _hasTriggeredHitThisSwing = false;

            int maxComboSteps = equippedWeapon == WeaponType.Axe ? 2 : 3;
            _currentComboStep = (_currentComboStep % maxComboSteps) + 1;
            _comboResetTimer = comboResetWindow;
            _isWhirlwindSpinning = (equippedWeapon == WeaponType.Spear && _currentComboStep == 3);
            _attackDuration = GetComboDuration(equippedWeapon, _currentComboStep);

            if (isThirdPersonView && firstPersonController != null)
            {
                transform.rotation = Quaternion.Euler(0f, firstPersonController.CameraYaw, 0f);
                firstPersonController.SyncCameraYawWithBody(false);
            }

            if (characterAnimator != null)
            {
                characterAnimator.SetBool(_animIDIsBlocking, false);
                characterAnimator.SetInteger(_animIDWeaponType, (int)equippedWeapon);
                characterAnimator.SetInteger(_animIDComboStep, _currentComboStep);

                string weaponPrefix = equippedWeapon == WeaponType.Sword ? "Sword" : (equippedWeapon == WeaponType.Spear ? "Spear" : "Axe");
                bool useCrouchStrike = IsCrouching && _currentComboStep == 1 && characterAnimator.layerCount > 1 &&
                                       characterAnimator.HasState(1, Animator.StringToHash("Upper Crouch Attack"));
                string upperComboState = useCrouchStrike ? "Upper Crouch Attack" : $"Upper {weaponPrefix} Combo {_currentComboStep}";
                string fullComboState = useCrouchStrike ? "Melee Crouch Attack" : $"Melee {weaponPrefix} Combo {_currentComboStep}";

                if (characterAnimator.layerCount > 1 && characterAnimator.HasState(1, Animator.StringToHash(upperComboState)))
                {
                    characterAnimator.CrossFadeInFixedTime(upperComboState, 0.06f, 1, 0f);
                }
                else
                {
                    characterAnimator.ResetTrigger(_animIDAttack);
                    characterAnimator.SetTrigger(_animIDAttack);
                }

                bool isStandingStill = _animationBlend < 0.25f && !IsCrouching && (firstPersonController == null || firstPersonController.Grounded);
                bool forceFullBody = _hasAuthoredArmedAnims && ((equippedWeapon == WeaponType.Spear || equippedWeapon == WeaponType.Sword) && _currentComboStep == 3);
                if (isStandingStill || forceFullBody)
                {
                    if (characterAnimator.HasState(0, Animator.StringToHash(fullComboState)))
                    {
                        characterAnimator.CrossFadeInFixedTime(fullComboState, 0.06f, 0, 0f);
                    }
                    else
                    {
                        characterAnimator.ResetTrigger(_animIDFullBodyAttack);
                        characterAnimator.SetTrigger(_animIDFullBodyAttack);
                    }
                }
            }

            float swingVol = equippedWeapon == WeaponType.Axe ? 0.68f : 0.55f;
            AudioManager.Instance?.PlayRandomSFXWithPitch(
                AudioManager.Instance.swingWhooshClips,
                swingVol,
                GetWeaponAudioPitch(equippedWeapon, _currentComboStep),
                0.05f);
        }

        private int GetBaseComboDamage(WeaponType weapon, int comboStep)
        {
            int idx = Mathf.Max(0, comboStep - 1);
            switch (weapon)
            {
                case WeaponType.Sword:
                    if (swordComboDamage != null && swordComboDamage.Length > 0)
                        return swordComboDamage[Mathf.Min(idx, swordComboDamage.Length - 1)];
                    return idx == 0 ? 30 : (idx == 1 ? 35 : 40);
                case WeaponType.Spear:
                    if (spearComboDamage != null && spearComboDamage.Length > 0)
                        return spearComboDamage[Mathf.Min(idx, spearComboDamage.Length - 1)];
                    return idx == 2 ? 45 : 25;
                case WeaponType.Axe:
                    if (axeComboDamage != null && axeComboDamage.Length > 0)
                        return axeComboDamage[Mathf.Min(idx, axeComboDamage.Length - 1)];
                    return idx == 0 ? 65 : 85;
                default:
                    return 30;
            }
        }

        private string GetComboAttackLabel()
        {
            if (equippedWeapon == WeaponType.Sword)
            {
                return _currentComboStep == 1 ? "Sword Combo 1/3 (Diagonal Slash)" :
                       (_currentComboStep == 2 ? "Sword Combo 2/3 (Cross Slash)" : "Sword Combo 3/3 (High Spin Finisher)");
            }

            if (equippedWeapon == WeaponType.Spear)
            {
                return _currentComboStep == 1 ? "Spear Combo 1/3 (Lunge Thrust)" :
                       (_currentComboStep == 2 ? "Spear Combo 2/3 (Wide Sweep)" : "Spear Combo 3/3 (360° WHIRLWIND)");
            }

            return _currentComboStep == 1 ? "Axe Combo 1/2 (Backhand Cleave)" : "Axe Combo 2/2 (Crushing Slam)";
        }

        private void PerformMeleeHitDetection()
        {
            bool isSpearWhirlwind = equippedWeapon == WeaponType.Spear && _currentComboStep == 3;
            float effectiveRange = equippedWeapon == WeaponType.Spear ? spearAttackRange :
                                   (equippedWeapon == WeaponType.Axe ? axeAttackRange : swordAttackRange);
            int baseDamage = GetBaseComboDamage(equippedWeapon, _currentComboStep);

            Vector3 chest = transform.position + Vector3.up * 1.0f;
            Vector3 hitCenter;
            Collider[] hits;

            if (isSpearWhirlwind)
            {
                hitCenter = chest;
                hits = Physics.OverlapSphere(hitCenter, spearWhirlwindRadius, enemyHitLayers, QueryTriggerInteraction.Ignore);
            }
            else
            {
                hitCenter = chest + transform.forward * Mathf.Max(0.5f, effectiveRange - attackRadius);
                hits = Physics.OverlapCapsule(chest + transform.forward * 0.5f, hitCenter, attackRadius, enemyHitLayers, QueryTriggerInteraction.Ignore);
            }

            bool hitEnemy = false;
            bool hitSurface = false;
            Vector3 surfaceSparkPos = hitCenter;
            HashSet<EnemyCombatTarget> processedTargets = new HashSet<EnemyCombatTarget>();

            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(transform)) continue;

                var enemy = hit.GetComponentInParent<EnemyDetection>();
                var combatTarget = hit.GetComponentInParent<EnemyCombatTarget>();
                if (enemy != null || combatTarget != null)
                {
                    if (combatTarget == null && enemy != null)
                    {
                        combatTarget = enemy.gameObject.AddComponent<EnemyCombatTarget>();
                    }

                    if (combatTarget != null && !combatTarget.IsDead && !processedTargets.Contains(combatTarget))
                    {
                        processedTargets.Add(combatTarget);
                        hitEnemy = true;

                        bool isBruteOrBoss = combatTarget.maxHealth >= 250;
                        bool isStealthBackstab = difficultyMode == DifficultyMode.Easy && IsCrouching && combatTarget.CanBeStealthBackstabbed(transform);
                        int finalDamage = baseDamage;
                        string bonusTag = "";

                        if (isStealthBackstab)
                        {
                            finalDamage = isBruteOrBoss ? 150 : Mathf.Max(100, combatTarget.currentHealth);
                            bonusTag = " [STEALTH BACKSTAB!]";
                        }
                        else
                        {
                            if (equippedWeapon == WeaponType.Axe && isBruteOrBoss && !combatTarget.isBoss)
                            {
                                finalDamage = Mathf.RoundToInt(finalDamage * 1.25f);
                                combatTarget.ApplyParryStagger(0.75f);
                                bonusTag += " [1.25x BRUTE CLEAVE]";
                            }

                            if (combatTarget.IsStaggered)
                            {
                                finalDamage = Mathf.RoundToInt(finalDamage * 1.75f);
                                bonusTag += " [1.75x PARRY STAGGER]";
                            }
                        }

                        if (_attackBuffTimer > 0f)
                        {
                            finalDamage = Mathf.RoundToInt(finalDamage * 1.5f);
                            bonusTag += " [ATK+50%]";
                        }

                        combatTarget.TakeDamage(finalDamage, isStealthBackstab);

                        if (AudioManager.Instance != null)
                        {
                            float weaponPitch = GetWeaponAudioPitch(equippedWeapon, _currentComboStep);
                            if (isStealthBackstab && AudioManager.Instance.stealthCritHitClip != null)
                            {
                                AudioManager.Instance.PlaySFXWithPitch(AudioManager.Instance.stealthCritHitClip, 0.90f, 0.96f, 0.03f);
                            }
                            else if ((equippedWeapon == WeaponType.Axe || _currentComboStep == 3) &&
                                     AudioManager.Instance.heavyMeleeHitClips != null &&
                                     AudioManager.Instance.heavyMeleeHitClips.Length > 0)
                            {
                                AudioManager.Instance.PlayRandomSFXWithPitch(AudioManager.Instance.heavyMeleeHitClips, 0.85f, weaponPitch, 0.05f);
                            }
                            else
                            {
                                AudioManager.Instance.PlayRandomSFXWithPitch(AudioManager.Instance.lightMeleeHitClips, 0.80f, weaponPitch, 0.05f);
                            }
                        }

                        if (isStealthBackstab)
                        {
                            TriggerCameraShake(0.38f, 0.20f);
                            TriggerHitstop(0.075f, 0.06f);
                        }
                        else if (equippedWeapon == WeaponType.Axe)
                        {
                            TriggerCameraShake(0.30f, 0.17f);
                            TriggerHitstop(0.060f, 0.08f);
                        }
                        else if (_currentComboStep == 3)
                        {
                            TriggerCameraShake(0.28f, 0.16f);
                            TriggerHitstop(0.045f, 0.10f);
                        }
                        else
                        {
                            TriggerCameraShake(0.14f, 0.09f);
                            TriggerHitstop(0.025f, 0.15f);
                        }

                        string targetName = (enemy != null ? enemy.name : combatTarget.name).Replace("Enemy_", "");
                        string statusSuffix = combatTarget.IsDead ? " -> DEFEATED!" : $" ({combatTarget.currentHealth}/{combatTarget.maxHealth} HP)";
                        LastHitMessage = $"{GetComboAttackLabel()}: Hit {targetName} for {finalDamage} DMG{bonusTag}!{statusSuffix}";
                        _lastHitMessageTime = Time.time;

                        if (!isSpearWhirlwind)
                        {
                            break;
                        }
                    }
                }
                else
                {
                    hitSurface = true;
                    bool supportsClosestPoint = hit is BoxCollider || hit is SphereCollider || hit is CapsuleCollider || (hit is MeshCollider mc && mc.convex);
                    surfaceSparkPos = supportsClosestPoint ? hit.ClosestPoint(hitCenter) : hit.bounds.ClosestPoint(hitCenter);
                }
            }

            if (!hitEnemy)
            {
                if (hitSurface)
                {
                    EnemyCombatTarget.SpawnHitSparkBurst(surfaceSparkPos);
                    AudioManager.Instance?.PlaySFX(AudioManager.Instance.surfaceHitClip, 0.45f, randomizePitch: true);
                }

                LastHitMessage = $"{GetComboAttackLabel()} ({baseDamage} Base DMG)";
                _lastHitMessageTime = Time.time;
            }
        }

        public void OnEnemyAttackStrike(EnemyCombatTarget attacker, int incomingDamage)
        {
            OnEnemyAttackStrike(attacker, incomingDamage, true);
        }

        public void OnEnemyAttackStrike(EnemyCombatTarget attacker, int incomingDamage, bool parryable)
        {
            if (IsDead) return;
            if (attacker != null && attacker.IsDead) return;
            if (incomingDamage <= 0) return;

            string attackerName = attacker != null ? attacker.name.Replace("Enemy_", "") : "Enemy";

            // 1. Invulnerability Potion
            if (_invulnerabilityBuffTimer > 0f)
            {
                EnemyCombatTarget.SpawnHitSparkBurst(transform.position + Vector3.up * 1.2f + transform.forward * 0.4f, 18);
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.blockImpactClip, 0.55f);
                LastHitMessage = $"INVULNERABLE! Blocked {attackerName}'s attack (0 DMG)!";
                _lastHitMessageTime = Time.time;
                return;
            }

            // 2. Easy Mode Perfect Parry
            if (parryable && difficultyMode == DifficultyMode.Easy && _parryWindowTimer > 0f)
            {
                _parryWindowTimer = 0f;
                if (attacker != null)
                {
                    attacker.ApplyParryStagger(1.8f);
                }
                else
                {
                    EnemyCombatTarget.SpawnHitSparkBurst(transform.position + Vector3.up * 1.25f + transform.forward * 0.45f, 24);
                }

                AudioManager.Instance?.PlaySFX(AudioManager.Instance.perfectParryClip, 0.90f);
                TriggerCameraShake(0.35f, 0.18f);
                TriggerHitstop(0.065f, 0.06f);
                LastHitMessage = $"PERFECT PARRY on {attackerName}! 0 DMG — Enemy Staggered (1.75x Bonus DMG)!";
                _lastHitMessageTime = Time.time;
                return;
            }

            // 3. Damage Scaling (Base * Room Progression * Easy 0.6x / Hard 1.0x * Block)
            int scaledDamage;
            bool blockedHit = parryable && difficultyMode == DifficultyMode.Easy && IsBlocking;
            float difficultyScale = difficultyMode == DifficultyMode.Easy ? 0.6f : 1.0f;

            if (blockedHit)
            {
                float blockFactor = (attacker != null && attacker.isBoss) ? 0.25f : 0.20f;
                scaledDamage = Mathf.Max(1, Mathf.RoundToInt(incomingDamage * difficultyScale * blockFactor));
            }
            else
            {
                scaledDamage = Mathf.Max(1, Mathf.RoundToInt(incomingDamage * difficultyScale));
            }

            // 4. Defense+ Potion
            if (_defenseBuffTimer > 0f)
            {
                scaledDamage = Mathf.Max(1, Mathf.RoundToInt(scaledDamage * 0.5f));
            }

            currentHealth = Mathf.Max(0, currentHealth - scaledDamage);
            _damageFlashTimer = blockedHit ? 0.12f : 0.30f;

            if (currentHealth <= 0)
            {
                TriggerPlayerDeath();
            }
            else if (blockedHit)
            {
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.blockImpactClip, 0.70f);
                TriggerCameraShake(0.15f, 0.10f);
                EnemyCombatTarget.SpawnHitSparkBurst(transform.position + Vector3.up * 1.15f + transform.forward * 0.4f, 12);
                LastHitMessage = $"BLOCKED {attackerName}! Reduced to {scaledDamage} DMG ({currentHealth}/{maxHealth} HP)";
            }
            else
            {
                if (characterAnimator != null)
                {
                    characterAnimator.SetInteger(_animIDHitIndex, Random.Range(0, 3));
                    characterAnimator.SetTrigger(_animIDHit);
                }

                AudioManager.Instance?.PlayRandomSFX(AudioManager.Instance.playerHurtClips, 0.75f, randomizePitch: true);
                TriggerCameraShake(0.32f, 0.18f);
                string modeLabel = difficultyMode == DifficultyMode.Easy ? "Easy" : "Hard";
                LastHitMessage = $"Took {scaledDamage} DMG [{modeLabel}] from {attackerName}! ({currentHealth}/{maxHealth} HP)";
            }

            _lastHitMessageTime = Time.time;
        }

        private void TriggerPlayerDeath()
        {
            if (IsDead) return;
            IsDead = true;
            _deathTimer = 0f;
            IsAttacking = false;
            IsBlocking = false;
            _parryWindowTimer = 0f;
            _wasThirdPersonBeforeDeath = isThirdPersonView;

            isThirdPersonView = true;
            ApplyCameraViewMode();

            if (firstPersonController != null)
            {
                firstPersonController.enabled = false;
            }

            if (characterAnimator != null)
            {
                characterAnimator.SetInteger(_animIDDeathIndex, Random.Range(0, 2));
                characterAnimator.ResetTrigger(_animIDDeath);
                characterAnimator.SetTrigger(_animIDDeath);
            }

            // Play both the lose fanfare and player death/hurt sound simultaneously
            // Play both the dedicated player death SFX and the lose fanfare simultaneously
            AudioManager.Instance?.PlayPlayerDeathSound(0.85f, 0.85f);

            TriggerCameraShake(0.45f, 0.28f);
            LastHitMessage = "YOU DIED! Respawning available...";
            _lastHitMessageTime = Time.time;
        }

        public void RespawnAtCheckpoint()
        {
            currentHealth = maxHealth;
            IsDead = false;
            _deathTimer = 0f;
            IsAttacking = false;
            IsBlocking = false;
            _invulnerabilityBuffTimer = 2.0f;

            if (characterController != null)
            {
                characterController.enabled = false;
                transform.SetPositionAndRotation(_checkpointPos, _checkpointRot);
                characterController.enabled = true;
            }
            else
            {
                transform.SetPositionAndRotation(_checkpointPos, _checkpointRot);
            }

            isThirdPersonView = _wasThirdPersonBeforeDeath;
            if (firstPersonController != null)
            {
                firstPersonController.enabled = true;
            }

            ApplyCameraViewMode();

            if (characterAnimator != null)
            {
                characterAnimator.ResetTrigger(_animIDDeath);
                characterAnimator.Play("Idle Walk Run Blend", 0, 0f);
                if (characterAnimator.layerCount > 1)
                {
                    characterAnimator.Play("Upper Empty", 1, 0f);
                }
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            AudioManager.Instance?.PlayRandomSFX(AudioManager.Instance.potionDrinkClips, 0.70f);
            LastHitMessage = "Respawned at Checkpoint (2.0s Invulnerability)";
            _lastHitMessageTime = Time.time;
        }

        // Public button hooks for Inspector-driven Death UI Canvas
        public void RestartCurrentRoom()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        public void ReturnToMainMenu(string mainMenuSceneName = "MainMenuScene")
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(mainMenuSceneName);
        }

        private void UpdateLocomotionAndAnimator()
        {
            if (characterAnimator == null || firstPersonController == null || starterInputs == null) return;

            firstPersonController.DecoupleCameraYawFromBody = isThirdPersonView;
            firstPersonController.RotateBodyTowardMoveInThirdPerson = false;

            Vector2 moveInput = starterInputs.move;
            if (isThirdPersonView)
            {
                float yawDelta = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, firstPersonController.CameraYaw));
                if (moveInput.sqrMagnitude > 0.001f || IsAttacking || IsBlocking || yawDelta > 48f)
                {
                    float turnRate = (IsAttacking || IsBlocking) ? 18f : (moveInput.sqrMagnitude > 0.001f ? 14f : 7f);
                    Quaternion targetAimRot = Quaternion.Euler(0f, firstPersonController.CameraYaw, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetAimRot, Time.deltaTime * turnRate);
                    if (cameraRoot != null)
                    {
                        cameraRoot.rotation = Quaternion.Euler(cameraRoot.eulerAngles.x, firstPersonController.CameraYaw, 0f);
                    }
                }
            }

            bool isGrounded = firstPersonController.Grounded;
            float dt = Mathf.Max(0.0001f, Time.deltaTime);

            // Use CharacterController velocity directly instead of frame-delta position subtraction
            // (prevents high-FPS build jitter when Update order differs from FirstPersonController)
            Vector3 ccVel = characterController != null ? characterController.velocity : Vector3.zero;
            ccVel.y = 0f;

            // Fallback to input-derived planar velocity if CharacterController velocity hasn't updated yet this frame
            Vector3 inputWorldDir = (transform.right * moveInput.x + transform.forward * moveInput.y);
            if (inputWorldDir.sqrMagnitude > 1f) inputWorldDir.Normalize();
            float expectedMaxSpeed = IsCrouching ? crouchMoveSpeed : (starterInputs.sprint ? normalSprintSpeed : normalWalkSpeed);
            Vector3 expectedVel = inputWorldDir * expectedMaxSpeed;

            Vector3 actualPlanarVel = (moveInput.sqrMagnitude > 0.01f && ccVel.sqrMagnitude < 0.01f)
                ? expectedVel
                : ccVel;

            Vector3 localVel = transform.InverseTransformDirection(actualPlanarVel);
            float actualSpeed = actualPlanarVel.magnitude;

            float targetSpeed = 0f;
            float targetMoveX = 0f;
            float targetMoveZ = 0f;

            if (moveInput.sqrMagnitude >= 0.01f || actualSpeed >= 0.12f)
            {
                targetSpeed = actualSpeed;
                targetMoveX = localVel.x;
                targetMoveZ = localVel.z;
            }

            if (targetSpeed > 0.05f)
            {
                float lerpStep = Mathf.Clamp01(dt * 14f);
                _animationBlend = Mathf.Lerp(_animationBlend, targetSpeed, lerpStep);
                _moveXBlend = Mathf.Lerp(_moveXBlend, targetMoveX, lerpStep);
                _moveZBlend = Mathf.Lerp(_moveZBlend, targetMoveZ, lerpStep);
            }
            else
            {
                float stopStep = dt * 14f;
                _animationBlend = Mathf.MoveTowards(_animationBlend, 0f, stopStep);
                _moveXBlend = Mathf.MoveTowards(_moveXBlend, 0f, stopStep);
                _moveZBlend = Mathf.MoveTowards(_moveZBlend, 0f, stopStep);
            }

            if (_animationBlend < 0.05f) _animationBlend = 0f;
            if (Mathf.Abs(_moveXBlend) < 0.05f) _moveXBlend = 0f;
            if (Mathf.Abs(_moveZBlend) < 0.05f) _moveZBlend = 0f;

            float motionSpeed = 1.0f;
            if (_animationBlend >= 0.10f)
            {
                float refSpeed = IsCrouching
                    ? crouchMoveSpeed
                    : (starterInputs.sprint ? normalSprintSpeed : normalWalkSpeed);
                motionSpeed = Mathf.Clamp(_animationBlend / Mathf.Max(0.1f, refSpeed), 0.85f, 1.15f);
            }

            characterAnimator.SetFloat(_animIDSpeed, _animationBlend);
            characterAnimator.SetFloat(_animIDMoveX, _moveXBlend);
            characterAnimator.SetFloat(_animIDMoveZ, _moveZBlend);
            characterAnimator.SetFloat(_animIDMotionSpeed, motionSpeed);
            characterAnimator.SetBool(_animIDGrounded, isGrounded);
            characterAnimator.SetBool(_animIDIsCrouching, IsCrouching);
            characterAnimator.SetBool(_animIDIsBlocking, IsBlocking);
            characterAnimator.SetInteger(_animIDWeaponType, (int)equippedWeapon);
            characterAnimator.SetInteger(_animIDComboStep, Mathf.Max(1, _currentComboStep));

            bool jumpTriggered = firstPersonController.JumpTriggeredThisFrame;
            if (jumpTriggered)
            {
                firstPersonController.JumpTriggeredThisFrame = false;
            }

            characterAnimator.SetBool(_animIDJump, false);
            characterAnimator.SetBool(_animIDFreeFall, false);

            if (jumpTriggered && !IsCrouching)
            {
                if (characterAnimator.HasState(0, Animator.StringToHash("JumpStart")))
                {
                    characterAnimator.CrossFadeInFixedTime("JumpStart", 0.06f, 0, 0.12f);
                }
                AudioManager.Instance?.PlaySFX(AudioManager.Instance.jumpClip, 0.38f);
            }

            if (!_wasGrounded && isGrounded && AudioManager.Instance != null && AudioManager.Instance.landClip != null)
            {
                AudioManager.Instance.PlaySFX(AudioManager.Instance.landClip, footstepVolume);
            }

            _wasGrounded = isGrounded;
        }

        private void UpdateFootstepAudio()
        {
            if (firstPersonController == null || !firstPersonController.Grounded || starterInputs == null) return;
            if (AudioManager.Instance == null || starterInputs.move == Vector2.zero || _animationBlend <= 0.25f ||
                AudioManager.Instance.footstepClips == null || AudioManager.Instance.footstepClips.Length == 0)
            {
                _stepCycleTimer = 0f;
                return;
            }

            float speed = IsCrouching ? crouchMoveSpeed : (starterInputs.sprint ? normalSprintSpeed : normalWalkSpeed);
            float stepInterval = IsCrouching ? 0.65f : (starterInputs.sprint ? 0.34f : 0.48f);

            _stepCycleTimer += Time.deltaTime;
            if (_stepCycleTimer >= stepInterval && speed > 0.1f)
            {
                _stepCycleTimer = 0f;
                float vol = IsCrouching ? footstepVolume * 0.4f : footstepVolume;
                AudioManager.Instance.PlayRandomSFX(AudioManager.Instance.footstepClips, vol, randomizePitch: true);
            }
        }

        private void ApplyProceduralModelAndFingerGrip()
        {
            bool usingFpArmOnlyMesh = !isThirdPersonView && firstPersonRightArmMesh != null && bodySkinnedMeshRenderer != null;

            if (characterModelRoot != null)
            {
                Quaternion spinRot = Quaternion.identity;
                if (!_hasAuthoredArmedAnims && _isWhirlwindSpinning && IsAttacking)
                {
                    float spinProgress = Mathf.Clamp01(_attackTimer / Mathf.Max(0.01f, _attackDuration));
                    float spinAngle = Mathf.SmoothStep(0f, 360f, spinProgress);
                    spinRot = Quaternion.Euler(0f, spinAngle, 0f);
                }

                if (isThirdPersonView || usingFpArmOnlyMesh)
                {
                    characterModelRoot.localPosition = Vector3.zero;
                    characterModelRoot.localRotation = isThirdPersonView ? spinRot : Quaternion.identity;
                }
                else
                {
                    characterModelRoot.localPosition = new Vector3(0f, -0.22f - 0.30f * _crouchWeight, -0.38f);
                    characterModelRoot.localRotation = Quaternion.identity;
                }
            }

            if (_headBone != null)
            {
                _headBone.localScale = (isThirdPersonView || usingFpArmOnlyMesh) ? Vector3.one : Vector3.one * 0.001f;
            }

            if (_hipsBone != null && characterModelRoot != null)
            {
                if (_hipsBone.parent != null && _hipsBone.parent != characterModelRoot)
                {
                    _hipsBone.parent.localPosition = new Vector3(0f, 0.028f, 0f);
                    _hipsBone.parent.localRotation = Quaternion.identity;
                }

                Vector3 hipsLocal = characterModelRoot.InverseTransformPoint(_hipsBone.position);
                Vector2 hipsXZ = new Vector2(hipsLocal.x, hipsLocal.z);
                if (hipsXZ.magnitude > 0.06f)
                {
                    hipsXZ = hipsXZ.normalized * 0.06f;
                    hipsLocal.x = hipsXZ.x;
                    hipsLocal.z = hipsXZ.y;
                }
                if (firstPersonController == null || firstPersonController.Grounded)
                {
                    float minHipsY = IsCrouching ? 0.50f : 0.82f;
                    hipsLocal.y = Mathf.Clamp(hipsLocal.y, minHipsY, 0.98f);
                }
                _hipsBone.position = characterModelRoot.TransformPoint(hipsLocal);
            }

            bool isSyntyXAxisRig = _rightHandBone != null && Mathf.Abs(_rightHandBone.localPosition.x) > Mathf.Abs(_rightHandBone.localPosition.y);

            if (!_hasAuthoredArmedAnims && isThirdPersonView && _rightUpperArmBone != null && _rightLowerArmBone != null && _rightHandBone != null)
            {
                Vector3 rArmAxis = _rightHandBone.localPosition.sqrMagnitude > 0.0001f ? _rightHandBone.localPosition.normalized : Vector3.right;
                Vector3 rPalmAxis = isSyntyXAxisRig ? Vector3.up : Vector3.left;
                Quaternion socketLocalRot = rightHandWeaponSocket != null
                    ? rightHandWeaponSocket.localRotation
                    : Quaternion.LookRotation(Vector3.right, Vector3.back) * Quaternion.Euler(18f, 0f, 0f);

                if (!IsAttacking)
                {
                    _tpCarryPoseWeight = Mathf.MoveTowards(_tpCarryPoseWeight, 1f, Time.deltaTime * 9f);
                    float locoRatio = Mathf.Clamp01(_animationBlend / Mathf.Max(0.1f, normalSprintSpeed));
                    float swingFreq = (starterInputs != null && starterInputs.sprint) ? 10.5f : 7.2f;
                    float swing = Mathf.Sin(Time.time * swingFreq) * 0.10f * locoRatio;

                    Vector3 carryUpperDir = transform.TransformDirection(
                        new Vector3(0.24f + 0.04f * _crouchWeight, -0.92f + 0.06f * _crouchWeight, -0.04f + swing * 0.45f).normalized);
                    Vector3 carryForearmDir = transform.TransformDirection(
                        new Vector3(0.14f, -0.22f + swing * 0.25f, 0.96f).normalized);
                    Quaternion carryWeaponLocalRot = equippedWeapon == WeaponType.Spear
                        ? Quaternion.Euler(46f + swing * 12f, -6f, -10f)
                        : (equippedWeapon == WeaponType.Axe ? Quaternion.Euler(28f + swing * 10f, -10f, -14f) : Quaternion.Euler(32f + swing * 10f, -8f, -12f));

                    if (_blockBlendWeight > 0.005f)
                    {
                        Vector3 guardUpperDir = transform.TransformDirection(new Vector3(0.16f, -0.64f, 0.75f).normalized);
                        Vector3 guardForearmDir = transform.TransformDirection(new Vector3(-0.52f, 0.40f, 0.75f).normalized);
                        Quaternion guardWeaponLocalRot = Quaternion.Euler(16f, -42f, 48f);

                        carryUpperDir = Vector3.Slerp(carryUpperDir, guardUpperDir, _blockBlendWeight);
                        carryForearmDir = Vector3.Slerp(carryForearmDir, guardForearmDir, _blockBlendWeight);
                        carryWeaponLocalRot = Quaternion.Slerp(carryWeaponLocalRot, guardWeaponLocalRot, _blockBlendWeight);
                    }

                    Quaternion targetWeaponWorldRot = transform.rotation * carryWeaponLocalRot;
                    Quaternion targetHandWorldRot = targetWeaponWorldRot * Quaternion.Inverse(socketLocalRot);
                    Quaternion targetUpperWorldRot = AlignBoneAxisWithWorldDir(rArmAxis, rPalmAxis, carryUpperDir, -transform.forward);
                    Quaternion targetForearmWorldRot = AlignBoneAxisWithWorldDir(rArmAxis, rPalmAxis, carryForearmDir, targetHandWorldRot * rPalmAxis);

                    _rightUpperArmBone.rotation = Quaternion.Slerp(_rightUpperArmBone.rotation, targetUpperWorldRot, _tpCarryPoseWeight);
                    _rightLowerArmBone.rotation = Quaternion.Slerp(_rightLowerArmBone.rotation, targetForearmWorldRot, _tpCarryPoseWeight);
                    _rightHandBone.rotation = Quaternion.Slerp(_rightHandBone.rotation, targetHandWorldRot, _tpCarryPoseWeight);
                }
                else
                {
                    _tpCarryPoseWeight = 0f;
                    if (_currentComboStep == 2)
                    {
                        float normTime = Mathf.Clamp01(_attackTimer / Mathf.Max(0.01f, _attackDuration));
                        float arcWeight = Mathf.Sin(normTime * Mathf.PI);
                        _rightUpperArmBone.localRotation *= Quaternion.Euler(14f * arcWeight, -28f * arcWeight, 22f * arcWeight);
                    }
                }
            }

            Quaternion rightFingerCurl = isSyntyXAxisRig ? Quaternion.Euler(0f, 0f, 68f) : Quaternion.Euler(0f, 0f, 62f);
            for (int i = 0; i < _rightFingerBones.Count; i++)
            {
                if (_rightFingerBones[i] != null) _rightFingerBones[i].localRotation = rightFingerCurl;
            }

            Quaternion rightThumbCurl = isSyntyXAxisRig ? Quaternion.Euler(18f, -24f, 38f) : Quaternion.Euler(25f, 0f, 38f);
            for (int i = 0; i < _rightThumbBones.Count; i++)
            {
                if (_rightThumbBones[i] != null) _rightThumbBones[i].localRotation *= rightThumbCurl;
            }
        }

        private static Quaternion AlignBoneAxisWithWorldDir(Vector3 boneLocalAxis, Vector3 localPerpAxis, Vector3 worldDir, Vector3 worldPerp)
        {
            if (boneLocalAxis.sqrMagnitude < 0.0001f) boneLocalAxis = Vector3.right;
            boneLocalAxis.Normalize();

            localPerpAxis = Vector3.ProjectOnPlane(localPerpAxis, boneLocalAxis);
            if (localPerpAxis.sqrMagnitude < 0.0001f)
            {
                localPerpAxis = Mathf.Abs(boneLocalAxis.y) < 0.9f ? Vector3.up : Vector3.forward;
            }
            localPerpAxis.Normalize();

            if (worldDir.sqrMagnitude < 0.0001f) worldDir = Vector3.forward;
            worldDir.Normalize();

            worldPerp = Vector3.ProjectOnPlane(worldPerp, worldDir);
            if (worldPerp.sqrMagnitude < 0.0001f) worldPerp = Vector3.up;
            worldPerp.Normalize();

            return Quaternion.LookRotation(worldPerp, worldDir) * Quaternion.Inverse(Quaternion.LookRotation(localPerpAxis, boneLocalAxis));
        }

        private float ComputeFirstPersonWallPushback(Transform camTransform)
        {
            if (camTransform == null) return 0f;
            float sphereRadius = 0.14f;
            float maxCheckDist = 0.78f;

            RaycastHit[] hits = Physics.SphereCastAll(
                camTransform.position, sphereRadius, camTransform.forward, maxCheckDist, ~0, QueryTriggerInteraction.Ignore);

            float closestWallDist = maxCheckDist;
            bool foundWall = false;

            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitTransform = hits[i].transform;
                if (hitTransform == null) continue;
                if (hitTransform.IsChildOf(transform)) continue;
                if (hitTransform.GetComponentInParent<EnemyCombatTarget>() != null) continue;
                if (hitTransform.GetComponentInParent<EnemyDetection>() != null) continue;

                if (hits[i].distance < closestWallDist)
                {
                    closestWallDist = hits[i].distance;
                    foundWall = true;
                }
            }

            if (!foundWall) return 0f;
            return Mathf.Clamp01(1f - ((closestWallDist - 0.18f) / (maxCheckDist - 0.18f)));
        }

        private void EvaluateFirstPersonAttackPose(float normalizedTime, out Vector3 posOffset, out Quaternion rotOffset)
        {
            float t = Mathf.Clamp01(normalizedTime);
            int step = Mathf.Max(1, _currentComboStep);

            if (equippedWeapon == WeaponType.Sword)
            {
                Vector3 windupPos; Quaternion windupRot; Vector3 strikePos; Quaternion strikeRot;
                if (step == 1)
                {
                    windupPos = new Vector3(0.11f, 0.09f, -0.05f); windupRot = Quaternion.Euler(-22f, 26f, 28f);
                    strikePos = new Vector3(-0.34f, -0.06f, 0.14f); strikeRot = Quaternion.Euler(52f, -64f, -56f);
                }
                else if (step == 2)
                {
                    windupPos = new Vector3(-0.28f, -0.04f, -0.02f); windupRot = Quaternion.Euler(18f, -48f, -44f);
                    strikePos = new Vector3(0.22f, 0.06f, 0.16f); strikeRot = Quaternion.Euler(46f, 52f, 48f);
                }
                else
                {
                    windupPos = new Vector3(-0.04f, 0.20f, -0.06f); windupRot = Quaternion.Euler(-40f, 6f, -6f);
                    strikePos = new Vector3(-0.08f, -0.18f, 0.20f); strikeRot = Quaternion.Euler(78f, -18f, -14f);
                }

                if (t < 0.22f)
                {
                    float p = Mathf.SmoothStep(0f, 1f, t / 0.22f);
                    posOffset = Vector3.Lerp(Vector3.zero, windupPos, p);
                    rotOffset = Quaternion.Slerp(Quaternion.identity, windupRot, p);
                }
                else if (t < 0.54f)
                {
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.22f) / 0.32f);
                    posOffset = Vector3.Lerp(windupPos, strikePos, p) + new Vector3(0f, 0.03f * Mathf.Sin(p * Mathf.PI), 0.08f * Mathf.Sin(p * Mathf.PI));
                    rotOffset = Quaternion.Slerp(windupRot, strikeRot, p);
                }
                else
                {
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.54f) / 0.46f);
                    posOffset = Vector3.Lerp(strikePos, Vector3.zero, p);
                    rotOffset = Quaternion.Slerp(strikeRot, Quaternion.identity, p);
                }
            }
            else if (equippedWeapon == WeaponType.Spear)
            {
                Vector3 windupPos; Quaternion windupRot; Vector3 thrustPos; Quaternion thrustRot;
                if (step == 1)
                {
                    windupPos = new Vector3(0.08f, -0.04f, -0.15f); windupRot = Quaternion.Euler(18f, 12f, 10f);
                    thrustPos = new Vector3(-0.08f, 0.03f, 0.32f); thrustRot = Quaternion.Euler(64f, -18f, -16f);
                }
                else if (step == 2)
                {
                    windupPos = new Vector3(0.16f, 0.04f, -0.06f); windupRot = Quaternion.Euler(-12f, 34f, 32f);
                    thrustPos = new Vector3(-0.36f, -0.02f, 0.18f); thrustRot = Quaternion.Euler(48f, -72f, -62f);
                }
                else
                {
                    windupPos = new Vector3(-0.26f, 0.05f, 0.04f); windupRot = Quaternion.Euler(22f, -64f, -54f);
                    thrustPos = new Vector3(0.24f, 0.02f, 0.22f); thrustRot = Quaternion.Euler(52f, 68f, 58f);
                }

                if (t < 0.22f)
                {
                    float p = Mathf.SmoothStep(0f, 1f, t / 0.22f);
                    posOffset = Vector3.Lerp(Vector3.zero, windupPos, p);
                    rotOffset = Quaternion.Slerp(Quaternion.identity, windupRot, p);
                }
                else if (t < 0.56f)
                {
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.22f) / 0.34f);
                    float arcZ = step == 3 ? 0.14f : 0.06f;
                    posOffset = Vector3.Lerp(windupPos, thrustPos, p) + new Vector3(0.06f * Mathf.Sin(p * Mathf.PI), 0f, arcZ * Mathf.Sin(p * Mathf.PI));
                    rotOffset = Quaternion.Slerp(windupRot, thrustRot, p);
                }
                else
                {
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.56f) / 0.44f);
                    posOffset = Vector3.Lerp(thrustPos, Vector3.zero, p);
                    rotOffset = Quaternion.Slerp(thrustRot, Quaternion.identity, p);
                }
            }
            else
            {
                Vector3 windupPos; Quaternion windupRot; Vector3 cleavePos; Quaternion cleaveRot;
                if (step == 1)
                {
                    windupPos = new Vector3(0.14f, 0.10f, -0.08f); windupRot = Quaternion.Euler(-24f, 36f, 34f);
                    cleavePos = new Vector3(-0.34f, -0.08f, 0.18f); cleaveRot = Quaternion.Euler(58f, -68f, -58f);
                }
                else
                {
                    windupPos = new Vector3(-0.04f, 0.24f, -0.08f); windupRot = Quaternion.Euler(-46f, 8f, -10f);
                    cleavePos = new Vector3(-0.10f, -0.20f, 0.20f); cleaveRot = Quaternion.Euler(82f, -20f, -14f);
                }

                if (t < 0.26f)
                {
                    float p = Mathf.SmoothStep(0f, 1f, t / 0.26f);
                    posOffset = Vector3.Lerp(Vector3.zero, windupPos, p);
                    rotOffset = Quaternion.Slerp(Quaternion.identity, windupRot, p);
                }
                else if (t < 0.56f)
                {
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.26f) / 0.30f);
                    posOffset = Vector3.Lerp(windupPos, cleavePos, p) + new Vector3(0f, 0f, 0.09f * Mathf.Sin(p * Mathf.PI));
                    rotOffset = Quaternion.Slerp(windupRot, cleaveRot, p);
                }
                else
                {
                    float p = Mathf.SmoothStep(0f, 1f, (t - 0.56f) / 0.44f);
                    posOffset = Vector3.Lerp(cleavePos, Vector3.zero, p);
                    rotOffset = Quaternion.Slerp(cleaveRot, Quaternion.identity, p);
                }
            }
        }

        private void UpdateFirstPersonArmsAndWeaponPose()
        {
            if (isThirdPersonView) return;
            if (_rightHandBone == null || _rightLowerArmBone == null) return;
            if (mainCamera == null) mainCamera = Camera.main;
            Transform camTransform = mainCamera != null ? mainCamera.transform : cameraRoot;
            if (camTransform == null) return;

            Vector3 camEuler = camTransform.eulerAngles;
            if (!_camAnglesInitialized)
            {
                _lastCamYaw = camEuler.y;
                _lastCamPitch = camEuler.x;
                _camAnglesInitialized = true;
            }

            float deltaYaw = Mathf.DeltaAngle(_lastCamYaw, camEuler.y);
            float deltaPitch = Mathf.DeltaAngle(_lastCamPitch, camEuler.x);
            _lastCamYaw = camEuler.y;
            _lastCamPitch = camEuler.x;

            Vector3 targetSwayPos = new Vector3(
                Mathf.Clamp(-deltaYaw * 0.0022f, -0.035f, 0.035f),
                Mathf.Clamp(deltaPitch * 0.0020f, -0.030f, 0.030f),
                0f);
            Vector3 targetSwayRot = new Vector3(
                Mathf.Clamp(-deltaPitch * 0.45f, -7f, 7f),
                Mathf.Clamp(deltaYaw * 0.55f, -9f, 9f),
                Mathf.Clamp(-deltaYaw * 0.65f, -10f, 10f));

            float swayLerp = Mathf.Clamp01(Time.deltaTime * 10f);
            _fpSwayOffset = Vector3.Lerp(_fpSwayOffset, targetSwayPos, swayLerp);
            _fpSwayAngles = Vector3.Lerp(_fpSwayAngles, targetSwayRot, swayLerp);

            bool isMovingOnGround = starterInputs != null && starterInputs.move.sqrMagnitude > 0.01f && firstPersonController != null && firstPersonController.Grounded;
            float targetBobWeight = isMovingOnGround ? 1f : 0f;
            _fpBobBlend = Mathf.MoveTowards(_fpBobBlend, targetBobWeight, Time.deltaTime * 6f);

            float bobFreq = IsCrouching ? 5.5f : ((starterInputs != null && starterInputs.sprint) ? 11.0f : 7.8f);
            float bobAmp = IsCrouching ? 0.007f : ((starterInputs != null && starterInputs.sprint) ? 0.018f : 0.011f);
            _fpBobPhase += Time.deltaTime * bobFreq;

            Vector3 breatheOffset = new Vector3(
                Mathf.Cos(Time.time * 1.1f) * 0.0025f,
                Mathf.Sin(Time.time * 2.2f) * 0.0040f,
                0f);
            Vector3 walkBobOffset = new Vector3(
                Mathf.Cos(_fpBobPhase * 0.5f) * bobAmp,
                Mathf.Abs(Mathf.Sin(_fpBobPhase)) * bobAmp,
                0f) * _fpBobBlend;

            Vector3 basePos = equippedWeapon == WeaponType.Spear ? _fpSpearBaseLocalPos :
                              (equippedWeapon == WeaponType.Axe ? _fpAxeBaseLocalPos : _fpSwordBaseLocalPos);
            Quaternion baseRot = equippedWeapon == WeaponType.Spear ? _fpSpearBaseLocalRot :
                                 (equippedWeapon == WeaponType.Axe ? _fpAxeBaseLocalRot : _fpSwordBaseLocalRot);

            Vector3 crouchPosOffset = new Vector3(-0.02f, -0.025f, -0.015f) * _crouchWeight;
            Quaternion crouchRotOffset = Quaternion.Euler(5f * _crouchWeight, -8f * _crouchWeight, 6f * _crouchWeight);

            Vector3 rGripLocalPos = basePos + crouchPosOffset + breatheOffset + walkBobOffset + _fpSwayOffset;
            Quaternion rGripLocalRot = baseRot * crouchRotOffset * Quaternion.Euler(_fpSwayAngles);

            float targetWallPushback = ComputeFirstPersonWallPushback(camTransform);
            _fpWallPushback = Mathf.Lerp(_fpWallPushback, targetWallPushback, Time.deltaTime * 16f);
            if (_fpWallPushback > 0.005f)
            {
                rGripLocalPos += new Vector3(-0.04f, 0.07f, -0.22f) * _fpWallPushback;
                rGripLocalRot = rGripLocalRot * Quaternion.Euler(-26f * _fpWallPushback, -12f * _fpWallPushback, 10f * _fpWallPushback);
            }

            if (_blockBlendWeight > 0.005f && !IsAttacking)
            {
                float parryFlick = _parryWindowTimer > 0f ? Mathf.Sin(Mathf.Clamp01(_parryWindowTimer / Mathf.Max(0.01f, perfectParryWindow)) * Mathf.PI) : 0f;
                Vector3 guardPosOffset = new Vector3(-0.14f, 0.09f + 0.03f * parryFlick, -0.04f);
                Quaternion guardRotOffset = Quaternion.Euler(-14f - 10f * parryFlick, -36f, 44f);
                rGripLocalPos = Vector3.Lerp(rGripLocalPos, basePos + guardPosOffset, _blockBlendWeight);
                rGripLocalRot = Quaternion.Slerp(rGripLocalRot, baseRot * guardRotOffset, _blockBlendWeight);
            }

            if (IsAttacking)
            {
                float normTime = _attackTimer / Mathf.Max(0.01f, _attackDuration);
                EvaluateFirstPersonAttackPose(normTime, out Vector3 swingPos, out Quaternion swingRot);
                rGripLocalPos += swingPos;
                rGripLocalRot = rGripLocalRot * swingRot;
            }

            Vector3 rGripWorldPos = camTransform.TransformPoint(rGripLocalPos);
            Quaternion rGripWorldRot = camTransform.rotation * rGripLocalRot;
            Quaternion socketLocalRot = rightHandWeaponSocket != null
                ? rightHandWeaponSocket.localRotation
                : Quaternion.LookRotation(Vector3.right, Vector3.back) * Quaternion.Euler(18f, 0f, 0f);
            Vector3 socketLocalPos = rightHandWeaponSocket != null
                ? rightHandWeaponSocket.localPosition
                : new Vector3(0.076f, 0.036f, 0.0f);

            Quaternion targetRightHandRot = rGripWorldRot * Quaternion.Inverse(socketLocalRot);
            Vector3 targetRightWristPos = rGripWorldPos - (targetRightHandRot * socketLocalPos);

            Vector3 rArmBoneLocalAxis = _rightHandBone.localPosition.sqrMagnitude > 0.0001f ? _rightHandBone.localPosition.normalized : Vector3.right;
            bool isSyntyRig = Mathf.Abs(rArmBoneLocalAxis.x) > Mathf.Abs(rArmBoneLocalAxis.y);
            Vector3 rPalmLocalAxis = isSyntyRig ? Vector3.up : Vector3.left;

            Vector3 rElbowAnchor = camTransform.TransformPoint(new Vector3(0.36f, -0.38f, 0.12f));
            Vector3 rForearmDir = (targetRightWristPos - rElbowAnchor).normalized;

            _rightLowerArmBone.rotation = AlignBoneAxisWithWorldDir(
                rArmBoneLocalAxis, rPalmLocalAxis, rForearmDir, targetRightHandRot * rPalmLocalAxis);
            _rightLowerArmBone.position += (targetRightWristPos - _rightHandBone.position);
            _rightHandBone.rotation = targetRightHandRot;
        }

        private bool IsStealthBackstabTargetInFront()
        {
            Transform cam = mainCamera != null ? mainCamera.transform : transform;
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            Collider[] nearby = Physics.OverlapSphere(origin + cam.forward * 1.6f, 2.2f, enemyHitLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < nearby.Length; i++)
            {
                if (nearby[i].transform.IsChildOf(transform)) continue;
                var target = nearby[i].GetComponentInParent<EnemyCombatTarget>();
                if (target != null && !target.IsDead && target.CanBeStealthBackstabbed(transform))
                {
                    if (Vector3.Distance(origin, target.transform.position + Vector3.up * 1.0f) <= 3.2f)
                    {
                        return true;
                    }
                }
            }
            return false;
        }
    }
}