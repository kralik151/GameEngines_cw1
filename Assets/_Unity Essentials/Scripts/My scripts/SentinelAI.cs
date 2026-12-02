using UnityEngine;
using UnityEngine.AI;

namespace NightShift
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class SentinelAI : MonoBehaviour
    {
        // Each state answers "what should I do?". NavMeshAgent answers "how do I get there?".
        public enum State { Patrol, Investigate, Chase, Search, Return }

        [Header("References")]
        public PlayerController player; // Change to your player script if needed
        private WorkshopGameManager game;
        public Transform[] patrolPoints = new Transform[0];
        public LayerMask sightBlockers;

        [Header("Perception")]
        public bool perceptionEnabled = true;
        public float sightRange = 8.5f;
        [Range(0f, 360f)] public float fieldOfView = 100f;
        public float eyeHeight = 1.4f;
        public float senseInterval = 0.12f;
        public float sightMemory = 1.25f;
        public float catchDistance = 0.9f;

        [Header("Movement and timing")]
        public float patrolSpeed = 2.1f;
        public float investigationSpeed = 3f;
        public float chaseSpeed = 4f;
        public float repathInterval = 0.25f;
        public float patrolPause = 0.8f;
        public float searchDuration = 3.5f;
        public float searchTurnSpeed = 90f;
        public float investigationTimeout = 15f;

        [Header("Runtime observations (watch in Play mode)")]
        [SerializeField] private State currentState;
        [SerializeField] private bool playerVisible;
        [SerializeField] private Vector3 lastKnownPosition;
        public State CurrentState => currentState;
        public bool PlayerVisible => playerVisible;
        public Vector3 LastKnownPosition => lastKnownPosition;

        private NavMeshAgent agent;
        private int patrolIndex;
        private float nextSenseTime;
        private float nextRepathTime;
        private float lastSeenTime;
        private float stateStartedAt;
        private float pauseElapsed;
        private float failedPathSince = -1f;
        private Vector3 requestedGoal;
        private bool goalRequested;
        private bool configurationValid;
        private bool warnedOffMesh;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            game = WorkshopGameManager.Instance;
        }
        //private void OnEnable() => NoiseBus.Emitted += HearNoise;
        //private void OnDisable()
        //{
        //    NoiseBus.Emitted -= HearNoise; // Do not leave a destroyed/disabled listener subscribed.
        //    //if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        //}


        private void Start()
        {
            configurationValid = player != null && game != null && patrolPoints.Length > 0;
            foreach (Transform point in patrolPoints) configurationValid &= point != null;
            if (!configurationValid)
            {
                Debug.LogError("SentinelAI: assign Player, Game, and every Patrol Points element.", this);
                enabled = false;
                return;
            }
            EnterState(State.Patrol);
        }

        private void Update()
        {
            if (!configurationValid) return;
            // Calling movement APIs on an unbound agent produces errors. Fix the bake/agent type first.
            if (!agent.enabled || !agent.isOnNavMesh)
            {
                if (!warnedOffMesh)
                {
                    Debug.LogWarning("Sentinel is not on its NavMesh. Bake the matching Humanoid surface and put its feet on blue floor.", this);
                    warnedOffMesh = true;
                }
                return;
            }
            if (game == null || game.State != WorkshopRunState.Playing)
            {
                agent.isStopped = true;
                return;
            }

            // Sensing and repathing have independent clocks. Neither needs to run every rendered frame.
            if (Time.time >= nextSenseTime)
            {
                nextSenseTime = Time.time + Mathf.Max(0.02f, senseInterval);
                playerVisible = perceptionEnabled && CanSeePlayer();
                if (playerVisible)
                {
                    lastKnownPosition = player.transform.position;
                    lastSeenTime = Time.time;
                    if (currentState != State.Chase) EnterState(State.Chase);
                }
            }

            // A fresh line-of-sight test prevents capture through a wall between sensor ticks.
            if (perceptionEnabled && HorizontalDistance(transform.position, player.transform.position) <= catchDistance
                && CanSeePlayer())
            {
                game.CatchPlayer();
                agent.isStopped = true;
                return;
            }

            switch (currentState)
            {
                case State.Patrol:
                    if (MoveTowards(patrolPoints[patrolIndex].position))
                    {
                        pauseElapsed += Time.deltaTime;
                        if (pauseElapsed >= patrolPause)
                        {
                            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                            ClearGoal();
                            pauseElapsed = 0f;
                        }
                    }
                    else if (PathHasFailed())
                    {
                        // One bad marker should not freeze every later patrol point.
                        Debug.LogWarning("Unreachable patrol point; skipping it. Check blue mesh and marker height.", this);
                        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                        ClearGoal();
                    }
                    break;

                case State.Chase:
                    MoveTowards(lastKnownPosition);
                    // Once contact is lost, travel to the remembered position, not the invisible player.
                    if (!playerVisible && Time.time - lastSeenTime >= sightMemory)
                        EnterState(State.Investigate);
                    else if (PathHasFailed()) EnterState(State.Search);
                    break;

                case State.Investigate:
                    if (MoveTowards(lastKnownPosition) || PathHasFailed()
                        || Time.time - stateStartedAt >= investigationTimeout)
                        EnterState(State.Search);
                    break;

                case State.Search:
                    // Agent movement is stopped, so rotating the transform here has one owner.
                    transform.Rotate(Vector3.up, searchTurnSpeed * Time.deltaTime, Space.World);
                    if (Time.time - stateStartedAt >= searchDuration) EnterState(State.Return);
                    break;

                case State.Return:
                    if (MoveTowards(patrolPoints[patrolIndex].position)) EnterState(State.Patrol);
                    else if (PathHasFailed())
                    {
                        patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                        ClearGoal();
                    }
                    break;
            }
        }

        private void EnterState(State next)
        {
            currentState = next;
            stateStartedAt = Time.time;
            pauseElapsed = 0f;
            ClearGoal();
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.ResetPath();
                agent.isStopped = next == State.Search;
            }
            agent.speed = next == State.Chase ? chaseSpeed
                        : next == State.Investigate ? investigationSpeed : patrolSpeed;
            if (next == State.Return) patrolIndex = FindNearestPatrolPoint();
        }

        private void ClearGoal()
        {
            goalRequested = false;
            nextRepathTime = 0f;
            failedPathSince = -1f;
        }

        // Returns true only when a complete path has actually arrived near its requested endpoint.
        private bool MoveTowards(Vector3 target)
        {
            if (!agent.enabled || !agent.isOnNavMesh) return false;
            agent.isStopped = false;
            bool targetChanged = !goalRequested || HorizontalDistance(target, requestedGoal) > 0.25f;
            if (!targetChanged && HasArrived()) return true;
            bool needsPath = targetChanged || agent.isPathStale
                || (!agent.hasPath && !agent.pathPending && HorizontalDistance(transform.position, target) > 0.8f);
            if (needsPath && Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + Mathf.Max(0.05f, repathInterval);
                // The filter samples the same agent type and allowed areas as this agent.
                NavMeshQueryFilter filter = new NavMeshQueryFilter
                {
                    agentTypeID = agent.agentTypeID,
                    areaMask = agent.areaMask
                };
                if (!NavMesh.SamplePosition(target, out NavMeshHit hit, 1.25f, filter)
                    || Mathf.Abs(hit.position.y - target.y) > 1f)
                {
                    if (failedPathSince < 0f) failedPathSince = Time.time;
                    return false;
                }
                requestedGoal = hit.position;
                goalRequested = agent.SetDestination(hit.position);
                // A successful request only starts calculation; pathPending/status decide the outcome.
                if (!goalRequested && failedPathSince < 0f) failedPathSince = Time.time;
            }
            return HasArrived();
        }

        private bool HasArrived()
        {
            if (!goalRequested || agent.pathPending || agent.pathStatus != NavMeshPathStatus.PathComplete)
                return false;
            float remaining = agent.remainingDistance;
            return !float.IsInfinity(remaining) && !float.IsNaN(remaining)
                && remaining <= agent.stoppingDistance + 0.15f
                && HorizontalDistance(transform.position, requestedGoal) <= agent.stoppingDistance + 0.6f;
        }

        private bool PathHasFailed()
        {
            if (goalRequested && !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete)
            {
                if (failedPathSince < 0f) failedPathSince = Time.time;
            }
            else if (goalRequested && !agent.pathPending) failedPathSince = -1f;
            // A brief delay tolerates asynchronous recalculation/carving updates.
            return failedPathSince >= 0f && Time.time - failedPathSince > 0.75f;
        }

        public bool CanSeePlayer()
        {
            if (player == null) return false;
            Vector3 difference = player.transform.position - transform.position;
            difference.y = 0f;
            if (difference.sqrMagnitude > sightRange * sightRange) return false;
            if (difference.sqrMagnitude > 0.0001f
                && Vector3.Angle(transform.forward, difference) > fieldOfView * 0.5f) return false;
            Vector3 eyes = transform.position + Vector3.up * eyeHeight;
            Vector3 target = player.transform.position + Vector3.up;
            // Only solid World and Doors layers block this ray; exclude Actors and trigger volumes.
            return !Physics.Linecast(eyes, target, sightBlockers, QueryTriggerInteraction.Ignore);
        }

        private void HearNoise(Vector3 position, float radius)
        {
            if (!configurationValid || !perceptionEnabled || game == null || game.State != WorkshopRunState.Playing) return;
            // Vision has priority. A noise must not pull a guard off a visible target.
            if (currentState == State.Chase || CanSeePlayer()) return;
            if (HorizontalDistance(transform.position, position) > radius) return;
            lastKnownPosition = position;
            EnterState(State.Investigate);
        }

        private int FindNearestPatrolPoint()
        {
            int nearest = 0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < patrolPoints.Length; i++)
            {
                float distance = (patrolPoints[i].position - transform.position).sqrMagnitude;
                if (distance < best) { best = distance; nearest = i; }
            }
            return nearest;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            a.y = b.y;
            return Vector3.Distance(a, b);
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 eyes = transform.position + Vector3.up * eyeHeight;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(eyes, sightRange);
            Vector3 left = Quaternion.AngleAxis(-fieldOfView * 0.5f, Vector3.up) * transform.forward;
            Vector3 right = Quaternion.AngleAxis(fieldOfView * 0.5f, Vector3.up) * transform.forward;
            Gizmos.DrawLine(eyes, eyes + left * sightRange);
            Gizmos.DrawLine(eyes, eyes + right * sightRange);
            if (!Application.isPlaying) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(lastKnownPosition + Vector3.up * 0.25f, 0.4f);
            if (agent == null || !agent.enabled || !agent.isOnNavMesh || !agent.hasPath) return;
            Vector3[] corners = agent.path.corners; // Debug-only allocation while selected.
            for (int i = 1; i < corners.Length; i++)
                Gizmos.DrawLine(corners[i - 1] + Vector3.up * 0.1f, corners[i] + Vector3.up * 0.1f);
        }
    }
}
