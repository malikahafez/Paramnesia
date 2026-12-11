using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Cinemachine;
using StarterAssets;
using GanzSe;
using StealthGame.Player;

namespace StealthGame.Editor
{
    [InitializeOnLoad]
    public static class PlayerCharacterSetup
    {
        public const int TargetSetupVersion = 19;

        private const string AnimFolder = "Assets/Animations/Player";
        private const string SourceAnimFolder = "Assets/Animations/Player/Source";
        private const string ControllerPath = AnimFolder + "/PlayerCharacter.controller";
        private const string UpperBodyMaskPath = AnimFolder + "/PlayerUpperBody.mask";
        private const string FpRightArmMeshAssetPath = "Assets/Prefabs/Player/PlayerFPRightArmMesh.asset";
        private const string SourceControllerPath = "Assets/Prefabs/Starter Assets/Runtime/ThirdPersonController/Character/Animations/StarterAssetsThirdPerson.controller";
         private const string ZombieControllerPath = "Assets/Animations/Zombies/ZombieIdle.controller";

        // Polygon Apocalypse Female Character Model & Rig
        private const string PolygonCharactersModelPath = "Assets/PolygonApocalypse/Models/Characters.fbx";
        private const string PolygonCoolFemalePrefabPath = "Assets/PolygonApocalypse/Prefabs/Characters/SM_Chr_Cool_Female_01.prefab";
        private const string PolygonSoldierFemalePrefabPath = "Assets/PolygonApocalypse/Prefabs/Characters/SM_Chr_Soldier_Female_01.prefab";
        private const string PolygonScoutFemalePrefabPath = "Assets/PolygonApocalypse/Prefabs/Characters/SM_Chr_Scout_Female_01.prefab";

        // Mixamo Action Animation Paths in Assets/Animations/Player/Source/
        private const string MixamoIdlePath = SourceAnimFolder + "/Breathing_Idle.fbx";
        private const string MixamoWalkPath = SourceAnimFolder + "/Walking.fbx";
        private const string MixamoRunPath = SourceAnimFolder + "/Running.fbx";
        private const string MixamoJumpPath = SourceAnimFolder + "/Jumping.fbx";
        private const string MixamoCrouchIdlePath = SourceAnimFolder + "/Crouch_Idle.fbx";
        private const string MixamoCrouchWalkPath = SourceAnimFolder + "/Crouched_Walking.fbx";
        private const string MixamoSwordAttackPath = SourceAnimFolder + "/Sword_And_Shield_Slash.fbx";
        private const string MixamoSpearAttackPath = SourceAnimFolder + "/Standing_Melee_Attack_Horizontal.fbx";
        private const string MixamoAxeAttackPath = SourceAnimFolder + "/Standing_Melee_Attack_Downward.fbx";

        // Newly Downloaded Mixamo Armed Locomotion, Combo & Parry/Block Paths
        private const string MixamoGreatSwordSlashPath = SourceAnimFolder + "/Great_Sword_Slash.fbx";
        private const string MixamoGreatSwordHighSpinPath = SourceAnimFolder + "/Great_Sword_High_Spin_Attack.fbx";
        private const string MixamoSwordShieldAttackPath = SourceAnimFolder + "/Sword_And_Shield_Attack.fbx";
        private const string MixamoStandingMelee360HighPath = SourceAnimFolder + "/Standing_Melee_Attack_360_High.fbx";
        private const string MixamoStandingMeleeBackhandPath = SourceAnimFolder + "/Standing_Melee_Attack_Backhand.fbx";
        private const string MixamoStandingBlockReactLargePath = SourceAnimFolder + "/Standing_Block_React_Large.fbx";
        private const string MixamoSwordShieldBlockIdlePath = SourceAnimFolder + "/Sword_And_Shield_Block_Idle.fbx";
        private const string MixamoSwordShieldCrouchBlockIdlePath = SourceAnimFolder + "/Sword_And_Shield_Crouch_Block_Idle.fbx";
        private const string MixamoSwordShieldIdlePath = SourceAnimFolder + "/Sword_And_Shield_Idle.fbx";
        private const string MixamoSwordShieldWalkAPath = SourceAnimFolder + "/Sword_And_Shield_Walk_A.fbx";
        private const string MixamoSwordShieldWalkBPath = SourceAnimFolder + "/Sword_And_Shield_Walk_B.fbx";
        private const string MixamoSwordShieldRunAPath = SourceAnimFolder + "/Sword_And_Shield_Run_A.fbx";
        private const string MixamoSwordShieldRunBPath = SourceAnimFolder + "/Sword_And_Shield_Run_B.fbx";
        private const string MixamoSwordShieldStrafeAPath = SourceAnimFolder + "/Sword_And_Shield_Strafe_A.fbx";
        private const string MixamoSwordShieldStrafeBPath = SourceAnimFolder + "/Sword_And_Shield_Strafe_B.fbx";
        private const string MixamoSwordShieldCrouchPath = SourceAnimFolder + "/Sword_And_Shield_Crouch.fbx";
        private const string MixamoStandingTorchStabPath = SourceAnimFolder + "/Standing_Torch_Melee_Attack_Stab.fbx";
        private const string MixamoSwordShieldCrouchIdlePath = SourceAnimFolder + "/Sword_And_Shield_Crouch_Idle.fbx";
        private const string MixamoSwordShieldCrouchingPath = SourceAnimFolder + "/Sword_And_Shield_Crouching.fbx";
        private const string MixamoSwordShieldJumpPath = SourceAnimFolder + "/Sword_And_Shield_Jump.fbx";
        private const string MixamoSwordShieldImpact1Path = SourceAnimFolder + "/Sword_And_Shield_Impact_1.fbx";
        private const string MixamoSwordShieldImpact2Path = SourceAnimFolder + "/Sword_And_Shield_Impact_2.fbx";
        private const string MixamoSwordShieldImpact3Path = SourceAnimFolder + "/Sword_And_Shield_Impact_3.fbx";
        private const string MixamoSwordShieldDeath1Path = SourceAnimFolder + "/Sword_And_Shield_Death_1.fbx";
        private const string MixamoSwordShieldDeath2Path = SourceAnimFolder + "/Sword_And_Shield_Death_2.fbx";
        private const string CombatAudioProfilePath = "Assets/Resources/PlayerCombatAudioProfile.asset";

        // Fallback Character Prefabs (Used until Polygon Apocalypse Woman is imported)
        private const string GanzSePrefabPath = "Assets/URP GanzSe Free Modular Character Pack/Prefabs/Modular Character/GanzSe Free Modular Character Update 1_1.prefab";
        private const string GanzSeOriginalPrefabPath = "Assets/URP GanzSe Free Modular Character Pack/Prefabs/Modular Character/GanzSe Free Modular Character Original 1_0.prefab";
        private const string ArmatureModelPath = "Assets/Prefabs/Starter Assets/Runtime/ThirdPersonController/Character/Models/Armature.fbx";
        // Fallback Kevin Iglesias Female Humanoid Clips
        private const string KiFemaleIdlePath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Idles/HumanF@Idle01.fbx";
        private const string KiFemaleWalkPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_Forward.fbx";
        private const string KiFemaleWalkFLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_ForwardLeft.fbx";
        private const string KiFemaleWalkFRPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_ForwardRight.fbx";
        private const string KiFemaleWalkLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_Left.fbx";
        private const string KiFemaleWalkRPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_Right.fbx";
        private const string KiFemaleWalkBPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_Backward.fbx";
        private const string KiFemaleWalkBLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_BackwardLeft.fbx";
        private const string KiFemaleWalkBRPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Walk/HumanF@Walk01_BackwardRight.fbx";

        private const string KiFemaleRunPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_Forward.fbx";
        private const string KiFemaleRunFLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_ForwardLeft.fbx";
        private const string KiFemaleRunFRPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_ForwardRight.fbx";
        private const string KiFemaleRunLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_Left.fbx";
        private const string KiFemaleRunRPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_Right.fbx";
        private const string KiFemaleRunBPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_Backward.fbx";
        private const string KiFemaleRunBLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_BackwardLeft.fbx";
        private const string KiFemaleRunBRPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Run/HumanF@Run01_BackwardRight.fbx";

        private const string KiFemaleJumpBeginPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Jump/HumanF@Jump01 - Begin.fbx";
        private const string KiFemaleFallPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Jump/HumanF@Fall01.fbx";
        private const string KiFemaleJumpLandPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Movement/Jump/HumanF@Jump01 - Land.fbx";
        private const string KiFemaleAttack1HPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/1H/HumanF@Attack1H01_R.fbx";
        private const string KiFemaleAttack1HLPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/1H/HumanF@Attack1H01_L.fbx";
        private const string KiFemaleAttackPolearmPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/Polearm/HumanF@AttackPolearm01.fbx";
        private const string KiFemaleAttack2HPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/2H/HumanF@Attack2H01.fbx";
        private const string KiFemaleParryPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/Shield/HumanF@AttackShield01.fbx";
        private const string KiCombatDamagePath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/HumanF@CombatDamage01.fbx";
        private const string KiDeathPath = "Assets/Kevin Iglesias/Human Animations/Animations/Female/Combat/HumanF@Death01.fbx";
        private const string KiUpperBodyMaskPath = "Assets/Kevin Iglesias/Human Animations/Models/Avatar Masks/Human Body Upper Mask.mask";

        // Weapons (1 = Sword, 2 = Spear/Polearm, 3 = Battle Axe)
        private static readonly string[] WeaponPrefabPaths = new string[]
        {
            "Assets/Prefabs/BrokenVector/LowPolyDungeon/Prefabs/Clutter/Sword.prefab",
            "Assets/Prefabs/BrokenVector/LowPolyDungeon/Prefabs/Clutter/Spear.prefab",
            "Assets/Prefabs/Dungon Pack/Prefabs/Axe.prefab"
        };

        private static readonly string[] FallbackWeaponPrefabPaths = new string[]
        {
            "Assets/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Melee Animations/Prefabs/Weapons/Human_Sword.prefab",
            "Assets/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Melee Animations/Prefabs/Weapons/Human_Polearm.prefab",
            "Assets/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Melee Animations/Prefabs/Weapons/Human_Warhammer.prefab"
        };

        private static readonly string[] WeaponNames = new string[] { "Weapon_Sword", "Weapon_Spear", "Weapon_Axe" };

        static PlayerCharacterSetup()
        {
            EditorApplication.delayCall += AutoInitializeIfNeeded;
            EditorApplication.projectChanged += () =>
            {
                EditorApplication.delayCall += AutoInitializeIfNeeded;
            };
            EditorSceneManager.sceneOpened += (scene, mode) =>
            {
                EditorApplication.delayCall += AutoInitializeIfNeeded;
            };
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.delayCall += AutoInitializeIfNeeded;
                }
            };
        }

        private static void AutoInitializeIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                var existingCtrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                bool missingUpperStates = existingCtrl == null ||
                                          existingCtrl.layers.Length <= 1 ||
                                          !existingCtrl.layers[1].stateMachine.states.Any(s => s.state.name == "Upper Block Idle") ||
                                          !existingCtrl.layers[1].stateMachine.states.Any(s => s.state.name == "Upper Crouch Armed Idle");
                bool missingProfile = !File.Exists(CombatAudioProfilePath);
                if (existingCtrl == null || !existingCtrl.parameters.Any(p => p.name == "ComboStep") || missingUpperStates || missingProfile)
                {
                    SetupPlayerCharacterAndAnimations();
                }
                return;
            }

            bool controllerMissing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) == null;
            var activePlayer = GameObject.Find("PlayerCapsule");
            bool sceneNeedsSetup = false;

            GameObject polygonWomanPrefab = FindPolygonApocalypseWomanPrefab();

            if (activePlayer != null)
            {
                var pcc = activePlayer.GetComponent<PlayerCharacterController>();
                var receiver = activePlayer.GetComponentInChildren<PlayerAnimationEventReceiver>(true);
                bool needsPolygonSwap = polygonWomanPrefab != null &&
                                        pcc != null &&
                                        pcc.modularHeroController != null; // Still using GanzSe instead of Polygon Woman
                sceneNeedsSetup = pcc == null || pcc.setupVersion < TargetSetupVersion || receiver == null || needsPolygonSwap;
            }

            if (controllerMissing || sceneNeedsSetup)
            {
                SetupPlayerCharacterAndAnimations();
            }
        }

        private static GameObject FindPolygonApocalypseWomanPrefab()
        {
            string[] directPaths = new[]
            {
                PolygonCoolFemalePrefabPath,
                PolygonSoldierFemalePrefabPath,
                PolygonScoutFemalePrefabPath
            };

            foreach (string directPath in directPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(directPath);
                if (prefab != null) return prefab;
            }

            // Preferred Polygon Apocalypse female character names
            string[] preferredNames = new[]
            {
                "SM_Chr_Cool_Female_01",
                "SM_Chr_Soldier_Female_01",
                "SM_Chr_Scout_Female_01",
                "SM_Chr_Teen_Female_01",
                "SM_Chr_Mechanic_Female_01",
                "SM_Chr_Eastern_Female_01",
                "SM_Chr_Punk_Female_01",
                "Character_Female_Survivor_01"
            };

            string[] guids = AssetDatabase.FindAssets("Female t:Prefab");
            List<string> candidatePaths = new List<string>();
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path)) continue;
                if (path.Contains("PolygonZombies") || path.Contains("Prefabs/Enemies") || path.Contains("Dummy") || path.Contains("Chr_Attach") || path.Contains("Zombie"))
                    continue;
                if (path.Contains("PolygonApocalypse") || path.Contains("Character_Female") || path.Contains("Apocalypse"))
                {
                    candidatePaths.Add(path);
                }
            }

            foreach (string pref in preferredNames)
            {
                string match = candidatePaths.FirstOrDefault(p => p.Contains(pref));
                if (!string.IsNullOrEmpty(match))
                {
                    return AssetDatabase.LoadAssetAtPath<GameObject>(match);
                }
            }

            if (candidatePaths.Count > 0)
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(candidatePaths[0]);
            }

            return null;
        }

        private static void EnsurePolygonCharacterHumanoidRig()
        {
            if (File.Exists(PolygonCharactersModelPath))
            {
                var importer = AssetImporter.GetAtPath(PolygonCharactersModelPath) as ModelImporter;
                if (importer != null)
                {
                    bool needsReimport = false;
                    if (importer.animationType != ModelImporterAnimationType.Human)
                    {
                        importer.animationType = ModelImporterAnimationType.Human;
                        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        needsReimport = true;
                    }
                    if (!importer.isReadable)
                    {
                        importer.isReadable = true;
                        needsReimport = true;
                    }

                    // Fix Synty Unity 5 Hips->Root mapping so Mixamo animations rotate Hips instead of Root
                    HumanDescription desc = importer.humanDescription;
                    if (desc.human != null && desc.human.Length > 0)
                    {
                        HumanBone[] humanBones = desc.human;
                        for (int i = 0; i < humanBones.Length; i++)
                        {
                            if (humanBones[i].humanName == "Hips" && humanBones[i].boneName != "Hips")
                            {
                                humanBones[i].boneName = "Hips";
                                desc.human = humanBones;
                                importer.humanDescription = desc;
                                needsReimport = true;
                                break;
                            }
                        }
                    }

                    if (needsReimport)
                    {
                        importer.SaveAndReimport();
                    }
                    else
                    {
                        var testMesh = AssetDatabase.LoadAssetAtPath<Mesh>(PolygonCharactersModelPath);
                        if (testMesh != null && !testMesh.isReadable)
                        {
                            AssetDatabase.ImportAsset(PolygonCharactersModelPath, ImportAssetOptions.ForceUpdate);
                        }
                    }
                }
            }

            // Ensure hair, backpack, and pouch attachment FBX models are imported before instantiating SM_Chr_Cool_Female_01
            string[] attachModels = new[]
            {
                "Assets/PolygonApocalypse/Models/SM_Chr_Attach_Cool_Female_Hair_01.fbx",
                "Assets/PolygonApocalypse/Models/SM_Chr_Attach_Backpack_Large_Extras_01.fbx",
                "Assets/PolygonApocalypse/Models/SM_Chr_Attach_Pouch_01.fbx"
            };
            foreach (string attachPath in attachModels)
            {
                if (File.Exists(attachPath) && AssetDatabase.LoadAssetAtPath<Mesh>(attachPath) == null)
                {
                    AssetDatabase.ImportAsset(attachPath, ImportAssetOptions.ForceUpdate);
                }
            }

            if (File.Exists(PolygonCoolFemalePrefabPath))
            {
                AssetDatabase.ImportAsset(PolygonCoolFemalePrefabPath, ImportAssetOptions.ForceUpdate);
            }
        }

        [MenuItem("Tools/Paramnesia/Setup Player Character & Animations")]
        public static void SetupPlayerCharacterAndAnimations()
        {
            Directory.CreateDirectory(AnimFolder);
            Directory.CreateDirectory(SourceAnimFolder);
            Directory.CreateDirectory("Assets/Materials/Characters");
            Directory.CreateDirectory("Assets/Prefabs/Player");

            EnsurePolygonCharacterHumanoidRig();
            ImportMixamoHumanoidFbxFolder();

            AnimationClip idleClip = LoadClipAtPath(MixamoIdlePath) ?? LoadClipAtPath(KiFemaleIdlePath);
            AnimationClip walkClip = LoadClipAtPath(MixamoWalkPath) ?? LoadClipAtPath(KiFemaleWalkPath);
            AnimationClip runClip = LoadClipAtPath(MixamoRunPath) ?? LoadClipAtPath(KiFemaleRunPath);
            AnimationClip jumpClip = LoadClipAtPath(MixamoJumpPath) ?? LoadClipAtPath(KiFemaleJumpBeginPath);
            AnimationClip fallClip = LoadClipAtPath(KiFemaleFallPath) ?? jumpClip;
            AnimationClip landClip = LoadClipAtPath(KiFemaleJumpLandPath);

            AnimationClip crouchIdleClip = LoadClipAtPath(MixamoCrouchIdlePath) ?? CreateOrUpdateCrouchClip(AnimFolder + "/Player_Crouch_Idle.anim");
            AnimationClip crouchWalkClip = LoadClipAtPath(MixamoCrouchWalkPath) ?? walkClip;

            AnimationClip swordAttackClip = LoadClipAtPath(MixamoSwordAttackPath) ?? LoadClipAtPath(KiFemaleAttack1HPath);
            AnimationClip spearAttackClip = LoadClipAtPath(MixamoSpearAttackPath) ?? LoadClipAtPath(KiFemaleAttackPolearmPath);
            AnimationClip axeAttackClip = LoadClipAtPath(MixamoAxeAttackPath) ?? LoadClipAtPath(KiFemaleAttack2HPath);

            AnimationClip hitClip = LoadClipAtPath(KiCombatDamagePath);
            AnimationClip deathClip = LoadClipAtPath(KiDeathPath);

            AnimatorController controller = CreateOrUpdateAnimatorController(
                idleClip, walkClip, runClip, jumpClip, fallClip, landClip,
                crouchIdleClip, crouchWalkClip,
                swordAttackClip, spearAttackClip, axeAttackClip,
                hitClip, deathClip);

            var playerObj = GameObject.Find("PlayerCapsule");
            if (playerObj != null && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ConfigurePlayerGameObject(playerObj, controller);
                EditorSceneManager.MarkSceneDirty(playerObj.scene);
                EditorSceneManager.SaveScene(playerObj.scene);
                Debug.Log($"[PlayerCharacterSetup] Upgraded PlayerCapsule (v{TargetSetupVersion}) in '{playerObj.scene.name}' with Mixamo Action Animations (Idle, Walk, Run, Jump, Crouch, and distinct Sword/Spear/Axe Attacks), Attack Spam Buffer, Camera Pan/Tilt Clamping, and No Shield/Stamina/Dash.");
            }
            else
            {
                Debug.Log("[PlayerCharacterSetup] Updated PlayerCharacter.controller with Mixamo animations.");
            }

            Mesh fpArmMesh = AssetDatabase.LoadAssetAtPath<Mesh>(FpRightArmMeshAssetPath);
            CreateOrUpdateCombatAudioProfile(controller, fpArmMesh);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static AnimationClip LoadClipAtPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(assetPath)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        [MenuItem("Tools/Paramnesia/Check Player Character Setup")]
        public static void CheckPlayerCharacterSetup()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            var playerObj = GameObject.Find("PlayerCapsule");
            if (controller == null)
            {
                Debug.LogError("[Player Check] Missing PlayerCharacter.controller. Run Tools > Paramnesia > Setup Player Character & Animations.");
                return;
            }
            if (playerObj == null)
            {
                Debug.LogWarning("[Player Check] No PlayerCapsule found in active scene.");
                return;
            }

            var pcc = playerObj.GetComponent<PlayerCharacterController>();
            bool hasAnimator = pcc != null && pcc.characterAnimator != null && pcc.characterAnimator.runtimeAnimatorController != null;
            bool hasWeapons = pcc != null && pcc.thirdPersonWeapons != null && pcc.thirdPersonWeapons.All(w => w != null && !w.isStatic);
            bool hasMixamoClips = LoadClipAtPath(MixamoIdlePath) != null && LoadClipAtPath(MixamoSwordAttackPath) != null;

            Debug.Log($"[Player Check] Scene='{playerObj.scene.name}' | SetupVersion={pcc?.setupVersion} | HasMixamoClips={hasMixamoClips} | HasAnimator={hasAnimator} | All3WeaponsReady={hasWeapons}");
        }

        private static AnimatorController CreateOrUpdateAnimatorController(
            AnimationClip idleClip,
            AnimationClip walkClip,
            AnimationClip runClip,
            AnimationClip jumpClip,
            AnimationClip fallClip,
            AnimationClip landClip,
            AnimationClip crouchIdleClip,
            AnimationClip crouchWalkClip,
            AnimationClip swordAttackClip,
            AnimationClip spearAttackClip,
            AnimationClip axeAttackClip,
            AnimationClip hitClip,
            AnimationClip deathClip)
        {
            if (!File.Exists(ControllerPath) && File.Exists(SourceControllerPath))
            {
                AssetDatabase.CopyAsset(SourceControllerPath, ControllerPath);
                AssetDatabase.ImportAsset(ControllerPath);
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            EnsureParameter(controller, "Speed", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "MoveX", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "MoveZ", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "MotionSpeed", AnimatorControllerParameterType.Float);
            EnsureParameter(controller, "Grounded", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "Jump", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "FreeFall", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "IsCrouching", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "IsBlocking", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "WeaponType", AnimatorControllerParameterType.Int);
            EnsureParameter(controller, "ComboStep", AnimatorControllerParameterType.Int);
            EnsureParameter(controller, "HitIndex", AnimatorControllerParameterType.Int);
            EnsureParameter(controller, "DeathIndex", AnimatorControllerParameterType.Int);
            EnsureParameter(controller, "Parry", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Attack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "FullBodyAttack", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Hit", AnimatorControllerParameterType.Trigger);
            EnsureParameter(controller, "Death", AnimatorControllerParameterType.Trigger);

            var baseSm = controller.layers[0].stateMachine;

            // 1. 8-Way Directional 2D Standing Locomotion BlendTree (MoveX, MoveZ)
            var locoState = baseSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Idle Walk Run Blend");
            AnimationClip armedIdle = LoadClipAtPath(MixamoSwordShieldIdlePath);
            ResolveDirectionalPair(MixamoSwordShieldWalkAPath, MixamoSwordShieldWalkBPath, false, out AnimationClip armedWalkF, out AnimationClip armedWalkB);
            ResolveDirectionalPair(MixamoSwordShieldRunAPath, MixamoSwordShieldRunBPath, false, out AnimationClip armedRunF, out AnimationClip armedRunB);
            ResolveDirectionalPair(MixamoSwordShieldStrafeAPath, MixamoSwordShieldStrafeBPath, true, out AnimationClip armedStrafeR, out AnimationClip armedStrafeL);

            if (locoState != null && locoState.motion is BlendTree blendTree && armedIdle != null && armedWalkF != null)
            {
                AnimationClip walkF = armedWalkF;
                AnimationClip walkB = armedWalkB ?? armedWalkF;
                AnimationClip strafeR = armedStrafeR ?? armedWalkF;
                AnimationClip strafeL = armedStrafeL ?? strafeR;
                AnimationClip walkFL = LoadClipAtPath(KiFemaleWalkFLPath) ?? walkF;
                AnimationClip walkFR = LoadClipAtPath(KiFemaleWalkFRPath) ?? walkF;
                AnimationClip walkBL = LoadClipAtPath(KiFemaleWalkBLPath) ?? walkB;
                AnimationClip walkBR = LoadClipAtPath(KiFemaleWalkBRPath) ?? walkB;

                AnimationClip runF = LoadClipAtPath(KiFemaleRunPath) ?? armedRunF ?? walkF;
                AnimationClip runFL = LoadClipAtPath(KiFemaleRunFLPath) ?? runF;
                AnimationClip runFR = LoadClipAtPath(KiFemaleRunFRPath) ?? runF;
                AnimationClip runL = LoadClipAtPath(KiFemaleRunLPath) ?? strafeL;
                AnimationClip runR = LoadClipAtPath(KiFemaleRunRPath) ?? strafeR;
                AnimationClip runB = LoadClipAtPath(KiFemaleRunBPath) ?? armedRunB ?? walkB;
                AnimationClip runBL = LoadClipAtPath(KiFemaleRunBLPath) ?? runB;
                AnimationClip runBR = LoadClipAtPath(KiFemaleRunBRPath) ?? runB;

                blendTree.blendType = BlendTreeType.FreeformDirectional2D;
                blendTree.blendParameter = "MoveX";
                blendTree.blendParameterY = "MoveZ";
                blendTree.useAutomaticThresholds = false;

                var children = new List<ChildMotion>
                {
                    new ChildMotion { motion = armedIdle, position = Vector2.zero, timeScale = 1.0f },
                    // Walk Ring (4.0 m/s)
                    new ChildMotion { motion = walkF, position = new Vector2(0f, 4.0f), timeScale = 1.15f },
                    new ChildMotion { motion = walkFL, position = new Vector2(-2.83f, 2.83f), timeScale = 1.15f },
                    new ChildMotion { motion = walkFR, position = new Vector2(2.83f, 2.83f), timeScale = 1.15f },
                    new ChildMotion { motion = strafeL, position = new Vector2(-4.0f, 0f), timeScale = 1.15f },
                    new ChildMotion { motion = strafeR, position = new Vector2(4.0f, 0f), timeScale = 1.15f },
                    new ChildMotion { motion = walkB, position = new Vector2(0f, -4.0f), timeScale = 1.15f },
                    new ChildMotion { motion = walkBL, position = new Vector2(-2.83f, -2.83f), timeScale = 1.15f },
                    new ChildMotion { motion = walkBR, position = new Vector2(2.83f, -2.83f), timeScale = 1.15f },
                    // Run Ring (6.0 m/s)
                    new ChildMotion { motion = runF, position = new Vector2(0f, 6.0f), timeScale = 1.05f },
                    new ChildMotion { motion = runFL, position = new Vector2(-4.24f, 4.24f), timeScale = 1.05f },
                    new ChildMotion { motion = runFR, position = new Vector2(4.24f, 4.24f), timeScale = 1.05f },
                    new ChildMotion { motion = runL, position = new Vector2(-6.0f, 0f), timeScale = 1.05f },
                    new ChildMotion { motion = runR, position = new Vector2(6.0f, 0f), timeScale = 1.05f },
                    new ChildMotion { motion = runB, position = new Vector2(0f, -6.0f), timeScale = 1.05f },
                    new ChildMotion { motion = runBL, position = new Vector2(-4.24f, -4.24f), timeScale = 1.05f },
                    new ChildMotion { motion = runBR, position = new Vector2(4.24f, -4.24f), timeScale = 1.05f }
                };
                blendTree.children = children.ToArray();
                locoState.iKOnFeet = true;
                locoState.speedParameterActive = true;
                locoState.speedParameter = "MotionSpeed";
                EditorUtility.SetDirty(blendTree);
                EditorUtility.SetDirty(locoState);
            }
            else if (locoState != null && locoState.motion is BlendTree fallbackBlendTree && idleClip != null && walkClip != null && runClip != null)
            {
                AnimationClip walkFL = LoadClipAtPath(KiFemaleWalkFLPath) ?? walkClip;
                AnimationClip walkFR = LoadClipAtPath(KiFemaleWalkFRPath) ?? walkClip;
                AnimationClip walkL = LoadClipAtPath(KiFemaleWalkLPath) ?? walkClip;
                AnimationClip walkR = LoadClipAtPath(KiFemaleWalkRPath) ?? walkClip;
                AnimationClip walkB = LoadClipAtPath(KiFemaleWalkBPath) ?? walkClip;
                AnimationClip walkBL = LoadClipAtPath(KiFemaleWalkBLPath) ?? walkB;
                AnimationClip walkBR = LoadClipAtPath(KiFemaleWalkBRPath) ?? walkB;

                AnimationClip runFL = LoadClipAtPath(KiFemaleRunFLPath) ?? runClip;
                AnimationClip runFR = LoadClipAtPath(KiFemaleRunFRPath) ?? runClip;
                AnimationClip runL = LoadClipAtPath(KiFemaleRunLPath) ?? runClip;
                AnimationClip runR = LoadClipAtPath(KiFemaleRunRPath) ?? runClip;
                AnimationClip runB = LoadClipAtPath(KiFemaleRunBPath) ?? runClip;
                AnimationClip runBL = LoadClipAtPath(KiFemaleRunBLPath) ?? runB;
                AnimationClip runBR = LoadClipAtPath(KiFemaleRunBRPath) ?? runB;

                fallbackBlendTree.blendType = BlendTreeType.FreeformDirectional2D;
                fallbackBlendTree.blendParameter = "MoveX";
                fallbackBlendTree.blendParameterY = "MoveZ";
                fallbackBlendTree.useAutomaticThresholds = false;

                var children = new List<ChildMotion>
                {
                    new ChildMotion { motion = idleClip, position = Vector2.zero, timeScale = 1f },
                    // Walk Ring (4.0 m/s)
                    new ChildMotion { motion = walkClip, position = new Vector2(0f, 4.0f), timeScale = 1.05f },
                    new ChildMotion { motion = walkFL, position = new Vector2(-2.83f, 2.83f), timeScale = 1.05f },
                    new ChildMotion { motion = walkFR, position = new Vector2(2.83f, 2.83f), timeScale = 1.05f },
                    new ChildMotion { motion = walkL, position = new Vector2(-4.0f, 0f), timeScale = 1.05f },
                    new ChildMotion { motion = walkR, position = new Vector2(4.0f, 0f), timeScale = 1.05f },
                    new ChildMotion { motion = walkB, position = new Vector2(0f, -4.0f), timeScale = 1.05f },
                    new ChildMotion { motion = walkBL, position = new Vector2(-2.83f, -2.83f), timeScale = 1.05f },
                    new ChildMotion { motion = walkBR, position = new Vector2(2.83f, -2.83f), timeScale = 1.05f },
                    // Run Ring (6.0 m/s)
                    new ChildMotion { motion = runClip, position = new Vector2(0f, 6.0f), timeScale = 1.05f },
                    new ChildMotion { motion = runFL, position = new Vector2(-4.24f, 4.24f), timeScale = 1.05f },
                    new ChildMotion { motion = runFR, position = new Vector2(4.24f, 4.24f), timeScale = 1.05f },
                    new ChildMotion { motion = runL, position = new Vector2(-6.0f, 0f), timeScale = 1.05f },
                    new ChildMotion { motion = runR, position = new Vector2(6.0f, 0f), timeScale = 1.05f },
                    new ChildMotion { motion = runB, position = new Vector2(0f, -6.0f), timeScale = 1.05f },
                    new ChildMotion { motion = runBL, position = new Vector2(-4.24f, -4.24f), timeScale = 1.05f },
                    new ChildMotion { motion = runBR, position = new Vector2(4.24f, -4.24f), timeScale = 1.05f }
                };
                fallbackBlendTree.children = children.ToArray();
                locoState.iKOnFeet = true;
                locoState.speedParameterActive = true;
                locoState.speedParameter = "MotionSpeed";
                EditorUtility.SetDirty(fallbackBlendTree);
                EditorUtility.SetDirty(locoState);
            }

            // 2. Jump States (Mixamo Armed Jump — single clean jump returning directly to Idle Walk Run Blend)
            AnimationClip armedJump = LoadClipAtPath(MixamoSwordShieldJumpPath) ?? jumpClip;
            float jumpSpeed = (armedJump != null && armedJump.length > 0.01f) ? Mathf.Clamp(armedJump.length / 0.82f, 1.0f, 2.0f) : 1.85f;
            ReplaceStateClipIfFound(baseSm, "JumpStart", armedJump, jumpSpeed);
            ReplaceStateClipIfFound(baseSm, "InAir", fallClip, 1.0f);
            ReplaceStateClipIfFound(baseSm, "JumpLand", landClip, 1.25f);

            var jumpStartState = baseSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "JumpStart");
            if (jumpStartState != null && locoState != null)
            {
                jumpStartState.iKOnFeet = false;
                foreach (var oldT in jumpStartState.transitions.ToArray())
                {
                    jumpStartState.RemoveTransition(oldT);
                }
                var jumpToLoco = jumpStartState.AddTransition(locoState);
                jumpToLoco.hasExitTime = true;
                jumpToLoco.exitTime = 0.78f;
                jumpToLoco.duration = 0.16f;
                EditorUtility.SetDirty(jumpStartState);
            }

            // 3. Crouch State with Mixamo Armed Crouch Idle + Crouch Walk BlendTree
            var crouchState = baseSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Crouch Idle");
            if (crouchState == null)
            {
                crouchState = baseSm.AddState("Crouch Idle", new Vector3(-80f, 400f, 0f));
            }

            BlendTree crouchBlendTree = crouchState.motion as BlendTree;
            if (crouchBlendTree == null)
            {
                crouchBlendTree = new BlendTree
                {
                    name = "Crouch Walk Blend",
                    blendType = BlendTreeType.Simple1D,
                    blendParameter = "Speed",
                    useAutomaticThresholds = false,
                    hideFlags = HideFlags.HideInHierarchy
                };
                AssetDatabase.AddObjectToAsset(crouchBlendTree, controller);
                crouchState.motion = crouchBlendTree;
            }
            AnimationClip armedCrouchIdle = LoadClipAtPath(MixamoSwordShieldCrouchIdlePath) ?? crouchIdleClip;
            AnimationClip armedCrouchCandidate = LoadClipAtPath(MixamoSwordShieldCrouchingPath);
            bool useArmedCrouchWalk = IsTrueCrouchWalkClip(armedCrouchCandidate);
            AnimationClip chosenCrouchWalk = useArmedCrouchWalk ? armedCrouchCandidate : (crouchWalkClip ?? armedCrouchIdle);
            float crouchWalkScale = useArmedCrouchWalk ? 1.25f : 1.30f;

            crouchBlendTree.blendType = BlendTreeType.Simple1D;
            crouchBlendTree.blendParameter = "Speed";
            crouchBlendTree.useAutomaticThresholds = false;
            crouchBlendTree.children = new[]
            {
                new ChildMotion { motion = armedCrouchIdle, threshold = 0f, timeScale = 1f },
                new ChildMotion { motion = chosenCrouchWalk, threshold = 2.0f, timeScale = crouchWalkScale }
            };
            crouchState.iKOnFeet = true;
            crouchState.speedParameterActive = true;
            crouchState.speedParameter = "MotionSpeed";
            EditorUtility.SetDirty(crouchBlendTree);
            EditorUtility.SetDirty(crouchState);

            // Ensure bidirectional transitions between Idle Walk Run Blend and Crouch Idle
            if (locoState != null)
            {
                if (!locoState.transitions.Any(t => t.destinationState == crouchState))
                {
                    var toCrouch = locoState.AddTransition(crouchState);
                    toCrouch.hasExitTime = false;
                    toCrouch.duration = 0.15f;
                    toCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");
                }
                if (!crouchState.transitions.Any(t => t.destinationState == locoState))
                {
                    var fromCrouch = crouchState.AddTransition(locoState);
                    fromCrouch.hasExitTime = false;
                    fromCrouch.duration = 0.15f;
                    fromCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");
                }
            }

            // 4. Multi-Hit Weapon Combo States (Sword 3-Hit, Spear 3-Hit + Whirlwind, Axe 2-Hit Heavy Cleave, Crouch Attack, 3-Hit Impacts, 2 Deaths)
            RemoveStatesByName(baseSm, new[] { "Melee Slash 1", "Melee Slash 2", "Melee Heavy 3", "Melee Spear Thrust", "Shield Parry", "Combat Hit", "Combat Death" });

            AnimationClip swordHit1 = LoadClipAtPath(MixamoSwordAttackPath) ?? swordAttackClip;
            AnimationClip swordHit2 = LoadClipAtPath(MixamoGreatSwordSlashPath) ?? LoadClipAtPath(KiFemaleAttack1HPath) ?? LoadClipAtPath(MixamoSpearAttackPath) ?? swordHit1;
            AnimationClip swordHit3 = LoadClipAtPath(MixamoGreatSwordHighSpinPath) ?? LoadClipAtPath(MixamoAxeAttackPath) ?? swordHit1;

            AnimationClip spearHit1 = LoadClipAtPath(MixamoStandingTorchStabPath) ?? LoadClipAtPath(MixamoSwordShieldAttackPath) ?? LoadClipAtPath(KiFemaleAttackPolearmPath) ?? spearAttackClip;
            AnimationClip spearHit2 = LoadClipAtPath(MixamoSpearAttackPath) ?? spearHit1;
            AnimationClip spearHit3 = LoadClipAtPath(MixamoStandingMelee360HighPath) ?? LoadClipAtPath(MixamoSpearAttackPath) ?? spearHit1;

            AnimationClip axeHit1 = LoadClipAtPath(MixamoStandingMeleeBackhandPath) ?? LoadClipAtPath(KiFemaleAttack2HPath) ?? LoadClipAtPath(MixamoSpearAttackPath) ?? axeAttackClip;
            AnimationClip axeHit2 = LoadClipAtPath(MixamoAxeAttackPath) ?? axeHit1;
            AnimationClip crouchAttackClip = LoadClipAtPath(MixamoSwordShieldAttackPath) ?? swordHit1;
            AnimationClip parryClip = LoadClipAtPath(MixamoStandingBlockReactLargePath) ?? LoadClipAtPath(KiFemaleParryPath) ?? swordHit2;

            AnimationClip impact1 = LoadClipAtPath(MixamoSwordShieldImpact1Path) ?? hitClip;
            AnimationClip impact2 = LoadClipAtPath(MixamoSwordShieldImpact2Path) ?? impact1;
            AnimationClip impact3 = LoadClipAtPath(MixamoSwordShieldImpact3Path) ?? impact1;
            AnimationClip death1 = LoadClipAtPath(MixamoSwordShieldDeath1Path) ?? deathClip;
            AnimationClip death2 = LoadClipAtPath(MixamoSwordShieldDeath2Path) ?? death1;

            float swordSpd1 = CalcComboSpeed(swordHit1, PlayerCharacterController.WeaponType.Sword, 1);
            float swordSpd2 = CalcComboSpeed(swordHit2, PlayerCharacterController.WeaponType.Sword, 2);
            float swordSpd3 = CalcComboSpeed(swordHit3, PlayerCharacterController.WeaponType.Sword, 3);
            float spearSpd1 = CalcComboSpeed(spearHit1, PlayerCharacterController.WeaponType.Spear, 1);
            float spearSpd2 = CalcComboSpeed(spearHit2, PlayerCharacterController.WeaponType.Spear, 2);
            float spearSpd3 = CalcComboSpeed(spearHit3, PlayerCharacterController.WeaponType.Spear, 3);
            float axeSpd1 = CalcComboSpeed(axeHit1, PlayerCharacterController.WeaponType.Axe, 1);
            float axeSpd2 = CalcComboSpeed(axeHit2, PlayerCharacterController.WeaponType.Axe, 2);
            float crouchAtkSpd = (crouchAttackClip != null && crouchAttackClip.length > 0.01f) ? Mathf.Clamp(crouchAttackClip.length / 0.68f, 0.7f, 2.5f) : 1.0f;
            float parrySpd = (parryClip != null && parryClip.length > 0.01f) ? Mathf.Clamp(parryClip.length / 0.45f, 0.8f, 3f) : 1.0f;

            // Legacy fallback states + explicit per-combo-step states on Base Layer
            AddOrUpdateWeaponAttackState(baseSm, "Melee Sword Attack", swordHit1, 0, swordSpd1, "FullBodyAttack", true, new Vector3(520f, 240f, 0f), baseSm.defaultState);
            AddOrUpdateWeaponAttackState(baseSm, "Melee Spear Attack", spearHit1, 1, spearSpd1, "FullBodyAttack", true, new Vector3(520f, 300f, 0f), baseSm.defaultState);
            AddOrUpdateWeaponAttackState(baseSm, "Melee Axe Attack", axeHit1, 2, axeSpd1, "FullBodyAttack", true, new Vector3(520f, 360f, 0f), baseSm.defaultState);

            AddOrUpdateComboAttackState(baseSm, "Melee Sword Combo 1", swordHit1, swordSpd1, true, new Vector3(760f, 180f, 0f), baseSm.defaultState);
            AddOrUpdateComboAttackState(baseSm, "Melee Sword Combo 2", swordHit2, swordSpd2, true, new Vector3(760f, 230f, 0f), baseSm.defaultState);
            AddOrUpdateComboAttackState(baseSm, "Melee Sword Combo 3", swordHit3, swordSpd3, true, new Vector3(760f, 280f, 0f), baseSm.defaultState);

            AddOrUpdateComboAttackState(baseSm, "Melee Spear Combo 1", spearHit1, spearSpd1, true, new Vector3(760f, 340f, 0f), baseSm.defaultState);
            AddOrUpdateComboAttackState(baseSm, "Melee Spear Combo 2", spearHit2, spearSpd2, true, new Vector3(760f, 390f, 0f), baseSm.defaultState);
            AddOrUpdateComboAttackState(baseSm, "Melee Spear Combo 3", spearHit3, spearSpd3, true, new Vector3(760f, 440f, 0f), baseSm.defaultState);

            AddOrUpdateComboAttackState(baseSm, "Melee Axe Combo 1", axeHit1, axeSpd1, true, new Vector3(760f, 500f, 0f), baseSm.defaultState);
            AddOrUpdateComboAttackState(baseSm, "Melee Axe Combo 2", axeHit2, axeSpd2, true, new Vector3(760f, 550f, 0f), baseSm.defaultState);
            AddOrUpdateComboAttackState(baseSm, "Melee Crouch Attack", crouchAttackClip, crouchAtkSpd, true, new Vector3(760f, 600f, 0f), baseSm.defaultState);

            AddOrUpdateIndexedTriggerState(baseSm, "Combat Hit 0", impact1, "Hit", "HitIndex", 0, new Vector3(520f, 460f, 0f), baseSm.defaultState, true);
            AddOrUpdateIndexedTriggerState(baseSm, "Combat Hit 1", impact2, "Hit", "HitIndex", 1, new Vector3(520f, 510f, 0f), baseSm.defaultState, true);
            AddOrUpdateIndexedTriggerState(baseSm, "Combat Hit 2", impact3, "Hit", "HitIndex", 2, new Vector3(520f, 560f, 0f), baseSm.defaultState, true);

            AddOrUpdateIndexedTriggerState(baseSm, "Combat Death 0", death1, "Death", "DeathIndex", 0, new Vector3(520f, 630f, 0f), null, false);
            AddOrUpdateIndexedTriggerState(baseSm, "Combat Death 1", death2, "Death", "DeathIndex", 1, new Vector3(520f, 680f, 0f), null, false);

            // 5. Upper-Body Combat Mask Layer (Weapon-Specific Multi-Hit Combos, Hit Flinches, Crouch Pose & Easy Mode Parry/Block)
            AvatarMask upperMask = CreateOrUpdateHumanoidUpperBodyMask();
            if (upperMask != null)
            {
                var layers = controller.layers.ToList();
                int upperIdx = layers.FindIndex(l => l.name == "UpperBodyCombat");
                AnimatorStateMachine upperSm;
                if (upperIdx < 0)
                {
                    upperSm = new AnimatorStateMachine { name = "UpperBodyCombat", hideFlags = HideFlags.HideInHierarchy };
                    AssetDatabase.AddObjectToAsset(upperSm, controller);
                    var newLayer = new AnimatorControllerLayer
                    {
                        name = "UpperBodyCombat",
                        stateMachine = upperSm,
                        avatarMask = upperMask,
                        blendingMode = AnimatorLayerBlendingMode.Override,
                        defaultWeight = 1.0f
                    };
                    layers.Add(newLayer);
                    controller.layers = layers.ToArray();
                }
                else
                {
                    upperSm = layers[upperIdx].stateMachine;
                    layers[upperIdx].avatarMask = upperMask;
                    layers[upperIdx].defaultWeight = 1.0f;
                    controller.layers = layers.ToArray();
                }

                var emptyState = upperSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Upper Empty");
                if (emptyState == null)
                {
                    emptyState = upperSm.AddState("Upper Empty", new Vector3(200f, 120f, 0f));
                    emptyState.motion = null;
                    upperSm.defaultState = emptyState;
                }

                RemoveStatesByName(upperSm, new[] { "Upper Slash 1", "Upper Slash 2", "Upper Heavy 3", "Upper Spear Thrust" });

                AddOrUpdateWeaponAttackState(upperSm, "Upper Sword Attack", swordHit1, 0, swordSpd1, "Attack", false, new Vector3(500f, 80f, 0f), emptyState);
                AddOrUpdateWeaponAttackState(upperSm, "Upper Spear Attack", spearHit1, 1, spearSpd1, "Attack", false, new Vector3(500f, 160f, 0f), emptyState);
                AddOrUpdateWeaponAttackState(upperSm, "Upper Axe Attack", axeHit1, 2, axeSpd1, "Attack", false, new Vector3(500f, 240f, 0f), emptyState);

                AddOrUpdateComboAttackState(upperSm, "Upper Sword Combo 1", swordHit1, swordSpd1, false, new Vector3(740f, 40f, 0f), emptyState);
                AddOrUpdateComboAttackState(upperSm, "Upper Sword Combo 2", swordHit2, swordSpd2, false, new Vector3(740f, 90f, 0f), emptyState);
                AddOrUpdateComboAttackState(upperSm, "Upper Sword Combo 3", swordHit3, swordSpd3, false, new Vector3(740f, 140f, 0f), emptyState);

                AddOrUpdateComboAttackState(upperSm, "Upper Spear Combo 1", spearHit1, spearSpd1, false, new Vector3(740f, 200f, 0f), emptyState);
                AddOrUpdateComboAttackState(upperSm, "Upper Spear Combo 2", spearHit2, spearSpd2, false, new Vector3(740f, 250f, 0f), emptyState);
                AddOrUpdateComboAttackState(upperSm, "Upper Spear Combo 3", spearHit3, spearSpd3, false, new Vector3(740f, 300f, 0f), emptyState);

                AddOrUpdateComboAttackState(upperSm, "Upper Axe Combo 1", axeHit1, axeSpd1, false, new Vector3(740f, 360f, 0f), emptyState);
                AddOrUpdateComboAttackState(upperSm, "Upper Axe Combo 2", axeHit2, axeSpd2, false, new Vector3(740f, 410f, 0f), emptyState);
                AddOrUpdateComboAttackState(upperSm, "Upper Crouch Attack", crouchAttackClip, crouchAtkSpd, false, new Vector3(740f, 460f, 0f), emptyState);

                AddOrUpdateIndexedTriggerState(upperSm, "Upper Hit 0", impact1, "Hit", "HitIndex", 0, new Vector3(200f, 320f, 0f), emptyState, false);
                AddOrUpdateIndexedTriggerState(upperSm, "Upper Hit 1", impact2, "Hit", "HitIndex", 1, new Vector3(200f, 370f, 0f), emptyState, false);
                AddOrUpdateIndexedTriggerState(upperSm, "Upper Hit 2", impact3, "Hit", "HitIndex", 2, new Vector3(200f, 420f, 0f), emptyState, false);

                if (parryClip != null)
                {
                    AddOrUpdateTriggerState(upperSm, "Upper Shield Parry", parryClip, "Parry", new Vector3(500f, 320f, 0f), true);
                    var parryState = upperSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Upper Shield Parry");
                    if (parryState != null) parryState.speed = parrySpd;
                }

                // Upper-Body Block Hold states (Standing + Crouching) & Armed Crouch Pose
                AnimationClip blockIdleClip = LoadClipAtPath(MixamoSwordShieldBlockIdlePath);
                AnimationClip crouchBlockIdleClip = LoadClipAtPath(MixamoSwordShieldCrouchBlockIdlePath) ?? blockIdleClip;
                if (blockIdleClip != null)
                {
                    var blockState = upperSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Upper Block Idle");
                    if (blockState == null) blockState = upperSm.AddState("Upper Block Idle", new Vector3(500f, 390f, 0f));
                    blockState.motion = blockIdleClip;
                    blockState.speed = 1.0f;

                    var crouchBlockState = upperSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Upper Crouch Block Idle");
                    if (crouchBlockState == null) crouchBlockState = upperSm.AddState("Upper Crouch Block Idle", new Vector3(500f, 450f, 0f));
                    crouchBlockState.motion = crouchBlockIdleClip;
                    crouchBlockState.speed = 1.0f;

                    var crouchArmedState = upperSm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Upper Crouch Armed Idle");
                    if (crouchArmedState == null) crouchArmedState = upperSm.AddState("Upper Crouch Armed Idle", new Vector3(500f, 510f, 0f));
                    crouchArmedState.motion = armedCrouchIdle;
                    crouchArmedState.speed = 1.0f;

                    foreach (var oldT in emptyState.transitions.ToArray()) emptyState.RemoveTransition(oldT);
                    foreach (var oldT in blockState.transitions.ToArray()) blockState.RemoveTransition(oldT);
                    foreach (var oldT in crouchBlockState.transitions.ToArray()) crouchBlockState.RemoveTransition(oldT);
                    foreach (var oldT in crouchArmedState.transitions.ToArray()) crouchArmedState.RemoveTransition(oldT);

                    var toStandBlock = emptyState.AddTransition(blockState);
                    toStandBlock.hasExitTime = false;
                    toStandBlock.duration = 0.10f;
                    toStandBlock.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");
                    toStandBlock.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");

                    var toCrouchBlock = emptyState.AddTransition(crouchBlockState);
                    toCrouchBlock.hasExitTime = false;
                    toCrouchBlock.duration = 0.10f;
                    toCrouchBlock.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");
                    toCrouchBlock.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

                    var toCrouchArmed = emptyState.AddTransition(crouchArmedState);
                    toCrouchArmed.hasExitTime = false;
                    toCrouchArmed.duration = 0.12f;
                    toCrouchArmed.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");
                    toCrouchArmed.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");

                    var crouchArmedToEmpty = crouchArmedState.AddTransition(emptyState);
                    crouchArmedToEmpty.hasExitTime = false;
                    crouchArmedToEmpty.duration = 0.12f;
                    crouchArmedToEmpty.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");

                    var crouchArmedToBlock = crouchArmedState.AddTransition(crouchBlockState);
                    crouchArmedToBlock.hasExitTime = false;
                    crouchArmedToBlock.duration = 0.08f;
                    crouchArmedToBlock.AddCondition(AnimatorConditionMode.If, 0f, "IsBlocking");

                    var standBlockBack = blockState.AddTransition(emptyState);
                    standBlockBack.hasExitTime = false;
                    standBlockBack.duration = 0.12f;
                    standBlockBack.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");

                    var crouchBlockToCrouchArmed = crouchBlockState.AddTransition(crouchArmedState);
                    crouchBlockToCrouchArmed.hasExitTime = false;
                    crouchBlockToCrouchArmed.duration = 0.10f;
                    crouchBlockToCrouchArmed.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");
                    crouchBlockToCrouchArmed.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

                    var crouchBlockBack = crouchBlockState.AddTransition(emptyState);
                    crouchBlockBack.hasExitTime = false;
                    crouchBlockBack.duration = 0.12f;
                    crouchBlockBack.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBlocking");
                    crouchBlockBack.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");

                    var standToCrouchBlock = blockState.AddTransition(crouchBlockState);
                    standToCrouchBlock.hasExitTime = false;
                    standToCrouchBlock.duration = 0.10f;
                    standToCrouchBlock.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

                    var crouchToStandBlock = crouchBlockState.AddTransition(blockState);
                    crouchToStandBlock.hasExitTime = false;
                    crouchToStandBlock.duration = 0.10f;
                    crouchToStandBlock.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AvatarMask CreateOrUpdateHumanoidUpperBodyMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperBodyMaskPath);
            bool isNew = false;
            if (mask == null)
            {
                mask = new AvatarMask();
                isNew = true;
            }

            mask.transformCount = 0;
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, false);

            if (isNew)
                AssetDatabase.CreateAsset(mask, UpperBodyMaskPath);
            else
                EditorUtility.SetDirty(mask);

            return mask;
        }

        private static void RemoveStatesByName(AnimatorStateMachine sm, string[] stateNames)
        {
            foreach (string name in stateNames)
            {
                var found = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == name);
                if (found != null)
                {
                    foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == found).ToArray())
                    {
                        sm.RemoveAnyStateTransition(t);
                    }
                    sm.RemoveState(found);
                }
            }
        }

        private static void AddOrUpdateWeaponAttackState(
            AnimatorStateMachine sm,
            string stateName,
            AnimationClip clip,
            int weaponType,
            float clipSpeed,
            string triggerParam,
            bool interruptOnMovement,
            Vector3 position,
            AnimatorState returnState)
        {
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (state == null)
            {
                state = sm.AddState(stateName, position);
            }
            state.motion = clip;
            state.speed = clipSpeed;

            foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == state).ToArray())
            {
                sm.RemoveAnyStateTransition(t);
            }

            var anyTransition = sm.AddAnyStateTransition(state);
            anyTransition.hasExitTime = false;
            anyTransition.duration = 0.08f;
            anyTransition.canTransitionToSelf = false;
            anyTransition.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
            anyTransition.AddCondition(AnimatorConditionMode.Equals, weaponType, "WeaponType");

            if (returnState != null)
            {
                foreach (var oldT in state.transitions.ToArray())
                {
                    state.RemoveTransition(oldT);
                }

                var backTransition = state.AddTransition(returnState);
                backTransition.hasExitTime = true;
                backTransition.exitTime = 0.86f;
                backTransition.duration = 0.14f;

                if (interruptOnMovement)
                {
                    // If the player starts walking/running mid-swing on the Base Layer, blend legs back to locomotion while UpperBodyCombat finishes the swing
                    var moveCancel = state.AddTransition(returnState);
                    moveCancel.hasExitTime = false;
                    moveCancel.duration = 0.15f;
                    moveCancel.AddCondition(AnimatorConditionMode.Greater, 0.35f, "Speed");
                }
            }
        }

        private static void AddOrUpdateComboAttackState(
            AnimatorStateMachine sm,
            string stateName,
            AnimationClip clip,
            float clipSpeed,
            bool interruptOnMovement,
            Vector3 position,
            AnimatorState returnState)
        {
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (state == null)
            {
                state = sm.AddState(stateName, position);
            }
            state.motion = clip;
            state.speed = clipSpeed;

            foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == state).ToArray())
            {
                sm.RemoveAnyStateTransition(t);
            }

            if (returnState != null)
            {
                foreach (var oldT in state.transitions.ToArray())
                {
                    state.RemoveTransition(oldT);
                }

                var backTransition = state.AddTransition(returnState);
                backTransition.hasExitTime = true;
                backTransition.exitTime = 0.88f;
                backTransition.duration = 0.12f;

                if (interruptOnMovement)
                {
                    var moveCancel = state.AddTransition(returnState);
                    moveCancel.hasExitTime = false;
                    moveCancel.duration = 0.14f;
                    moveCancel.AddCondition(AnimatorConditionMode.Greater, 0.35f, "Speed");
                }
            }
        }

        private static void ReplaceStateClipIfFound(AnimatorStateMachine sm, string stateName, AnimationClip newClip, float speed = 1.0f)
        {
            if (newClip == null) return;
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (state != null)
            {
                state.motion = newClip;
                state.speed = speed;
                EditorUtility.SetDirty(state);
            }
        }

        private static void EnsureParameter(AnimatorController controller, string paramName, AnimatorControllerParameterType type)
        {
            if (controller.parameters.Any(p => p.name == paramName)) return;
            controller.AddParameter(paramName, type);
        }

        private static void AddOrUpdateTriggerState(
            AnimatorStateMachine sm,
            string stateName,
            AnimationClip clip,
            string triggerName,
            Vector3 position,
            bool returnToDefault)
        {
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (state == null)
            {
                state = sm.AddState(stateName, position);
                var anyTransition = sm.AddAnyStateTransition(state);
                anyTransition.hasExitTime = false;
                anyTransition.duration = 0.08f;
                anyTransition.canTransitionToSelf = false;
                anyTransition.AddCondition(AnimatorConditionMode.If, 0f, triggerName);

                if (returnToDefault && sm.defaultState != null)
                {
                    var backTransition = state.AddTransition(sm.defaultState);
                    backTransition.hasExitTime = true;
                    backTransition.exitTime = 0.9f;
                    backTransition.duration = 0.12f;
                }
            }
            state.motion = clip;
        }

        private static void ConfigurePlayerGameObject(GameObject playerObj, AnimatorController controller)
        {
            // 1. Hide placeholder grey Capsule mesh & disable duplicate CapsuleCollider
            Transform oldCapsule = playerObj.transform.Find("Capsule");
            if (oldCapsule != null)
            {
                var mr = oldCapsule.GetComponent<MeshRenderer>();
                if (mr != null) mr.enabled = false;
                var col = oldCapsule.GetComponent<CapsuleCollider>();
                if (col != null) col.enabled = false;
            }

            // 2. Instantiate Polygon Apocalypse Woman (or fallback humanoid character) as PlayerVisualModel
            Transform existingVisual = playerObj.transform.Find("PlayerVisualModel");
            if (existingVisual != null)
            {
                Object.DestroyImmediate(existingVisual.gameObject);
            }

            GameObject polygonWomanPrefab = FindPolygonApocalypseWomanPrefab();
            var charPrefab = polygonWomanPrefab ??
                             AssetDatabase.LoadAssetAtPath<GameObject>(GanzSePrefabPath) ??
                             AssetDatabase.LoadAssetAtPath<GameObject>(GanzSeOriginalPrefabPath) ??
                             AssetDatabase.LoadAssetAtPath<GameObject>(ArmatureModelPath);

            GameObject visualModelObj;
            if (charPrefab != null)
            {
                visualModelObj = (GameObject)PrefabUtility.InstantiatePrefab(charPrefab, playerObj.transform);
                if (PrefabUtility.IsPartOfPrefabInstance(visualModelObj))
                {
                    PrefabUtility.UnpackPrefabInstance(visualModelObj, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                }
                visualModelObj.name = "PlayerVisualModel";
            }
            else
            {
                visualModelObj = new GameObject("PlayerVisualModel");
                visualModelObj.transform.SetParent(playerObj.transform, false);
            }

            visualModelObj.transform.localPosition = Vector3.zero;
            visualModelObj.transform.localRotation = Quaternion.identity;
            visualModelObj.transform.localScale = Vector3.one;

            foreach (var t in visualModelObj.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.hideFlags = HideFlags.None;
                t.hideFlags = HideFlags.None;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                t.gameObject.isStatic = false;
            }

            foreach (var comp in visualModelObj.GetComponentsInChildren<Component>(true))
            {
                if (comp != null) comp.hideFlags = HideFlags.None;
            }

            // Configure modular parts only if using GanzSe fallback; if using Polygon Apocalypse Woman, clean inactive meshes & repair hair/backpack attachments
            ModularHeroController modularController = null;
            SkinnedMeshRenderer activeBodySmr = null;

            if (polygonWomanPrefab == null)
            {
                modularController = ConfigureGanzSeModularParts(visualModelObj);
            }
            else
            {
                foreach (var smr in visualModelObj.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToArray())
                {
                    if (smr == null) continue;
                    if (smr.gameObject.name == "SM_Chr_Cool_Female_01" || smr.gameObject.activeSelf)
                    {
                        smr.gameObject.SetActive(true);
                        smr.enabled = true;
                        activeBodySmr = smr;
                    }
                    else
                    {
                        Object.DestroyImmediate(smr.gameObject);
                    }
                }

                // Ensure hair (SM_Chr_Attach_Cool_Female_Hair_01), backpack (SM_Chr_Attach_Backpack_Large_Extras_01), and pouch (SM_Chr_Attach_Pouch_01) meshes are assigned & active
                foreach (var mf in visualModelObj.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null) continue;
                    mf.gameObject.SetActive(true);
                    if (mf.sharedMesh == null)
                    {
                        string attachPath = $"Assets/PolygonApocalypse/Models/{mf.gameObject.name}.fbx";
                        Mesh loadedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(attachPath);
                        if (loadedMesh != null)
                        {
                            mf.sharedMesh = loadedMesh;
                        }
                    }

                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr != null) mr.enabled = true;
                }
            }

            foreach (var renderer in visualModelObj.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = EnsureUrpMaterial(mats[i]);
                renderer.sharedMaterials = mats;

                if (renderer is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                    if (activeBodySmr == null && smr.gameObject.activeInHierarchy) activeBodySmr = smr;
                }
            }

            var animator = visualModelObj.GetComponentInChildren<Animator>();
            if (animator == null) animator = visualModelObj.AddComponent<Animator>();

            if (polygonWomanPrefab != null && File.Exists(PolygonCharactersModelPath))
            {
                Avatar charAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(PolygonCharactersModelPath);
                if (charAvatar != null) animator.avatar = charAvatar;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var eventReceiver = animator.GetComponent<PlayerAnimationEventReceiver>();
            if (eventReceiver == null) eventReceiver = animator.gameObject.AddComponent<PlayerAnimationEventReceiver>();

            // Build & save First-Person Right-Arm-Only Mesh asset so 1st-person view has zero torso/shoulder/neck clipping or polygon stretching
            Transform rightLowerArm = (animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.RightLowerArm) : null) ??
                                      FindChildRecursive(visualModelObj.transform, "Elbow_R") ??
                                      FindChildRecursive(visualModelObj.transform, "LowerArm_R");

            Mesh fullBodyMesh = activeBodySmr != null ? activeBodySmr.sharedMesh : null;
            Mesh fpRightArmMesh = null;

            if (activeBodySmr != null && fullBodyMesh != null && rightLowerArm != null)
            {
                fpRightArmMesh = PlayerCharacterController.BuildFirstPersonRightArmMesh(activeBodySmr, fullBodyMesh, rightLowerArm);
                if (fpRightArmMesh != null)
                {
                    if (File.Exists(FpRightArmMeshAssetPath))
                    {
                        AssetDatabase.DeleteAsset(FpRightArmMeshAssetPath);
                    }
                    AssetDatabase.CreateAsset(fpRightArmMesh, FpRightArmMeshAssetPath);
                }
            }

            // 3. Attach WeaponSocket_TP inside RightHand palm (No Shield on LeftHand)
            Transform rightHand = null;
            if (animator.isHuman)
            {
                rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            }

            if (rightHand == null)
            {
                rightHand = FindChildRecursive(visualModelObj.transform, "Hand_R") ??
                            FindChildRecursive(visualModelObj.transform, "hand_r") ??
                            FindChildRecursive(visualModelObj.transform, "Right_Hand");
            }

            Transform weaponSocket = null;
            GameObject[] tpWeapons = new GameObject[3];

            if (rightHand != null)
            {
                weaponSocket = rightHand.Find("WeaponSocket_TP");
                if (weaponSocket != null)
                {
                    Object.DestroyImmediate(weaponSocket.gameObject);
                }

                var socketObj = new GameObject("WeaponSocket_TP");
                weaponSocket = socketObj.transform;
                weaponSocket.SetParent(rightHand, false);
                PlayerCharacterController.ConfigureWeaponSocketForHandBone(weaponSocket, rightHand, animator);
                tpWeapons = InstantiateWeaponSet(weaponSocket, false);
            }

            // Clean up any old disembodied FirstPersonWeaponPivot
            var fpc = playerObj.GetComponent<FirstPersonController>();
            Transform cameraRoot = fpc != null && fpc.CinemachineCameraTarget != null
                ? fpc.CinemachineCameraTarget.transform
                : playerObj.transform.Find("PlayerCameraRoot");

            if (cameraRoot != null)
            {
                Transform oldFpPivot = cameraRoot.Find("FirstPersonWeaponPivot");
                if (oldFpPivot != null)
                {
                    Object.DestroyImmediate(oldFpPivot.gameObject);
                }
                cameraRoot.localPosition = new Vector3(0f, 1.50f, 0f);
            }

            if (fpc != null)
            {
                fpc.MoveSpeed = 4.0f;
                fpc.SprintSpeed = 6.0f;
                fpc.JumpHeight = 1.35f;
                fpc.TopClamp = 70.0f;
                fpc.BottomClamp = -65.0f;
                EditorUtility.SetDirty(fpc);
            }

            // 4. Wire up PlayerCharacterController component
            var pcc = playerObj.GetComponent<PlayerCharacterController>();
            if (pcc == null) pcc = playerObj.AddComponent<PlayerCharacterController>();

            eventReceiver.owner = pcc;
            pcc.setupVersion = TargetSetupVersion;
            pcc.firstPersonController = fpc;
            pcc.characterController = playerObj.GetComponent<CharacterController>();
            pcc.starterInputs = playerObj.GetComponent<StarterAssetsInputs>();
            pcc.characterAnimator = animator;
            pcc.characterModelRoot = visualModelObj.transform;
            pcc.modularHeroController = modularController;
            pcc.bodySkinnedMeshRenderer = activeBodySmr;
            pcc.fullBodyMesh = fullBodyMesh;
            pcc.firstPersonRightArmMesh = fpRightArmMesh;
            pcc.cameraRoot = cameraRoot;
            pcc.mainCamera = Camera.main;
            pcc.rightHandWeaponSocket = weaponSocket;
            pcc.firstPersonWeaponPivot = null;
            pcc.thirdPersonWeapons = tpWeapons;
            pcc.firstPersonWeapons = new GameObject[0];
            pcc.crouchMoveSpeed = 2.0f;
            pcc.swordAttackRange = 2.2f;
            pcc.spearAttackRange = 3.2f;
            pcc.spearWhirlwindRadius = 2.8f;
            pcc.axeAttackRange = 2.5f;
            pcc.swordComboDamage = new int[] { 30, 35, 40 };
            pcc.spearComboDamage = new int[] { 25, 25, 45 };
            pcc.axeComboDamage = new int[] { 65, 85 };
            pcc.perfectParryWindow = 0.30f;
            pcc.thirdPersonCameraDistance = 2.15f;
            pcc.thirdPersonShoulderOffset = new Vector3(0.46f, 0.14f, 0f);
            pcc.thirdPersonTopClamp = 42.0f;
            pcc.thirdPersonBottomClamp = -30.0f;

            var followCamObj = GameObject.Find("PlayerFollowCamera");
            if (followCamObj != null)
            {
                var followCam = followCamObj.GetComponent<CinemachineThirdPersonFollow>();
                pcc.followCameraComponent = followCam;
                if (followCam != null)
                {
                    followCam.CameraDistance = pcc.isThirdPersonView ? pcc.thirdPersonCameraDistance : 0f;
                    followCam.ShoulderOffset = pcc.isThirdPersonView ? pcc.thirdPersonShoulderOffset : Vector3.zero;
                    followCam.VerticalArmLength = pcc.isThirdPersonView ? 0.08f : 0f;
                    followCam.CameraSide = pcc.isThirdPersonView ? 0.80f : 0.50f;
                    EditorUtility.SetDirty(followCam);
                }

                var vcam = followCamObj.GetComponent<CinemachineCamera>();
                if (vcam != null)
                {
                    var lens = vcam.Lens;
                    lens.FieldOfView = pcc.isThirdPersonView ? 62f : 60f;
                    lens.NearClipPlane = 0.03f;
                    vcam.Lens = lens;
                    EditorUtility.SetDirty(vcam);
                }

                var perlin = followCamObj.GetComponent<CinemachineBasicMultiChannelPerlin>();
                if (perlin != null)
                {
                    perlin.PivotOffset = Vector3.zero;
                    perlin.AmplitudeGain = 0.10f;
                    EditorUtility.SetDirty(perlin);
                }
            }

            pcc.ApplyCameraViewMode();
            EditorUtility.SetDirty(playerObj);
            EditorUtility.SetDirty(pcc);
        }

        private static ModularHeroController ConfigureGanzSeModularParts(GameObject visualModelObj)
        {
            Transform armorRoot = visualModelObj.transform.Find("ARMOR PARTS");
            Transform faceRoot = visualModelObj.transform.Find("FACE DETAILS PARTS")
                                 ?? (visualModelObj.transform.childCount >= 4 ? visualModelObj.transform.GetChild(3) : null);

            if (armorRoot == null && faceRoot == null) return null;

            var modularController = visualModelObj.GetComponent<ModularHeroController>();
            if (modularController == null)
            {
                modularController = visualModelObj.AddComponent<ModularHeroController>();
            }
            modularController.armorPartsRoot = armorRoot;
            modularController.facePartsRoot = faceRoot;
            modularController.showHelmet = false;

            if (armorRoot != null)
            {
                foreach (Transform category in armorRoot)
                {
                    SelectSingleChildVariation(category, 0);
                }
            }

            if (faceRoot != null)
            {
                foreach (Transform category in faceRoot)
                {
                    SelectSingleChildVariation(category, 0);
                }
            }

            modularController.ToggleHelmet();
            EditorUtility.SetDirty(modularController);
            return modularController;
        }

        private static void SelectSingleChildVariation(Transform category, int preferredIndex)
        {
            if (category == null || category.childCount == 0) return;
            int idx = Mathf.Clamp(preferredIndex, 0, category.childCount - 1);
            for (int i = 0; i < category.childCount; i++)
            {
                category.GetChild(i).gameObject.SetActive(i == idx);
            }
        }

        private static GameObject[] InstantiateWeaponSet(Transform parentSocket, bool isFirstPerson)
        {
            GameObject[] result = new GameObject[3];
            float[] tipHeights = new float[] { 0.72f, 1.05f, 0.62f };

            Material steelMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/BrokenVector/LowPolyDungeon/Materials/Steel.mat");
            Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/BrokenVector/LowPolyDungeon/Materials/Wood_Polished.mat");

            for (int i = 0; i < 3; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPaths[i])
                             ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackWeaponPrefabPaths[i]);

                GameObject holder = new GameObject(WeaponNames[i] + (isFirstPerson ? "_FP" : "_TP"));
                holder.transform.SetParent(parentSocket, false);
                holder.transform.localPosition = Vector3.zero;
                holder.transform.localRotation = Quaternion.identity;
                holder.transform.localScale = Vector3.one;

                GameObject meshObj;
                if (prefab != null)
                {
                    meshObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
                    if (PrefabUtility.IsPartOfPrefabInstance(meshObj))
                    {
                        PrefabUtility.UnpackPrefabInstance(meshObj, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    }
                }
                else
                {
                    meshObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    meshObj.transform.SetParent(holder.transform, false);
                }

                foreach (var t in holder.GetComponentsInChildren<Transform>(true))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                    t.gameObject.isStatic = false;
                    t.gameObject.layer = 0;
                }

                foreach (var col in holder.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(col);
                }

                PlayerCharacterController.ApplyExactWeaponMeshAlignment(meshObj.transform, i);

                foreach (var renderer in holder.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = renderer.sharedMaterials;
                    for (int mIdx = 0; mIdx < mats.Length; mIdx++)
                    {
                        if (mats[mIdx] == null || mats[mIdx].shader == null || !mats[mIdx].shader.name.StartsWith("Universal Render Pipeline"))
                        {
                            if (steelMat != null && woodMat != null)
                            {
                                if (i == 0)
                                    mats[mIdx] = (mIdx == 0) ? woodMat : steelMat;
                                else if (i == 1)
                                    mats[mIdx] = (mIdx == 0) ? steelMat : woodMat;
                                else
                                    mats[mIdx] = (mIdx == 0) ? woodMat : steelMat;
                            }
                            else
                            {
                                mats[mIdx] = EnsureUrpMaterial(mats[mIdx]);
                            }
                        }
                    }
                    renderer.sharedMaterials = mats;
                }

                var trailObj = new GameObject("BladeTrail");
                trailObj.transform.SetParent(holder.transform, false);
                trailObj.transform.localPosition = new Vector3(0f, tipHeights[i], 0f);
                var trail = trailObj.AddComponent<TrailRenderer>();
                trail.time = 0.16f;
                trail.minVertexDistance = 0.02f;
                trail.startWidth = 0.12f;
                trail.endWidth = 0.0f;
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.receiveShadows = false;
                trail.emitting = false;

                holder.SetActive(i == 0);
                result[i] = holder;
            }

            return result;
        }

        private static Vector3 GetSubmeshVertexAverage(Mesh m, int submeshIndex, Quaternion rot, out float spanY)
        {
            var subMesh = m.GetSubMesh(submeshIndex);
            if (subMesh.bounds.size.sqrMagnitude > 0.00001f)
            {
                Vector3 c = rot * subMesh.bounds.center;
                Vector3 ext = subMesh.bounds.extents;
                float minB = float.MaxValue;
                float maxB = float.MinValue;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 corner = rot * (subMesh.bounds.center + new Vector3(ext.x * sx, ext.y * sy, ext.z * sz));
                            if (corner.y < minB) minB = corner.y;
                            if (corner.y > maxB) maxB = corner.y;
                        }
                spanY = maxB - minB;
                return c;
            }

            if (!m.isReadable)
            {
                spanY = 0f;
                return rot * m.bounds.center;
            }

            Vector3[] verts = m.vertices;
            int[] tris = m.GetTriangles(submeshIndex);
            if (tris == null || tris.Length == 0 || verts == null || verts.Length == 0)
            {
                spanY = 0f;
                return rot * m.bounds.center;
            }

            Vector3 sum = Vector3.zero;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            int count = 0;

            for (int i = 0; i < tris.Length; i++)
            {
                Vector3 v = rot * verts[tris[i]];
                sum += v;
                if (v.y < minY) minY = v.y;
                if (v.y > maxY) maxY = v.y;
                count++;
            }

            spanY = maxY - minY;
            return sum / Mathf.Max(1, count);
        }

        private static Material EnsureUrpMaterial(Material mat)
        {
            if (mat == null) return null;
            if (mat.shader != null && mat.shader.name.StartsWith("Universal Render Pipeline")) return mat;

            string safeName = string.Join("_", mat.name.Split(Path.GetInvalidFileNameChars()));
            string urpMatPath = $"Assets/Materials/Characters/{safeName}_URP.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(urpMatPath);
            if (existing != null) return existing;

            var urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null) return mat;

            var newMat = new Material(urpShader) { name = safeName + "_URP" };
            Texture mainTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") :
                              (mat.HasProperty("_Texture") ? mat.GetTexture("_Texture") :
                              (mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null));
            Color baseCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                            (mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white);

            if (mainTex != null) newMat.SetTexture("_BaseMap", mainTex);
            newMat.SetColor("_BaseColor", baseCol);
            newMat.SetFloat("_Smoothness", 0.1f);

            AssetDatabase.CreateAsset(newMat, urpMatPath);
            return newMat;
        }

        private static float CalcComboSpeed(AnimationClip clip, PlayerCharacterController.WeaponType weapon, int step)
        {
            if (clip == null || clip.length <= 0.01f) return 1.0f;
            return Mathf.Clamp(clip.length / PlayerCharacterController.GetComboDuration(weapon, step), 0.6f, 3.0f);
        }

        private static void ResolveDirectionalPair(string pathA, string pathB, bool lateral, out AnimationClip positive, out AnimationClip negative)
        {
            AnimationClip clipA = LoadClipAtPath(pathA);
            AnimationClip clipB = LoadClipAtPath(pathB);

            if (clipA == null && clipB == null)
            {
                positive = null;
                negative = null;
                return;
            }
            if (clipA == null || clipB == null)
            {
                AnimationClip single = clipA ?? clipB;
                positive = single;
                negative = single;
                Debug.Log($"[PlayerCharacterSetup] Single directional clip used for both sides: {single.name}");
                return;
            }

            float scoreA = ScoreClipDirection(clipA, lateral);
            float scoreB = ScoreClipDirection(clipB, lateral);
            bool sameSign = scoreA * scoreB > 0f;
            bool bothTiny = Mathf.Abs(scoreA) < 0.01f && Mathf.Abs(scoreB) < 0.01f;

            if (sameSign || bothTiny)
            {
                if (lateral)
                {
                    negative = clipA;
                    positive = clipB;
                }
                else
                {
                    positive = clipA;
                    negative = clipB;
                }
                Debug.LogWarning($"[PlayerCharacterSetup] Ambiguous direction scores for {(lateral ? "Strafe" : "Walk/Run")} ({clipA.name}={scoreA:F4}, {clipB.name}={scoreB:F4}); fallback applied (+={positive.name}, -={negative.name}).");
                return;
            }

            if (scoreA >= scoreB)
            {
                positive = clipA;
                negative = clipB;
            }
            else
            {
                positive = clipB;
                negative = clipA;
            }
            Debug.Log($"[PlayerCharacterSetup] Resolved {(lateral ? "Strafe" : "Walk/Run")}: {clipA.name}={scoreA:F4}, {clipB.name}={scoreB:F4} -> +={(positive != null ? positive.name : "null")}, -={(negative != null ? negative.name : "null")}");
        }

        private static float ScoreClipDirection(AnimationClip clip, bool lateral)
        {
            if (clip == null || clip.length <= 0.001f) return 0f;

            string axis = lateral ? "x" : "z";
            var bindings = AnimationUtility.GetCurveBindings(clip);

            AnimationCurve rootAxis = null;
            AnimationCurve leftAxis = null;
            AnimationCurve leftY = null;
            AnimationCurve rightAxis = null;
            AnimationCurve rightY = null;

            foreach (var b in bindings)
            {
                if (b.propertyName == "RootT." + axis) rootAxis = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "LeftFootT." + axis) leftAxis = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "LeftFootT.y") leftY = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "RightFootT." + axis) rightAxis = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "RightFootT.y") rightY = AnimationUtility.GetEditorCurve(clip, b);
            }

            if (rootAxis != null)
            {
                float rootDelta = rootAxis.Evaluate(clip.length) - rootAxis.Evaluate(0f);
                if (Mathf.Abs(rootDelta) > 0.25f)
                {
                    return rootDelta;
                }
            }

            float sum = AccumulatePlantedFootSlide(leftAxis, leftY, clip.length)
                      + AccumulatePlantedFootSlide(rightAxis, rightY, clip.length);
            return -sum;
        }

        private static float AccumulatePlantedFootSlide(AnimationCurve axisCurve, AnimationCurve yCurve, float length)
        {
            if (axisCurve == null || yCurve == null || length <= 0.001f) return 0f;

            const int steps = 120;
            float minY = float.MaxValue;
            for (int i = 0; i <= steps; i++)
            {
                float y = yCurve.Evaluate(length * (i / (float)steps));
                if (y < minY) minY = y;
            }

            float sum = 0f;
            float threshold = minY + 0.04f;
            float prevT = 0f;
            for (int i = 1; i <= steps; i++)
            {
                float t = length * (i / (float)steps);
                if (yCurve.Evaluate(t) <= threshold)
                {
                    sum += axisCurve.Evaluate(t) - axisCurve.Evaluate(prevT);
                }
                prevT = t;
            }
            return sum;
        }

        private static void AddOrUpdateIndexedTriggerState(
            AnimatorStateMachine sm,
            string stateName,
            AnimationClip clip,
            string triggerParam,
            string indexParam,
            int indexValue,
            Vector3 position,
            AnimatorState returnState,
            bool interruptOnMovement)
        {
            if (clip == null) return;
            var state = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName);
            if (state == null) state = sm.AddState(stateName, position);
            state.motion = clip;
            state.speed = 1.0f;

            foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == state).ToArray())
            {
                sm.RemoveAnyStateTransition(t);
            }

            var anyTransition = sm.AddAnyStateTransition(state);
            anyTransition.hasExitTime = false;
            anyTransition.duration = 0.06f;
            anyTransition.canTransitionToSelf = false;
            anyTransition.AddCondition(AnimatorConditionMode.If, 0f, triggerParam);
            anyTransition.AddCondition(AnimatorConditionMode.Equals, indexValue, indexParam);

            foreach (var oldT in state.transitions.ToArray())
            {
                state.RemoveTransition(oldT);
            }

            if (returnState != null)
            {
                var backTransition = state.AddTransition(returnState);
                backTransition.hasExitTime = true;
                backTransition.exitTime = 0.85f;
                backTransition.duration = 0.12f;

                if (interruptOnMovement)
                {
                    var moveCancel = state.AddTransition(returnState);
                    moveCancel.hasExitTime = false;
                    moveCancel.duration = 0.12f;
                    moveCancel.AddCondition(AnimatorConditionMode.Greater, 0.4f, "Speed");
                }
            }
        }

        private static bool IsTrueCrouchWalkClip(AnimationClip clip)
        {
            if (clip == null || clip.length <= 0.05f) return false;
            var bindings = AnimationUtility.GetCurveBindings(clip);
            AnimationCurve rootY = null;
            AnimationCurve rootZ = null;
            AnimationCurve leftZ = null;
            AnimationCurve rightZ = null;

            foreach (var b in bindings)
            {
                if (b.propertyName == "RootT.y") rootY = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "RootT.z") rootZ = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "LeftFootT.z") leftZ = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "RightFootT.z") rightZ = AnimationUtility.GetEditorCurve(clip, b);
            }

            float dy = rootY != null ? Mathf.Abs(rootY.Evaluate(clip.length) - rootY.Evaluate(0f)) : 0f;
            if (dy >= 0.12f) return false;

            float dz = rootZ != null ? Mathf.Abs(rootZ.Evaluate(clip.length) - rootZ.Evaluate(0f)) : 0f;
            if (dz > 0.25f) return true;

            float footSpan = Mathf.Max(CurveSpan(leftZ, clip.length), CurveSpan(rightZ, clip.length));
            return footSpan > 0.18f;
        }

        private static float CurveSpan(AnimationCurve c, float len)
        {
            if (c == null || len <= 0.01f) return 0f;
            float minV = float.MaxValue, maxV = float.MinValue;
            for (int i = 0; i <= 40; i++)
            {
                float v = c.Evaluate(len * (i / 40f));
                if (v < minV) minV = v;
                if (v > maxV) maxV = v;
            }
            return maxV - minV;
        }

        private static void CreateOrUpdateCombatAudioProfile(AnimatorController controller, Mesh fpArmMesh)
        {
            Directory.CreateDirectory("Assets/Resources");
            var profile = AssetDatabase.LoadAssetAtPath<PlayerCombatAudioProfile>(CombatAudioProfilePath);
            bool isNew = profile == null;
            if (isNew)
            {
                profile = ScriptableObject.CreateInstance<PlayerCombatAudioProfile>();
            }

            profile.animatorController = controller;
            profile.fpRightArmMesh = fpArmMesh;
            profile.weaponPrefabs = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                profile.weaponPrefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPaths[i])
                                            ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackWeaponPrefabPaths[i]);
            }
            profile.steelMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/BrokenVector/LowPolyDungeon/Materials/Steel.mat");
            profile.woodMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prefabs/BrokenVector/LowPolyDungeon/Materials/Wood_Polished.mat");

            profile.swingWhooshClips = LoadAudioArray(
                "Assets/Epic Game Hits SFX/Organice Ice Next Page Slide Transition 1.wav",
                "Assets/Epic Game Hits SFX/Organice Ice Next Page Slide Transition 2.wav");
            profile.weaponSwitchClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Change Weapon.wav");
            profile.lightMeleeHitClips = LoadAudioArray(
                "Assets/Epic Game Hits SFX/Mech Game Item hit 11.wav",
                "Assets/Epic Game Hits SFX/Mech Game Item hit 14.wav",
                "Assets/Epic Game Hits SFX/Mech Game Item hit 15.wav");
            profile.heavyMeleeHitClips = LoadAudioArray(
                "Assets/Epic Game Hits SFX/Play Game Mech Hit 4.wav",
                "Assets/Epic Game Hits SFX/Mech Game Item hit 3.wav");
            profile.stealthCritHitClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Simulate TrophyOnWinner Impact.wav");
            profile.surfaceHitClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Wooden Game Item Hit.wav");

            profile.blockRaiseClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-20.wav");
            profile.blockImpactClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Animation Block impact2.wav");
            profile.perfectParryClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Play Game Mech Hit 3.wav");
            profile.playerHurtClips = LoadAudioArray(
                "Assets/Epic Game Hits SFX/Mech Game Item hit 10.wav",
                "Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-35.wav");
            profile.playerDeathClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFXLose.wav");
            profile.victoryClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFXWin.wav");

            profile.jumpClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-07.wav");
            profile.landClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Starter Assets/Runtime/ThirdPersonController/Character/Sfx/Player_Land.wav")
                               ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Prefabs/Starter Assets/Runtime/ThirdPersonController/Character/Sfx/Player_Land.wav");

            List<AudioClip> steps = new List<AudioClip>();
            for (int i = 1; i <= 10; i++)
            {
                var step = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Starter Assets/Runtime/ThirdPersonController/Character/Sfx/Player_Footstep_{i:00}.wav")
                           ?? AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Prefabs/Starter Assets/Runtime/ThirdPersonController/Character/Sfx/Player_Footstep_{i:00}.wav");
                if (step != null) steps.Add(step);
            }
            profile.footstepClips = steps.ToArray();

            profile.potionDrinkClips = LoadAudioArray(
                "Assets/Epic Game Hits SFX/Recharge Energy1.wav",
                "Assets/Epic Game Hits SFX/Recharge Energy2.wav",
                "Assets/Epic Game Hits SFX/Recharge Energy3.wav");
            profile.uiTickClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Casual Game Sounds U6/CasualGameSounds/DM-CGS-01.wav");
            profile.itemPickupClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Quick Game Item Pick Up.wav");
            profile.keyPickupClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Quick Magic Game Item Pick Up.wav");
            profile.potionPickupClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Sweet Tech Game Item Pick Up Sound.wav");
            profile.weaponUnlockFanfareClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Epic Game Hits SFX/Recharge Energy or Skill UI Sound 7.wav");
            profile.creatureHitPopClips = LoadAudioArray(
                "Assets/Epic Game Hits SFX/Arcade Creature Hit Pop 3.wav",
                "Assets/Epic Game Hits SFX/Arcade Creature Hit Pop 4.wav");

            if (isNew)
            {
                AssetDatabase.CreateAsset(profile, CombatAudioProfilePath);
            }
            else
            {
                EditorUtility.SetDirty(profile);
            }
        }

        private static AudioClip[] LoadAudioArray(params string[] paths)
        {
            List<AudioClip> list = new List<AudioClip>();
            foreach (string p in paths)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (c != null) list.Add(c);
            }
            return list.ToArray();
        }

        [MenuItem("Tools/Paramnesia/Spawn Weapon Pickup In Scene (Sword, Spear, Axe)")]
        public static void SpawnWeaponPickupsMenu()
        {
            var cam = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.camera : Camera.main;
            Vector3 basePos = cam != null ? cam.transform.position + cam.transform.forward * 3.0f : Vector3.up;
            basePos.y = Mathf.Max(0.9f, basePos.y);

            for (int i = 0; i < 3; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WeaponPrefabPaths[i])
                             ?? AssetDatabase.LoadAssetAtPath<GameObject>(FallbackWeaponPrefabPaths[i]);
                var go = new GameObject($"Pickup_{(PlayerCharacterController.WeaponType)i}");
                go.transform.position = basePos + Vector3.right * ((i - 1) * 1.5f);
                if (prefab != null)
                {
                    var vis = (GameObject)PrefabUtility.InstantiatePrefab(prefab, go.transform);
                    vis.transform.localPosition = Vector3.zero;
                    foreach (var c in vis.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                }
                var pickup = go.AddComponent<WeaponPickup>();
                pickup.weaponType = (PlayerCharacterController.WeaponType)i;
                Undo.RegisterCreatedObjectUndo(go, "Spawn Weapon Pickup");
            }
        }

        private static void ImportMixamoHumanoidFbxFolder()
        {
            if (!Directory.Exists(SourceAnimFolder)) return;

            string[] loopingFiles = new[]
            {
                "Breathing_Idle",
                "Walking",
                "Running",
                "Crouch_Idle",
                "Crouched_Walking",
                "Sword_And_Shield_Idle",
                "Sword_And_Shield_Walk",
                "Sword_And_Shield_Run",
                "Sword_And_Shield_Strafe",
                "Sword_And_Shield_Crouch_Idle",
                "Block_Idle"
            };

            foreach (string fbxPath in Directory.GetFiles(SourceAnimFolder, "*.fbx"))
            {
                string assetPath = fbxPath.Replace("\\", "/");
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null) continue;

                string baseName = Path.GetFileNameWithoutExtension(assetPath);
                bool shouldLoop = loopingFiles.Any(l => baseName.IndexOf(l, System.StringComparison.OrdinalIgnoreCase) >= 0);

                bool needsReimport = false;
                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.SaveAndReimport();
                }

                if (baseName.Equals("Sword_And_Shield_Crouching", System.StringComparison.OrdinalIgnoreCase))
                {
                    var probeClip = LoadClipAtPath(assetPath);
                    shouldLoop = IsTrueCrouchWalkClip(probeClip);
                }

                var clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    clips = importer.defaultClipAnimations;
                    needsReimport = true;
                }

                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i].loopTime != shouldLoop ||
                            clips[i].loopPose != shouldLoop ||
                            !clips[i].lockRootRotation ||
                            !clips[i].keepOriginalOrientation ||
                            !clips[i].lockRootHeightY ||
                            clips[i].keepOriginalPositionY ||
                            !clips[i].heightFromFeet ||
                            clips[i].lockRootPositionXZ ||
                            clips[i].keepOriginalPositionXZ)
                        {
                            clips[i].name = baseName;
                            clips[i].loopTime = shouldLoop;
                            clips[i].loopPose = shouldLoop;
                            clips[i].lockRootRotation = true;
                            clips[i].keepOriginalOrientation = true;
                            clips[i].lockRootHeightY = true;
                            clips[i].keepOriginalPositionY = false;
                            clips[i].heightFromFeet = true;
                            clips[i].lockRootPositionXZ = false;
                            clips[i].keepOriginalPositionXZ = false;
                            needsReimport = true;
                        }
                    }
                    if (needsReimport)
                    {
                        importer.clipAnimations = clips;
                        importer.SaveAndReimport();
                    }
                }
            }
        }

        private static AnimationClip CreateOrUpdateCrouchClip(string path)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            bool isNew = false;
            if (clip == null)
            {
                clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(path) };
                isNew = true;
            }
            clip.ClearCurves();

            AnimationCurve breatheCurve = new AnimationCurve(
                new Keyframe(0f, -0.38f),
                new Keyframe(1f, -0.36f),
                new Keyframe(2f, -0.38f));
            clip.SetCurve("", typeof(Transform), "localPosition.y", breatheCurve);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew) AssetDatabase.CreateAsset(clip, path);
            else EditorUtility.SetDirty(clip);
            return clip;
        }

        private static Transform FindChildRecursive(Transform parent, string targetName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == targetName) return child;
                var found = FindChildRecursive(child, targetName);
                if (found != null) return found;
            }
            return null;
        }
    }
}
