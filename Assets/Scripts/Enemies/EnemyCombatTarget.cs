using UnityEngine;
using StealthGame.Player;

namespace StealthGame
{
    /// <summary>
    /// Handles enemy health, melee hit reactions (crimson flash, hit-spark burst, knockback & humanoid
    /// stagger animation), stealth backstab detection, active enemy pursuit & counter-attacks when the
    /// player is detected, parry stagger, floating health bar UI, and humanoid death animation.
    /// </summary>
    [DisallowMultipleComponent]
    public class EnemyCombatTarget : MonoBehaviour
    {
        [Header("Health")]
        public int maxHealth = 100;
        public int currentHealth = 100;
        public bool IsDead { get; private set; }

        [Header("Combat & Counter-Attack")]
        public bool enableCounterAttack = true;
        public float chaseSpeed = 1.75f;
        public float attackReach = 2.05f;
        public float attackCooldown = 2.2f;
        public int attackDamage = 18;
        [Tooltip("Seconds from the start of each attack animation to its strike (or throw release) frame. One entry per attack animation, picked at random through the AttackIndex animator parameter.")]
        public float[] attackWindups = { 0.48f };

        [Header("Ranged & Drops")]
        [Tooltip("When set, the attack throws this projectile instead of striking in melee.")]
        public GameObject projectilePrefab;
        public float projectileSpeed = 11f;
        [Tooltip("A thrower holds fire while the player is closer than this, so it never lands point-blank melee-like hits.")]
        public float minProjectileRange = 3f;
        [Tooltip("Collectible spawned on death.")]
        public GameObject dropPrefab;
        [Tooltip("Go limp and fall with the killing blow instead of playing the death animation.")]
        public bool ragdollOnDeath = true;

        [Header("Boss")]
        [Tooltip("Super armor: hits never flinch, push, turn it or cancel its wind-up, and its health bar is drawn by its AI instead of overhead.")]
        public bool isBoss;
        /// <summary>Rewrites each incoming hit before it lands (boss armor, weak points, invulnerability); 0 or less ignores the hit.</summary>
        public System.Func<int, int> damageFilter;

        [Header("References")]
        public EnemyDetection enemyDetection;
        public Animator enemyAnimator;
        public Collider enemyCollider;

        private Renderer[] _renderers;
        private MaterialPropertyBlock _propBlock;
        private float _flashTimer;
        private Color _flashTintColor = new Color(1.0f, 0.22f, 0.22f, 1f);
        private float _flinchTimer;
        private float _staggerTimer;
        private float _aggroTimer;
        private float _attackCooldownTimer;
        private float _attackWindupTimer;
        private bool _isWindingUpAttack;
        private float _attackWindupDuration = 0.48f;
        private EnemyProjectile _heldProjectile;
        private float _deathTime = -999f;
        private float _lastDamagedTime = -999f;
        private bool _lastHitWasCrit;
        private Vector3 _flinchDirection;
        private bool _difficultyScaled;
        private float _baseCooldown = -1f;

        private Transform _spineBone;
        private Transform _rightUpperArmBone;
        private Transform _rightLowerArmBone;
        private Transform _leftUpperLegBone;
        private Transform _rightUpperLegBone;
        private float _walkCycle;

        private static Texture2D _barTex;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int HitTriggerId = Animator.StringToHash("Hit");
        private static readonly int DeathTriggerId = Animator.StringToHash("Death");
        private static readonly int IsDeadBoolId = Animator.StringToHash("IsDead");
        private static readonly int AttackIndexId = Animator.StringToHash("AttackIndex");
        private float _barHeight = 2.15f;

        public bool IsFlinching => _flinchTimer > 0.15f;
        private ZombieBrain _ai;
        public bool IsStaggered => _staggerTimer > 0f;
        public bool IsWindingUpAttack => _isWindingUpAttack;

        private void Awake()
        {
            currentHealth = maxHealth;
            _baseCooldown = attackCooldown;
            _ai = GetComponent<ZombieBrain>();
            if (enemyDetection == null) enemyDetection = GetComponent<EnemyDetection>();
            if (enemyAnimator == null) enemyAnimator = GetComponentInChildren<Animator>();
            if (enemyCollider == null) enemyCollider = GetComponent<Collider>();
            if (enemyCollider != null) _barHeight = enemyCollider.bounds.max.y - transform.position.y + 0.15f;

            _renderers = GetComponentsInChildren<Renderer>(true);
            _propBlock = new MaterialPropertyBlock();

            if (enemyAnimator != null && enemyAnimator.isHuman)
            {
                _spineBone = enemyAnimator.GetBoneTransform(HumanBodyBones.Spine)
                             ?? enemyAnimator.GetBoneTransform(HumanBodyBones.Chest);
                _rightUpperArmBone = enemyAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rightLowerArmBone = enemyAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _leftUpperLegBone = enemyAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _rightUpperLegBone = enemyAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            }
        }

        /// <summary>
        /// Applies room/level combat progression multipliers idempotently to non-boss enemies.
        /// Boss Brute handles its own two-phase progression via BossBruteAI.
        /// </summary>
        public void ApplyDifficultyScaling(float healthMult, float damageMult, float cooldownMult, float speedMult)
        {
            if (isBoss) return;
            if (_baseCooldown <= 0f) _baseCooldown = attackCooldown;

            if (!_difficultyScaled)
            {
                _difficultyScaled = true;
                maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * healthMult));
                currentHealth = maxHealth;
                attackDamage = Mathf.Max(1, Mathf.RoundToInt(attackDamage * damageMult));
                chaseSpeed *= speedMult;

                if (_ai != null)
                {
                    _ai.runSpeed *= speedMult;
                }
            }

            attackCooldown = Mathf.Max(0.85f, _baseCooldown * cooldownMult);
        }

        public bool CanBeStealthBackstabbed(Transform attacker)
        {
            if (IsDead || attacker == null) return false;

            // Undetected enemy or attacker sneaking behind the enemy's back
            bool undetected = enemyDetection != null && !enemyDetection.IsPlayerDetected && _aggroTimer <= 0f && (_ai == null || !_ai.IsAlerted);
            Vector3 toAttacker = (attacker.position - transform.position);
            toAttacker.y = 0f;
            bool isBehind = toAttacker.sqrMagnitude > 0.001f &&
                            Vector3.Dot(transform.forward, toAttacker.normalized) < -0.10f;

            return undetected || isBehind;
        }

        public void TakeDamage(int damage)
        {
            TakeDamage(damage, false);
        }

        public void TakeDamage(int damage, bool isCriticalBackstab)
        {
            if (IsDead || damage <= 0) return;
            if (damageFilter != null && (damage = damageFilter(damage)) <= 0) return;

            currentHealth = Mathf.Max(0, currentHealth - damage);
            _lastDamagedTime = Time.time;
            _lastHitWasCrit = isCriticalBackstab;
            _aggroTimer = 6.0f;
            if (!isBoss) _isWindingUpAttack = false;
            _flashTintColor = isCriticalBackstab
                ? new Color(1.0f, 0.72f, 0.15f, 1f)
                : new Color(1.0f, 0.22f, 0.22f, 1f);
            _flashTimer = 0.24f;
            if (!isBoss) _flinchTimer = 0.35f;

            Transform playerTransform = GetPlayerTransform();
            if (playerTransform != null)
            {
                Vector3 away = transform.position - playerTransform.position;
                away.y = 0f;
                _flinchDirection = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;

                if (!isBoss && currentHealth > 0 && away.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-_flinchDirection), 0.65f);
                }

                float knockDist = isCriticalBackstab ? 0.32f : 0.18f;
                if (!isBoss) MoveKnockback(_flinchDirection * knockDist);
                if (_ai != null && currentHealth > 0) _ai.OnDamaged(playerTransform.position);
            }
            else
            {
                _flinchDirection = -transform.forward;
            }

            ApplyFlashColor(true);
            SpawnHitSparkBurst(transform.position + Vector3.up * 1.15f, isCriticalBackstab ? 30 : 18);

            AudioManager.Instance?.PlayRandom3D(AudioManager.Instance.creatureHitPopClips, transform.position + Vector3.up, 0.8f);

            if (currentHealth <= 0)
            {
                Die();
            }
            else if (!isBoss && enemyAnimator != null && HasParameter(enemyAnimator, HitTriggerId))
            {
                enemyAnimator.SetTrigger(HitTriggerId);
            }
        }

        public void ApplyParryStagger(float duration = 1.8f)
        {
            if (IsDead) return;

            _isWindingUpAttack = false;
            _staggerTimer = duration;
            _flinchTimer = 0.45f;
            _attackCooldownTimer = duration + 0.6f;
            _flashTintColor = new Color(0.35f, 0.9f, 1.0f, 1f);
            _flashTimer = 0.3f;

            Transform playerTransform = GetPlayerTransform();
            if (playerTransform != null)
            {
                Vector3 away = transform.position - playerTransform.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.001f)
                {
                    MoveKnockback(away.normalized * 0.42f);
                }
            }

            ApplyFlashColor(true);
            SpawnHitSparkBurst(transform.position + Vector3.up * 1.25f + transform.forward * 0.4f, 26);

            if (enemyAnimator != null && HasParameter(enemyAnimator, HitTriggerId))
            {
                enemyAnimator.SetTrigger(HitTriggerId);
            }
        }

        private Transform GetPlayerTransform()
        {
            if (enemyDetection != null && enemyDetection.player != null)
                return enemyDetection.player;
            var found = GameObject.FindGameObjectWithTag("Player");
            return found != null ? found.transform : null;
        }

        private void MoveKnockback(Vector3 displacement)
        {
            if (_ai == null) { transform.position += displacement; return; }
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled && agent.isOnNavMesh &&
                UnityEngine.AI.NavMesh.SamplePosition(agent.nextPosition + displacement, out var hit, 0.5f, // from the NavMesh, not the body on the ground
                    new UnityEngine.AI.NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }))
                agent.Warp(hit.position);
        }

        private void Die()
        {
            IsDead = true;
            _isWindingUpAttack = false;
            _deathTime = Time.time;

            if (enemyDetection != null)
            {
                if (enemyDetection.detectionIndicator != null)
                    enemyDetection.detectionIndicator.SetActive(false);
                enemyDetection.enabled = false;
            }

            if (enemyCollider != null)
            {
                enemyCollider.enabled = false;
            }

            if (enemyAnimator != null)
            {
                if (HasParameter(enemyAnimator, IsDeadBoolId))
                    enemyAnimator.SetBool(IsDeadBoolId, true);
                if (HasParameter(enemyAnimator, DeathTriggerId))
                    enemyAnimator.SetTrigger(DeathTriggerId);
            }

            if (ragdollOnDeath)
                EnemyRagdoll.Activate(enemyAnimator, _flinchDirection * (_lastHitWasCrit ? 3.5f : 2.2f) + Vector3.up * 1.2f);

            if (dropPrefab != null)
                Instantiate(dropPrefab, transform.position + Vector3.up * 0.6f, Quaternion.identity);
        }

        private static bool HasParameter(Animator anim, int nameHash)
        {
            if (anim == null || anim.runtimeAnimatorController == null) return false;
            foreach (var p in anim.parameters)
            {
                if (p.nameHash == nameHash) return true;
            }
            return false;
        }

        private void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                if (_flashTimer <= 0f)
                {
                    ApplyFlashColor(false);
                }
            }

            if (_flinchTimer > 0f) _flinchTimer -= Time.deltaTime;
            if (_staggerTimer > 0f) _staggerTimer -= Time.deltaTime;
            if (_aggroTimer > 0f) _aggroTimer -= Time.deltaTime;
            if (_attackCooldownTimer > 0f) _attackCooldownTimer -= Time.deltaTime;

            if (!IsDead && enableCounterAttack)
            {
                UpdateCombatBehavior();
            }

            // A wind-up cut short (hit, parry, death, lost sight) discards the projectile still in hand.
            if (_heldProjectile != null && !_isWindingUpAttack)
            {
                Destroy(_heldProjectile.gameObject);
                _heldProjectile = null;
            }
        }

        private void UpdateCombatBehavior()
        {
            if (_staggerTimer > 0f || _flinchTimer > 0.15f)
            {
                _isWindingUpAttack = false;
                return;
            }

            bool playerDetected = (enemyDetection != null && enemyDetection.IsPlayerDetected) || (_ai == null && _aggroTimer > 0f);
            if (!playerDetected)
            {
                _isWindingUpAttack = false;
                _walkCycle = Mathf.MoveTowards(_walkCycle, 0f, Time.deltaTime * 4f);
                return;
            }

            Transform playerTransform = GetPlayerTransform();
            if (playerTransform == null) return;

            var pccTarget = playerTransform.GetComponent<PlayerCharacterController>();
            if (pccTarget != null && pccTarget.IsDead)
            {
                _isWindingUpAttack = false;
                return;
            }

            Vector3 toPlayer = playerTransform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;

            if (dist > 9.5f)
            {
                _isWindingUpAttack = false;
                return;
            }

            bool retreating = _ai is RangedZombieAI ranged && ranged.IsRetreating; // its AI steers it away; don't turn it back round
            if (dist > 0.05f && (_ai == null || (dist <= attackReach && !retreating)))
            {
                Quaternion targetRot = Quaternion.LookRotation(toPlayer.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 7f);
            }

            if (_isWindingUpAttack)
            {
                _attackWindupTimer -= Time.deltaTime;
                if (_attackWindupTimer <= 0f)
                {
                    _isWindingUpAttack = false;
                    _attackCooldownTimer = attackCooldown;

                    // Player closed in during the wind-up: no throw; Update discards the ball still in hand.
                    if (projectilePrefab != null)
                    {
                        if (_heldProjectile != null && dist >= minProjectileRange)
                        {
                            _heldProjectile.Launch(this, attackDamage, playerTransform.position + Vector3.up * 1.1f, projectileSpeed);
                            _heldProjectile = null;
                        }
                    }
                    else if (dist <= attackReach + 0.55f)
                    {
                        var pcc = playerTransform.GetComponent<PlayerCharacterController>();
                        if (pcc != null)
                        {
                            pcc.OnEnemyAttackStrike(this, attackDamage);
                        }
                    }
                }
                return;
            }

            if (dist > attackReach * 0.85f)
            {
                Vector3 moveStep = toPlayer.normalized * (chaseSpeed * Time.deltaTime);
                if (_ai == null) transform.position += moveStep;
                _walkCycle += Time.deltaTime * 7.5f;
            }
            else
            {
                _walkCycle = Mathf.MoveTowards(_walkCycle, 0f, Time.deltaTime * 5f);
                if (_attackCooldownTimer <= 0f && (projectilePrefab == null || (dist >= minProjectileRange && !retreating)))
                {
                    _isWindingUpAttack = true;
                    int attack = Random.Range(0, attackWindups.Length);
                    _attackWindupTimer = _attackWindupDuration = attackWindups.Length > 0 ? attackWindups[attack] : 0.48f;
                    if (_ai != null && enemyAnimator != null)
                    {
                        if (attackWindups.Length > 1 && HasParameter(enemyAnimator, AttackIndexId))
                            enemyAnimator.SetInteger(AttackIndexId, attack);
                        enemyAnimator.SetTrigger("Attack");
                    }
                    if (projectilePrefab != null)
                    {
                        // The slime ball rides in the throwing hand through the wind-up and leaves it on the release frame.
                        Transform hand = enemyAnimator != null && enemyAnimator.isHuman ? enemyAnimator.GetBoneTransform(HumanBodyBones.RightHand) : null;
                        Vector3 origin = hand != null ? hand.position : transform.position + Vector3.up * 1.4f;
                        _heldProjectile = Instantiate(projectilePrefab, origin, Quaternion.identity).GetComponent<EnemyProjectile>();
                        if (_heldProjectile != null) _heldProjectile.Hold(hand != null ? hand : transform);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (IsDead) return;

            // 1. Procedural upper-body stagger recoil
            if (_flinchTimer > 0f && _spineBone != null)
            {
                float t = _flinchTimer / 0.35f;
                float recoilAngle = Mathf.Sin(t * Mathf.PI) * 26f;
                _spineBone.localRotation *= Quaternion.Euler(-recoilAngle, recoilAngle * 0.35f, 0f);
            }
            else if (_staggerTimer > 0f && _spineBone != null)
            {
                float sway = Mathf.Sin(Time.time * 10f) * 12f;
                _spineBone.localRotation *= Quaternion.Euler(-14f, sway, 0f);
            }

            // 2. Procedural zombie walk stride when pursuing player
            if (_ai == null && _walkCycle > 0.01f && !_isWindingUpAttack && _staggerTimer <= 0f)
            {
                float legSwing = Mathf.Sin(_walkCycle) * 24f;
                if (_leftUpperLegBone != null)
                    _leftUpperLegBone.localRotation *= Quaternion.Euler(legSwing, 0f, 0f);
                if (_rightUpperLegBone != null)
                    _rightUpperLegBone.localRotation *= Quaternion.Euler(-legSwing, 0f, 0f);
            }

            // 3. Procedural enemy claw/arm strike windup & swing
            if (_ai == null && _isWindingUpAttack && _rightUpperArmBone != null)
            {
                float p = 1f - Mathf.Clamp01(_attackWindupTimer / _attackWindupDuration);
                float armPitch = p < 0.65f
                    ? Mathf.Lerp(0f, -75f, p / 0.65f)
                    : Mathf.Lerp(-75f, 55f, (p - 0.65f) / 0.35f);
                _rightUpperArmBone.localRotation *= Quaternion.Euler(armPitch, -18f, 0f);
                if (_rightLowerArmBone != null)
                    _rightLowerArmBone.localRotation *= Quaternion.Euler(-35f, 0f, 0f);
            }
        }

        private void ApplyFlashColor(bool flashActive)
        {
            if (_renderers == null || _propBlock == null) return;

            foreach (var r in _renderers)
            {
                if (r == null) continue;
                if (enemyDetection != null && enemyDetection.detectionIndicator != null &&
                    r.transform.IsChildOf(enemyDetection.detectionIndicator.transform))
                {
                    continue;
                }

                r.GetPropertyBlock(_propBlock);
                if (flashActive)
                {
                    _propBlock.SetColor(BaseColorId, _flashTintColor);
                    _propBlock.SetColor(ColorId, _flashTintColor);
                }
                else
                {
                    _propBlock.Clear();
                }
                r.SetPropertyBlock(_propBlock);
            }
        }

        public static void SpawnHitSparkBurst(Vector3 worldPos, int particleCount = 18)
        {
            GameObject burstObj = new GameObject("MeleeHitSparkBurst");
            burstObj.transform.position = worldPos;

            var ps = burstObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.35f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.32f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.gravityModifier = 1.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.85f, 0.3f, 1f),
                new Color(0.95f, 0.2f, 0.15f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)particleCount) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            var psRenderer = burstObj.GetComponent<ParticleSystemRenderer>();
            if (psRenderer != null)
            {
                Shader unlitShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                     ?? Shader.Find("Universal Render Pipeline/Unlit")
                                     ?? Shader.Find("Sprites/Default");
                if (unlitShader != null)
                {
                    psRenderer.material = new Material(unlitShader);
                }
            }

            ps.Play();
            Destroy(burstObj, 0.6f);
        }

        private void OnGUI()
        {
            if (isBoss) return;

            // Hide enemy bars when paused (Inventory, Pause Menu, Merchant Shop)
            if (Time.timeScale == 0f) return;

            bool isEngaged = !IsDead && (currentHealth < maxHealth || Time.timeScale > 0f && (Time.time - _lastDamagedTime < 6f || _isWindingUpAttack || _staggerTimer > 0f));
            bool showBar = isEngaged || (IsDead && Time.time - _deathTime < 2.4f);
            if (!showBar) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 worldHead = transform.position + Vector3.up * _barHeight;
            float dist = Vector3.Distance(cam.transform.position, worldHead);
            if (dist > 18f) return;

            Vector3 screenPos = cam.WorldToScreenPoint(worldHead);
            if (screenPos.z <= 0.05f) return;

            if (_barTex == null)
            {
                _barTex = new Texture2D(1, 1);
                _barTex.SetPixel(0, 0, Color.white);
                _barTex.Apply();
            }

            // Scale cleanly for 1080x1920 (and any other resolution)
            float uiScale = Mathf.Max(1f, Screen.height / 1080f);
            float barWidth = 220f * uiScale;
            float barHeight = 20f * uiScale;
            float labelHeight = 28f * uiScale;
            float pad = 5f * uiScale;

            float x = screenPos.x - barWidth * 0.5f;
            float y = (Screen.height - screenPos.y) - (36f * uiScale);

            string displayName = name.Replace("Enemy_", "").Replace("_", " ");
            GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.RoundToInt(16f * uiScale),
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                clipping = TextClipping.Overflow // Prevents left/right text clipping on long warning strings
            };

            string statusText;
            if (IsDead)
            {
                labelStyle.normal.textColor = new Color(1f, 0.45f, 0.35f);
                statusText = _lastHitWasCrit ? $"{displayName} [ASSASSINATED!]" : $"{displayName} [DEFEATED]";
            }
            else if (_staggerTimer > 0f)
            {
                labelStyle.normal.textColor = new Color(0.4f, 0.95f, 1f);
                statusText = $"{displayName} [PARRIED / STAGGERED!]";
            }
            else if (_isWindingUpAttack)
            {
                labelStyle.normal.textColor = new Color(1f, 0.85f, 0.2f);
                statusText = $"[!] {displayName} STRIKING! (RMB Block / Alt Dash)";
            }
            else
            {
                labelStyle.normal.textColor = Color.white;
                statusText = $"{displayName} ({currentHealth}/{maxHealth})";
            }

            // Measure actual rendered text width so the dark background plate always wraps both the text and bar
            float textWidth = labelStyle.CalcSize(new GUIContent(statusText)).x;
            float boxWidth = Mathf.Max(barWidth, textWidth + 16f * uiScale);
            float boxX = screenPos.x - boxWidth * 0.5f;

            // Dark backing plate behind both label and health bar
            GUI.color = new Color(0f, 0f, 0f, 0.78f);
            GUI.DrawTexture(new Rect(boxX - pad, y - labelHeight - pad, boxWidth + pad * 2f, barHeight + labelHeight + pad * 2f), _barTex);

            // Health bar background track (dark red/grey so empty portion is clearly visible)
            GUI.color = new Color(0.18f, 0.05f, 0.05f, 0.95f);
            GUI.DrawTexture(new Rect(x, y, barWidth, barHeight), _barTex);

            // Health fill bar
            float ratio = Mathf.Clamp01((float)currentHealth / Mathf.Max(1, maxHealth));
            GUI.color = IsDead
                ? new Color(0.45f, 0.1f, 0.1f, 0.9f)
                : (_staggerTimer > 0f ? new Color(0.25f, 0.75f, 0.95f, 0.95f) : new Color(0.85f, 0.18f, 0.18f, 0.95f));
            GUI.DrawTexture(new Rect(x, y, barWidth * ratio, barHeight), _barTex);

            // Status & name label
            GUI.color = Color.white;
            GUI.Label(new Rect(boxX, y - labelHeight, boxWidth, labelHeight), statusText, labelStyle);
        }
    }
}
