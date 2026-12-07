using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace StealthGame
{
    /// <summary>
    /// What every zombie shares outside a fight: roams near home, takes a beat to notice the player (or plays a
    /// notice animation such as the Brute's roar), and when sight is lost jogs to where the player was heading and
    /// looks around before giving up. Being hit turns it on the attacker. The fight itself ("Chasing") is each
    /// zombie type's own: ZombieAI closes to claw range, RangedZombieAI keeps throwing distance.
    /// Root motion drives all movement, so starts, stops and the momentum carried into attacks follow the
    /// animation; the head tracks whatever has its attention through look-at IK.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(EnemyDetection), typeof(EnemyCombatTarget))]
    public abstract class ZombieBrain : MonoBehaviour
    {
        [Tooltip("Optional center; otherwise the spawn position is used.")]
        public Transform roamCenter;
        [Min(0.5f)] public float roamRadius = 4f;
        [HideInInspector] public float roamSpeed = 0.85f;
        [HideInInspector] public float runSpeed = 3.2f;
        [Tooltip("Average pause between roaming destinations; each pause is half to one and a half times this.")]
        [Min(0f)] public float idlePause = 2f;
        [Tooltip("Seconds spent looking around where the player was last seen before giving up.")]
        [Min(0f)] public float lostSightWait = 3f;
        [Tooltip("Random pause to register the player before charging, in seconds (min, max).")]
        public Vector2 reactionTime = new Vector2(0.35f, 0.7f);
        [Header("Notice animation (optional)")]
        [Tooltip("Animator state played on first spotting the player more than 4 m away, e.g. the Brute's roar.")]
        public string noticeState = "";
        [Tooltip("Seconds into the notice clip to start from.")]
        public float noticeOffset;
        public float noticeDuration = 2f;
        public bool IsAlerted { get; private set; }
        public string State { get; private set; } = "Roaming";
        /// <summary>Where the head looks and how strongly (0..1); applied in ZombieRootMotion's IK pass.</summary>
        public Vector3 LookPosition { get; private set; }
        public float LookWeight { get; private set; }

        protected NavMeshAgent agent;
        protected EnemyDetection detection;
        protected EnemyCombatTarget combat;
        protected float nextPath;
        Animator animator;
        Vector3 home, lastSeen, lastSeenVelocity, lookTarget;
        float waitUntil, noticeUntil, searchUntil, nextGlance, nextNoticeAnimation, lookTargetWeight;
        bool wasVisible, searchArrived;
        static readonly int MoveX = Animator.StringToHash("MoveX");
        static readonly int MoveZ = Animator.StringToHash("MoveZ");

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            detection = GetComponent<EnemyDetection>();
            combat = GetComponent<EnemyCombatTarget>();
            animator = GetComponentInChildren<Animator>();
            home = transform.position;
            agent.updatePosition = false;
            var body = GetComponent<CapsuleCollider>();
            bodyRadius = body != null ? body.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) : agent.radius;
            LookPosition = lookTarget = transform.position + transform.forward * 3f + Vector3.up * 1.6f;
        }

        void OnEnable()
        {
            waitUntil = Time.time + Pause();
            if (!Active.Contains(this)) Active.Add(this);
        }

        void Update()
        {
            if (combat.IsDead)
            {
                if (State != "Dead" && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
                State = "Dead";
                agent.enabled = false;
                LookWeight = 0f;
                return;
            }
            if (!agent.isOnNavMesh) return;
            // Knockback and the boss's leap move the body directly: carry the agent along sideways, but keep it at its own
            // NavMesh height. The body stands on the real ground a little above or below the NavMesh, and pinning the agent
            // there can unhook it from the NavMesh altogether (the boss froze mid-roar that way).
            var body = transform.position;
            var on = agent.nextPosition;
            if ((body.x - on.x) * (body.x - on.x) + (body.z - on.z) * (body.z - on.z) > 0.0001f)
                agent.nextPosition = new Vector3(body.x, on.y, body.z);
            var player = detection.player;
            bool visible = detection.IsPlayerDetected && player != null;
            bool busy = combat.IsStaggered || combat.IsWindingUpAttack || combat.IsFlinching;
            if (visible)
            {
                if (wasVisible && Time.deltaTime > 0f)
                    lastSeenVelocity = Vector3.Lerp(lastSeenVelocity, (player.position - lastSeen) / Time.deltaTime, 0.25f);
                lastSeen = player.position;
                if (!IsAlerted) Notice();
                else if (State != "Noticing" || Time.time >= noticeUntil) State = "Chasing";
            }
            // Head for where the player was going, not just where they vanished.
            else if (IsAlerted && State != "Searching" && !StillTracking) StartSearch(lastSeen + Vector3.ClampMagnitude(lastSeenVelocity, 3f));
            wasVisible = visible;

            agent.isStopped = busy || State == "Noticing" || (State == "Searching" && searchArrived);
            switch (State)
            {
                case "Noticing":
                    TurnTowards(lastSeen, 4f); // the head snaps round first, the body follows
                    Look(lastSeen + Vector3.up * 1.5f, 1f);
                    break;
                case "Chasing":
                    Engage(player, busy);
                    break;
                case "Searching":
                    agent.speed = Mathf.Lerp(roamSpeed, runSpeed, 0.45f); // a wary jog
                    agent.stoppingDistance = 0.4f;
                    if (!searchArrived && !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + 0.2f))
                    {
                        searchArrived = true;
                        searchUntil = Time.time + lostSightWait;
                    }
                    if (Time.time >= searchUntil) StandDown();
                    if (searchArrived) LookAround(1f);
                    else Look(lastSeen + Vector3.up * 1.5f, 0.8f);
                    break;
                default:
                    Roam(busy);
                    break;
            }

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                var velocity = agent.velocity;
                // Ease off into sharp turns so bodies arc round corners instead of pivoting at full stride.
                if (velocity.sqrMagnitude > 0.01f)
                    velocity *= Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(Vector3.Dot(transform.forward, velocity.normalized)));
                var local = transform.InverseTransformDirection(velocity);
                animator.SetFloat(MoveX, local.x, 0.2f, Time.deltaTime);
                animator.SetFloat(MoveZ, local.z, 0.2f, Time.deltaTime);
            }
            LookPosition = Vector3.Lerp(LookPosition, lookTarget, 1f - Mathf.Exp(-5f * Time.deltaTime));
            LookWeight = Mathf.MoveTowards(LookWeight, lookTargetWeight, 1.5f * Time.deltaTime);
        }

        /// <summary>Called by EnemyCombatTarget when hit: turn on the attacker even if it was never seen.</summary>
        public void OnDamaged(Vector3 attacker)
        {
            if (combat.IsDead) return;
            lastSeen = attacker;
            lastSeenVelocity = Vector3.zero;
            IsAlerted = true;
            nextNoticeAnimation = Time.time + 20f; // no roaring mid-fight
            if (!detection.IsPlayerDetected && !StillTracking) StartSearch(attacker);
        }

        /// <summary>The fight, run every frame while "Chasing": move, face and look as this zombie type fights.</summary>
        protected abstract void Engage(Transform player, bool busy);

        /// <summary>True while the zombie keeps track of an unseen player instead of going to search for them.</summary>
        protected virtual bool StillTracking => false;

        /// <summary>Drop the alert and go back to roaming.</summary>
        protected void StandDown()
        {
            IsAlerted = false;
            State = "Roaming";
            agent.ResetPath();
            waitUntil = Time.time + Pause();
        }

        void Notice()
        {
            IsAlerted = true;
            State = "Noticing";
            agent.ResetPath();
            bool far = (lastSeen - transform.position).sqrMagnitude > 16f;
            if (far && !string.IsNullOrEmpty(noticeState) && Time.time >= nextNoticeAnimation && animator != null)
            {
                animator.CrossFadeInFixedTime(noticeState, 0.3f, 0, noticeOffset);
                noticeUntil = Time.time + noticeDuration;
                nextNoticeAnimation = Time.time + 20f;
            }
            else noticeUntil = Time.time + Random.Range(reactionTime.x, reactionTime.y);
        }

        void StartSearch(Vector3 target)
        {
            State = "Searching";
            searchArrived = false;
            searchUntil = Time.time + 10f; // give up if the trip itself drags on
            if (!NavMesh.SamplePosition(target, out var hit, 2f, NavFilter) || !agent.SetDestination(hit.position))
            {
                searchArrived = true;
                searchUntil = Time.time + lostSightWait;
            }
        }

        void Roam(bool busy)
        {
            if (agent.hasPath && !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.15f)
            {
                agent.ResetPath();
                waitUntil = Time.time + Pause();
            }
            if (!busy && Time.time >= waitUntil && !agent.pathPending && !agent.hasPath)
            {
                agent.speed = roamSpeed;
                agent.stoppingDistance = 0.15f;
                var center = roamCenter != null ? roamCenter.position : home;
                for (int i = 0; i < 8; i++)
                {
                    var offset = Random.insideUnitCircle * roamRadius;
                    if (!NavMesh.SamplePosition(center + new Vector3(offset.x, 0f, offset.y), out var hit, 1f, NavFilter)) continue;
                    if (Vector3.Distance(hit.position, center) > roamRadius) continue;
                    var path = new NavMeshPath();
                    if (!agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    agent.SetPath(path);
                    break;
                }
                waitUntil = Time.time + Pause();
            }
            if (agent.hasPath) Look(agent.steeringTarget + Vector3.up * 1.5f, 0.35f);
            else LookAround(0.7f);
        }

        float Pause() => idlePause * Random.Range(0.5f, 1.5f);

        protected void Look(Vector3 target, float weight)
        {
            lookTarget = target;
            lookTargetWeight = weight;
        }

        void LookAround(float weight)
        {
            if (Time.time >= nextGlance)
            {
                var direction = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * transform.forward;
                lookTarget = transform.position + direction * 4f + Vector3.up * Random.Range(1.1f, 1.8f);
                nextGlance = Time.time + Random.Range(1f, 2.2f);
            }
            lookTargetWeight = weight;
        }

        protected void TurnTowards(Vector3 point, float rate)
        {
            var to = point - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-rate * Time.deltaTime));
        }

        void OnDisable()
        {
            Active.Remove(this);
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.ResetPath();
        }

        /// <summary>NavMesh queries on this zombie's own agent type: the boss walks a wider NavMesh than everyone else.</summary>
        protected NavMeshQueryFilter NavFilter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        float stepReach = -1f;
        float StepReach => stepReach >= 0f ? stepReach : stepReach = NavMesh.GetSettingsByID(agent.agentTypeID).agentClimb + 0.1f;

        public virtual void ApplyRootMotion(Vector3 displacement)
        {
            // Animation owns movement, including momentum carried into stops and attacks; only death and hit reactions freeze it.
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || combat.IsDead || combat.IsStaggered || combat.IsFlinching) return;
            displacement.y = 0f;
            // Step from where the agent stands on the NavMesh, not from the transform: a zombie placed a little above or
            // below uneven ground (the graveyards' mud and slabs) would otherwise never find ground within reach and freeze.
            var from = agent.nextPosition;
            var destination = from + displacement + Separation(from);
            // Animation supplies distance; navigation only constrains it to walkable ground.
            if (NavMesh.Raycast(from, destination, out var edge, NavFilter)) destination = edge.position;
            // Reach as far up or down as the NavMesh lets an agent step, so kerbs and slab edges don't stop it dead.
            if (NavMesh.SamplePosition(destination, out var ground, StepReach, NavFilter))
            {
                agent.nextPosition = ground.position;
                transform.position = OnGround(ground.position);
            }
        }

        static readonly List<ZombieBrain> Active = new List<ZombieBrain>();
        static readonly RaycastHit[] GroundHits = new RaycastHit[8];
        float bodyRadius;

        /// <summary>
        /// Bodies don't pass through each other: when another enemy stands inside this one's footprint, step out of it.
        /// The lighter body gives way more, so zombies make room for the boss rather than shoving it.
        /// </summary>
        Vector3 Separation(Vector3 at)
        {
            var push = Vector3.zero;
            float mass = bodyRadius * bodyRadius;
            foreach (var other in Active)
            {
                if (other == null || other == this || other.combat == null || other.combat.IsDead) continue;
                var away = at - other.transform.position;
                if (Mathf.Abs(away.y) > 1.5f) continue; // on another floor
                away.y = 0f;
                float reach = bodyRadius + other.bodyRadius, distance = away.magnitude;
                if (distance >= reach) continue;
                away = distance > 0.001f ? away / distance : transform.right; // stacked exactly: step aside
                float otherMass = other.bodyRadius * other.bodyRadius;
                push += away * ((reach - distance) * otherMass / (mass + otherMass));
            }
            return Vector3.ClampMagnitude(push, 4f * Time.deltaTime);
        }

        /// <summary>
        /// The NavMesh only approximates bumpy ground (mud, slabs, rubble, floor tiles) and floats up to half a metre over it
        /// in places; stand the body on the colliders the player walks on instead, within a step of the NavMesh so a branch or
        /// rail never lifts it, easing between heights so kerbs don't pop.
        /// </summary>
        Vector3 OnGround(Vector3 nav)
        {
            float target = nav.y, best = float.MinValue, probe = GroundProbe.x, step = GroundProbe.y;
            int hits = Physics.SphereCastNonAlloc(nav + Vector3.up * (step + probe + 0.1f), probe, Vector3.down,
                GroundHits, step + probe + 0.9f, GroundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var hit = GroundHits[i];
                // Already inside it at the start (a table over the head), or a body (zombies) or loose prop: not ground.
                if (hit.distance <= 0f || hit.collider.attachedRigidbody != null) continue;
                if (hit.point.y > nav.y + step || hit.point.y < nav.y - 0.8f) continue;
                best = Mathf.Max(best, hit.point.y);
            }
            if (best > float.MinValue) target = best;
            float y = transform.position.y;
            y = Mathf.Abs(y - target) > 1f ? target : Mathf.Lerp(y, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
            return new Vector3(nav.x, y, nav.z);
        }

        /// <summary>
        /// How the body finds the ground under it: x is the radius of its footprint (a narrow probe keeps a zombie's feet on
        /// the ground right under it rather than on the lip of a slab beside it), y the highest step it stands up onto.
        /// </summary>
        protected virtual Vector2 GroundProbe => new Vector2(0.05f, 0.45f);

        static int groundMask;
        static int GroundMask => groundMask != 0 ? groundMask : groundMask = ~LayerMask.GetMask("UI", "NPC", "Merchant", "Ignore Raycast");

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(roamCenter != null ? roamCenter.position : Application.isPlaying ? home : transform.position, roamRadius);
            if (IsAlerted) { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(lastSeen, 0.3f); }
        }
    }
}
