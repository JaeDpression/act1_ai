using UnityEngine;
using System.Collections.Generic;
using Unity.AI.Navigation;

public class LevelGenerator : MonoBehaviour
{
    public GameObject wallPrefab;
    public GameObject playerPrefab;
    public GameObject obstaclePrefab;

    public Vector2 groundSize = new Vector2(20, 20);

    private NavMeshSurface navSurface;

    void Start()
    {
        GenerateLevel();
    }

    [ContextMenu("Generate Level")]
    public void GenerateLevel()
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(groundSize.x / 10f, 1, groundSize.y / 10f);
        ground.transform.position = Vector3.zero;

        navSurface = ground.AddComponent<NavMeshSurface>();
        navSurface.collectObjects = CollectObjects.All;
        
        CreateWall("North Wall", new Vector3(0, 1.5f, groundSize.y / 2f), new Vector3(groundSize.x, 3, 0.5f));
        CreateWall("South Wall", new Vector3(0, 1.5f, -groundSize.y / 2f), new Vector3(groundSize.x, 3, 0.5f));
        CreateWall("East Wall", new Vector3(groundSize.x / 2f, 1.5f, 0), new Vector3(0.5f, 3, groundSize.y));
        CreateWall("West Wall", new Vector3(-groundSize.x / 2f, 1.5f, 0), new Vector3(0.5f, 3, groundSize.y));

        CreateWall("Inner Wall 1", new Vector3(8, 1.5f, 0), new Vector3(4, 3, 0.5f));

        navSurface.BuildNavMesh();

        GameObject player;
        if (playerPrefab != null)
        {
            player = Instantiate(playerPrefab, new Vector3(0, 1, 0), Quaternion.identity);
            player.tag = "Player";
        }
        else
        {
            player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "Player";
            player.transform.position = new Vector3(0, 1, 0);
            player.tag = "Player";
        }
        
        player.layer = 0;
        if (player.GetComponent<PlayerController>() == null)
            player.AddComponent<PlayerController>();

        GameObject patrolParent = new GameObject("PatrolPoints");
        List<Transform> patrolPointTransforms = new List<Transform>();
        patrolPointTransforms.Add(CreatePatrolPoint("Point 1", new Vector3(-8, 0.5f, -8), patrolParent.transform));
        patrolPointTransforms.Add(CreatePatrolPoint("Point 2", new Vector3(8, 0.5f, -8), patrolParent.transform));
        patrolPointTransforms.Add(CreatePatrolPoint("Point 3", new Vector3(8, 0.5f, 8), patrolParent.transform));
        patrolPointTransforms.Add(CreatePatrolPoint("Point 4", new Vector3(-8, 0.5f, 8), patrolParent.transform));

        CreateDynamicObstacle("Moving Crate", new Vector3(5, 0.5f, 5));
        CreateDynamicObstacle("Moving Platform", new Vector3(-5, 0.25f, 5), new Vector3(3, 0.5f, 3));
        
        CreatePathBlocker("Path Blocker 1", new Vector3(-7, 1.5f, 0), new Vector3(1, 3, 4), new Vector3(0, 0, 1), 6f);
        CreatePathBlocker("Path Blocker 2", new Vector3(0, 1.5f, 7), new Vector3(4, 3, 1), new Vector3(-1, 0, 0), 8f);
        CreatePathBlocker("Path Blocker 3", new Vector3(0, 1.5f, -7), new Vector3(3, 3, 1), new Vector3(1, 0, 0), 5f);

        if (navSurface != null) navSurface.BuildNavMesh();

        GameObject npc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        npc.name = "NPC";
        npc.transform.position = new Vector3(5, 1, -5);
        
        npc.layer = 2; 
        
        var agent = npc.AddComponent<UnityEngine.AI.NavMeshAgent>();
        agent.speed = 3.5f;
        agent.acceleration = 8f;
        agent.angularSpeed = 120f;
        agent.stoppingDistance = 0.5f;
        agent.obstacleAvoidanceType = UnityEngine.AI.ObstacleAvoidanceType.HighQualityObstacleAvoidance;

        var npcAI = npc.AddComponent<NPCAI>();
        npcAI.patrolPoints = patrolPointTransforms;
        npcAI.patrolMode = NPCAI.PatrolMode.PingPong;
        npcAI.waitAtWaypoints = true;
        
        npcAI.detectionRadius = 12f;
        npcAI.fieldOfViewAngle = 110f;
        npcAI.detectionThreshold = 0.5f;

        npcAI.chaseSpeed = 6f;
        npcAI.patrolSpeed = 3.5f;
        npcAI.chaseRefreshInterval = 0.2f;
        npcAI.loseSightDuration = 1.5f;
        npcAI.maxChaseDistance = 20f;
        npcAI.attackRange = 2f;
        npcAI.turnSpeed = 5f;
        npcAI.detectionMask = ~0; 

        Camera mainCam = Camera.main;
        if (mainCam != null)
        {
            if (mainCam.GetComponent<CameraFollow>() == null)
            {
                var follow = mainCam.gameObject.AddComponent<CameraFollow>();
                follow.target = player.transform;
            }
        }
    }

    GameObject CreateWall(string name, Vector3 pos, Vector3 scale)
    {
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = name;
        wall.transform.position = pos;
        wall.transform.localScale = scale;
        wall.layer = LayerMask.NameToLayer("Default");
        return wall;
    }

    GameObject CreatePathBlocker(string name, Vector3 pos, Vector3 scale, Vector3 axis, float dist)
    {
        GameObject blocker = CreateWall(name, pos, scale);
        var dynamicBlocker = blocker.AddComponent<DynamicObstacle>();
        dynamicBlocker.movementAxis = axis;
        dynamicBlocker.distance = dist;
        var blockerObstacle = blocker.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        blockerObstacle.carving = true;
        blockerObstacle.carveOnlyStationary = false;
        return blocker;
    }

    Transform CreatePatrolPoint(string name, Vector3 pos, Transform parent)
    {
        GameObject point = new GameObject(name);
        point.transform.position = pos;
        point.transform.SetParent(parent);
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = pos;
        sphere.transform.localScale = Vector3.one * 0.3f;
        sphere.transform.SetParent(point.transform);
        sphere.GetComponent<Collider>().enabled = false;
        return point.transform;
    }

    void CreateDynamicObstacle(string name, Vector3 pos, Vector3? scale = null)
    {
        GameObject obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obstacle.name = name;
        obstacle.transform.position = pos;
        if (scale.HasValue) obstacle.transform.localScale = scale.Value;
        
        var dynamicScript = obstacle.AddComponent<DynamicObstacle>();
        dynamicScript.movementAxis = new Vector3(1, 0, 0);
        dynamicScript.distance = 4f;

        var obstacleComp = obstacle.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        obstacleComp.carving = true;
        obstacleComp.carveOnlyStationary = false;
    }
}
