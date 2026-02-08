using UnityEngine;
using UnityEngine.AI;
using System.Collections;
using System.Collections.Generic;

public class NPCAI : MonoBehaviour
{
    public enum PatrolMode { Loop, PingPong }
    public enum AIState { Patrol, Chase, Search }

    public AIState currentState = AIState.Patrol;

    public float detectionRadius = 10f;
    public float fieldOfViewAngle = 45f;
    public LayerMask detectionMask = -1;
    public float detectionThreshold = 0.5f;
    
    public float chaseSpeed = 5.5f;
    public float patrolSpeed = 3.5f;
    public float chaseRefreshInterval = 0.2f;
    public float loseSightDuration = 1f;
    public float maxChaseDistance = 20f;
    public float attackRange = 1.5f;

    public List<Transform> patrolPoints;
    public PatrolMode patrolMode = PatrolMode.Loop;
    public bool randomizeNextPoint = false;
    public bool waitAtWaypoints = true;
    public float minWaitTime = 1f;
    public float maxWaitTime = 3f;
    public float turnSpeed = 5f;

    private int currentPatrolIndex = -1;
    private bool isWaiting = false;
    private bool movingForward = true;
    private Transform player;
    private bool playerInSight = false;
    private float detectionTimer = 0f;
    private float loseSightTimer = 0f;
    private float lastChaseUpdateTime = 0f;
    private NavMeshAgent agent;
    private float stuckTimer = 0f;
    private const float stuckThreshold = 2.0f;
    private Vector3 lastPosition;
    private float positionStuckTimer = 0f;
    private const float positionStuckThreshold = 1.0f;

    private GUIStyle guiStyle;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.speed = patrolSpeed;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) player = playerObj.transform;

        lastPosition = transform.position;

        guiStyle = new GUIStyle();
        guiStyle.fontSize = 20;
        guiStyle.normal.textColor = Color.white;

        StartCoroutine(DelayedStart());
    }

    void OnGUI()
    {
        if (guiStyle == null)
        {
            guiStyle = new GUIStyle();
            guiStyle.fontSize = 20;
            guiStyle.normal.textColor = Color.white;
            guiStyle.alignment = TextAnchor.MiddleLeft;
        }

        string statusText = $"AI State: {currentState}\n";
        
        float suspicionPercent = (detectionTimer / detectionThreshold) * 100f;
        suspicionPercent = Mathf.Clamp(suspicionPercent, 0f, 100f);
        
        if (currentState == AIState.Chase)
        {
            statusText += "CHASING PLAYER! (100%)";
        }
        else
        {
            statusText += $"Suspicion: {suspicionPercent:F0}%";
        }

        GUI.color = new Color(0, 0, 0, 0.5f);
        GUI.DrawTexture(new Rect(10, 10, 250, 70), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(20, 15, 230, 60), statusText, guiStyle);
    }

    IEnumerator DelayedStart()
    {
        yield return new WaitForEndOfFrame();
        
        yield return new WaitForSeconds(0.1f);

        if (agent != null && agent.isOnNavMesh && patrolPoints != null && patrolPoints.Count > 0)
        {
            MoveToNextPatrolPoint();
        }
    }

    void Update()
    {
        if (agent == null) return;
        if (!agent.isOnNavMesh) return;

        UpdateDetection();
        CheckPathStatus();

        switch (currentState)
        {
            case AIState.Patrol:
                HandlePatrolState();
                break;
            case AIState.Chase:
                HandleChaseState();
                break;
            case AIState.Search:
                HandleSearchState();
                break;
        }
    }

    void UpdateDetection()
    {
        if (player == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
            return;
        }

        playerInSight = false;
        float distance = Vector3.Distance(transform.position, player.position);

        if (distance <= detectionRadius)
        {
            Vector3 directionToPlayer = (player.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, directionToPlayer);

            if (angle <= fieldOfViewAngle * 0.5f)
            {
                Vector3 rayStart = transform.position + Vector3.up * 0.5f; 
                Vector3 targetPoint = player.position + Vector3.up * 0.5f;
                Vector3 rayDirection = targetPoint - rayStart;

                int layerMask = detectionMask;
                layerMask &= ~(1 << 2); 

                if (Physics.Raycast(rayStart, rayDirection.normalized, out RaycastHit hit, detectionRadius, layerMask, QueryTriggerInteraction.Ignore))
                {
                    Debug.DrawRay(rayStart, rayDirection.normalized * hit.distance, Color.red);

                    if (hit.transform == player || hit.transform.IsChildOf(player) || hit.transform.CompareTag("Player"))
                    {
                        if (!playerInSight) Debug.Log("[NPC] Player spotted!");
                        playerInSight = true;
                    }
                    else
                    {
                        // Debug.Log($"[NPC] LOS blocked by: {hit.transform.name}");
                    }
                }
                else
                {
                    Debug.DrawRay(rayStart, rayDirection.normalized * detectionRadius, Color.yellow);
                }
            }
        }
        else
        {
             // Debug.Log($"[NPC] Player too far: {distance}");
        }

        if (playerInSight)
        {
            detectionTimer += Time.deltaTime;
            loseSightTimer = 0f;
        }
        else
        {
            if (detectionTimer > 0)
            {
                detectionTimer -= Time.deltaTime * 5f;
                if (detectionTimer < 0) detectionTimer = 0;
            }
            
            if (currentState == AIState.Chase)
            {
                loseSightTimer += Time.deltaTime;
            }
        }
    }

    void CheckPathStatus()
    {
        if (agent.pathPending) return;

        bool isBlocked = agent.pathStatus == NavMeshPathStatus.PathPartial || agent.pathStatus == NavMeshPathStatus.PathInvalid;

        if (isBlocked)
        {
            stuckTimer += Time.deltaTime;
            if (stuckTimer >= stuckThreshold)
            {
                HandleStuck();
                stuckTimer = 0;
            }
        }
        else
        {
            stuckTimer = 0;
        }

        if (!agent.isStopped && agent.velocity.sqrMagnitude < 0.01f && agent.remainingDistance > agent.stoppingDistance)
        {
            positionStuckTimer += Time.deltaTime;
            if (positionStuckTimer >= positionStuckThreshold)
            {
                HandleStuck();
                positionStuckTimer = 0;
            }
        }
        else
        {
            positionStuckTimer = 0;
        }

        lastPosition = transform.position;
    }

    void HandleStuck()
    {
        if (currentState == AIState.Chase)
        {
            EnterSearchState();
        }
        else if (currentState == AIState.Search)
        {
            EnterPatrolState();
        }
        else
        {
            MoveToNextPatrolPoint();
        }
    }

    void HandlePatrolState()
    {
        if (playerInSight && detectionTimer >= detectionThreshold)
        {
            EnterChaseState();
            return;
        }

        if (agent.isStopped && !isWaiting) agent.isStopped = false;

        Patrol();
        RotateTowardsTarget();
    }

    void RotateTowardsTarget()
    {
        if (agent.velocity.sqrMagnitude > 0.1f) return;

        Vector3 lookPos = Vector3.zero;
        if (currentState == AIState.Patrol && currentPatrolIndex >= 0 && currentPatrolIndex < patrolPoints.Count)
        {
            lookPos = patrolPoints[currentPatrolIndex].position;
        }
        else if ((currentState == AIState.Chase || currentState == AIState.Search) && player != null)
        {
            if (currentState == AIState.Chase && Vector3.Distance(transform.position, player.position) <= attackRange)
            {
                lookPos = player.position;
            }
            else
            {
                lookPos = agent.destination;
            }
        }

        if (lookPos != Vector3.zero)
        {
            Vector3 direction = (lookPos - transform.position);
            direction.y = 0;
            if (direction.sqrMagnitude > 0.1f)
            {
                Quaternion lookRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, Time.deltaTime * turnSpeed);
            }
        }
    }

    void HandleChaseState()
    {
        if (player == null) return;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        if (distanceToPlayer <= attackRange)
        {
            agent.isStopped = true;
            RotateTowardsTarget();
            return;
        }

        if (agent.isStopped) agent.isStopped = false;

        if (loseSightTimer >= loseSightDuration)
        {
            EnterSearchState();
            return;
        }

        if (distanceToPlayer > maxChaseDistance)
        {
            EnterSearchState();
            return;
        }

        if (Time.time - lastChaseUpdateTime >= chaseRefreshInterval)
        {
            if (agent.isOnNavMesh)
            {
                agent.SetDestination(player.position);
                lastChaseUpdateTime = Time.time;
            }
        }

        RotateTowardsTarget();
    }

    void HandleSearchState()
    {
        if (player == null)
        {
            EnterPatrolState();
            return;
        }

        if (playerInSight && detectionTimer >= detectionThreshold)
        {
            EnterChaseState();
            return;
        }

        if (agent.isStopped) agent.isStopped = false;

        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.5f)
        {
            EnterPatrolState();
        }

        RotateTowardsTarget();
    }

    void EnterChaseState()
    {
        Debug.Log("[NPC] Entering Chase State");
        currentState = AIState.Chase;
        agent.isStopped = false;
        agent.speed = chaseSpeed;
        if (isWaiting)
        {
            StopAllCoroutines();
            isWaiting = false;
        }
    }

    void EnterSearchState()
    {
        Debug.Log("[NPC] Entering Search State");
        currentState = AIState.Search;
        agent.isStopped = false;
        agent.speed = patrolSpeed;
        if (player != null)
        {
            agent.SetDestination(player.position);
        }
    }

    void EnterPatrolState()
    {
        Debug.Log("[NPC] Entering Patrol State");
        currentState = AIState.Patrol;
        agent.isStopped = false;
        agent.speed = patrolSpeed;
        detectionTimer = 0f;
        loseSightTimer = 0f;
        MoveToNextPatrolPoint();
    }


    void Patrol()
    {
        if (patrolPoints == null || patrolPoints.Count == 0 || isWaiting) return;

        bool arrived = !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.1f;

        if (arrived)
        {
            if (waitAtWaypoints)
            {
                StartCoroutine(WaitAtWaypoint());
            }
            else
            {
                MoveToNextPatrolPoint();
            }
        }
    }

    IEnumerator WaitAtWaypoint()
    {
        isWaiting = true;
        float waitTime = Random.Range(minWaitTime, maxWaitTime);
        yield return new WaitForSeconds(waitTime);
        isWaiting = false;
        MoveToNextPatrolPoint();
    }

    void MoveToNextPatrolPoint()
    {
        if (patrolPoints == null || patrolPoints.Count == 0 || agent == null || !agent.isOnNavMesh) return;

        if (randomizeNextPoint)
        {
            currentPatrolIndex = Random.Range(0, patrolPoints.Count);
        }
        else
        {
            if (patrolMode == PatrolMode.Loop)
            {
                currentPatrolIndex = (currentPatrolIndex + 1) % patrolPoints.Count;
            }
            else if (patrolMode == PatrolMode.PingPong)
            {
                if (movingForward)
                {
                    currentPatrolIndex++;
                    if (currentPatrolIndex >= patrolPoints.Count)
                    {
                        currentPatrolIndex = Mathf.Max(0, patrolPoints.Count - 2);
                        movingForward = false;
                    }
                }
                else
                {
                    currentPatrolIndex--;
                    if (currentPatrolIndex < 0)
                    {
                        currentPatrolIndex = Mathf.Min(patrolPoints.Count - 1, 1);
                        movingForward = true;
                    }
                }
            }
        }

        agent.SetDestination(patrolPoints[currentPatrolIndex].position);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);

        Vector3 leftBoundary = Quaternion.Euler(0, -fieldOfViewAngle * 0.5f, 0) * transform.forward;
        Vector3 rightBoundary = Quaternion.Euler(0, fieldOfViewAngle * 0.5f, 0) * transform.forward;
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, transform.position + Vector3.up * 0.5f + leftBoundary * detectionRadius);
        Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, transform.position + Vector3.up * 0.5f + rightBoundary * detectionRadius);

        if (player != null)
        {
            Gizmos.color = playerInSight ? Color.red : Color.green;
            Gizmos.DrawLine(transform.position + Vector3.up * 0.5f, player.position + Vector3.up * 0.5f);
            
            Vector3 indicatorPos = transform.position + Vector3.up * 2.5f;
            Color statusColor = Color.green;
            if (currentState == AIState.Chase) statusColor = Color.red;
            else if (detectionTimer > 0) statusColor = new Color(1f, 0.5f, 0f);
            
            Gizmos.color = statusColor;
            Gizmos.DrawSphere(indicatorPos, 0.2f);
        }

        if (agent != null && agent.hasPath)
        {
            Gizmos.color = Color.magenta;
            var path = agent.path;
            for (int i = 0; i < path.corners.Length - 1; i++)
            {
                Gizmos.DrawLine(path.corners[i], path.corners[i + 1]);
            }
        }
    }
}
