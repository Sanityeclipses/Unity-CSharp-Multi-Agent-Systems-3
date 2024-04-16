using System.Collections.Generic;
using System.Linq;
using Scripts.Map;
using UnityEngine;

namespace PacMan
{
    public class PacManAI : MonoBehaviour
    {
        private IPacManAgent _agentAgentManager;
        private ObstacleMapManager obstacleMap;
        private ObstacleMap _map;
        private MapManager mapManager;
        private AStar pathfinder;
        private Vector3 nearestFoodPosition;
        private List<Vector3> path = new List<Vector3>();
        private bool m_gettingFood = false;
        private Vector3 startPosition;
        private int m_id = 0;
        private List<GameObject> targetFood;
        private int m_stuckIterations = 0;

        public void Initialize() // Ticked when all agents spawned by the network and seen properly by the client. The game is already running. Not the same as Start or Awake in this assignment.
        {
            startPosition = transform.position;
            
            
            _agentAgentManager = GetComponent<IPacManAgent>();
            obstacleMap = _agentAgentManager.GetObstacleMap();
            obstacleMap.Start();
            if (obstacleMap.ObstacleMap == null) obstacleMap.Start();
            _map = obstacleMap.ObstacleMap;
            
            
            mapManager = FindObjectOfType<MapManager>();

            //obstacleMap.Initialize(new List<GameObject>()); //Can use this to get a new copy of map. The list can take in food or capsule objects, if you want to do that for some reason.
            
            List<GameObject> obstacleObjects = _map.obstacleObjects;
            
            
        
            m_id = _agentAgentManager.GetFriendlyAgents().Count;
            Debug.Log("ID" + m_id);

            Vector3 testdestination = mapManager.grid.WorldToCell(new Vector3(-1.5f, transform.position.y, transform.position.z));
            
            // Get the position to highlight
            Vector3 highlightPosition = new Vector3(-1.5f, transform.position.y, transform.position.z);
            float crossSize = 0.5f; 
            Debug.DrawLine(highlightPosition + Vector3.left * crossSize, highlightPosition + Vector3.right * crossSize, Color.red, 100f);
            Debug.DrawLine(highlightPosition + Vector3.up * crossSize, highlightPosition + Vector3.down * crossSize, Color.red, 100f);
            Debug.DrawLine(highlightPosition + Vector3.forward * crossSize, highlightPosition + Vector3.back * crossSize, Color.red, 100f);
            
            Vector3 currentpositon = mapManager.grid.WorldToCell(transform.position);
            
            if (m_id <= 1)
            {
                
                pathfinder = new AStar(mapManager, _map, new Vector2(currentpositon.x, currentpositon.y), new Vector2(testdestination.x, testdestination.y)); //  go to the center

                path = pathfinder.AStarRun();
                
                m_gettingFood = true;
                // DrawPath();
            }
            
            
        }

        public PacManAction Tick() //The Tick from the network controller
        {

            if (TeamAssignmentUtil.CheckTeam(_agentAgentManager.gameObject) == Team.Blue || m_id >= 2)
            {
                return new PacManAction
                {
                    AccelerationDirection = Vector2.zero,
                    AccelerationMagnitude = 0f
                };
            }
            
            

            var team = TeamAssignmentUtil.CheckTeam(_agentAgentManager.gameObject);
            
            // if (team == Team.Blue || m_id >= 2) {
            //     return new PacManAction {
            //         AccelerationDirection = new Vector2(0, 0), // Controller converts to [0; 1] normalized acceleration vector,
            //         AccelerationMagnitude = 0f // 1 means max acceleration in chosen direction // 0.3 guarantees not observed
            //     };
            // }
            
            
            
            bool isGhost = _agentAgentManager.IsGhost();
            bool isScared = _agentAgentManager.IsScared();
            float scaredDuration = _agentAgentManager.GetScaredRemainingDuration();

            float carriedFoodCount = _agentAgentManager.GetCarriedFoodCount();

            List<GameObject> foodPositions = _agentAgentManager.GetFoodObjects();
            List<GameObject> capsulePositions = _agentAgentManager.GetCapsuleObjects();

            var isLocalPointTraversable = _map?.IsLocalPointTraversable(transform.localPosition);

            var friendlyAgentManager = _agentAgentManager.GetFriendlyAgents()[0];
            friendlyAgentManager.IsGhost();

            var visibleEnemyAgents = _agentAgentManager.GetVisibleEnemyAgents();
            // Debug.Log(visibleEnemyAgents.Count);
            
            List<PacManObservation> fetchEnemyObservations = _agentAgentManager.GetEnemyObservations();
            if (fetchEnemyObservations?.Count > 0)
            {
                //  Debug.Log(fetchEnemyObservations[0].position + " :" + fetchEnemyObservations[0].readingDispersion); //Uniform random
            }

            // Since the RigidBody is updated server side and the client only syncs position, rigidbody.Velocity does not report a velocity
            _agentAgentManager.GetVelocity(); // Use the manager method to get the true velocity from the server
            // friendlyAgentManager.GetVelocity(); // Given the damping, max velocity magnitude is around 2.34

            // // replace the human input below with some AI stuff
            // var x = 0;
            // var z = 0;
            //
            // if (TeamAssignmentUtil.CheckTeam(gameObject) == Team.Blue && Input.GetKey("w") || TeamAssignmentUtil.CheckTeam(gameObject) == Team.Red && Input.GetKey("up"))
            // {
            //     z = 1;
            // }
            //
            // if (TeamAssignmentUtil.CheckTeam(gameObject) == Team.Blue && Input.GetKey("a") || TeamAssignmentUtil.CheckTeam(gameObject) == Team.Red && Input.GetKey("left"))
            // {
            //     x = -1;
            // }
            //
            // if (TeamAssignmentUtil.CheckTeam(gameObject) == Team.Blue && Input.GetKey("s") || TeamAssignmentUtil.CheckTeam(gameObject) == Team.Red && Input.GetKey("down"))
            // {
            //     z = -1;
            // }
            //
            // if (TeamAssignmentUtil.CheckTeam(gameObject) == Team.Blue && Input.GetKey("d") || TeamAssignmentUtil.CheckTeam(gameObject) == Team.Red && Input.GetKey("right"))
            // {
            //     x = 1;
            // }
            
            AttackStrat(false);
            
            var action = new PacManAction
            {
                AccelerationDirection = Vector2.zero,
                AccelerationMagnitude = 0f
            };
            
            

            if (path.Count > 0)
            {
                
                Vector3 targetPosition = path[0];
                Vector3 currentPosition = transform.position;

                if (Vector3.Distance(currentPosition, targetPosition) < 0.5f)
                {
                    path.RemoveAt(0);
                    if (path.Count == 0)
                    {
                        return action;
                    }
                    targetPosition = path[0];
                }

                Vector3 direction = (targetPosition - currentPosition).normalized;

                float x = direction.x > 0 ? 1 : (direction.x < 0 ? -1 : 0);
                float z = direction.z > 0 ? 1 : (direction.z < 0 ? -1 : 0);

                action.AccelerationDirection = new Vector2(x, z);
                action.AccelerationMagnitude = 1f;
            }
            return action;
        }
        public void AttackStrat(bool isGhost)
        {

            // if (_agentAgentManager.GetVelocity().magnitude < 0.5f)
            // {
            //     m_stuckIterations++;
            // }
            // else
            // {
            //     m_stuckIterations = 0;
            // }
            //
            // if (m_stuckIterations >= 75)
            // {   
            //     Debug.Log("STUCK< FIXING THE STUCK");
            //     m_stuckIterations = 0;
            //     Vector3 foodPosition;
            //     var list = _agentAgentManager.GetFoodObjects().Where(obj => TeamAssignmentUtil.CheckTeam(obj) == Team.Blue);
            //     GameObject[] gameObjects = list as GameObject[] ?? list.ToArray();
            //     if (m_id == 0)
            //     {
            //         Debug.Log("Finding from Front");
            //         //gets from the front
            //         foodPosition = gameObjects[0].transform.position;
            //         
            //     }
            //     else
            //     {
            //         Debug.Log("Finding from back");
            //         //gets from the back
            //         foodPosition = gameObjects[^1].transform.position;
            //     }
            //     UpdatePath(false, Vector3.zero, foodPosition);
            //     return;
            // }
            
            //First check if we're a ghost - this means we just dropped food off, we need to go find some food
            if (isGhost && !m_gettingFood)
            {
                
                
                //get location to map to
                Debug.Log("not getting food and in home territory - getting new path");
                Vector3 foodPosition = getNextFood();
                
                
                //setup astar --> all this and the next get their own method and update path method
                
                UpdatePath(false, Vector3.zero, foodPosition);
                m_gettingFood = true;
                Debug.Log("Path Acquired - getting food");
                return;
            }
            
            
            //rerouting home code goes here
            
            
            //if we've reached the target
            if (path.Count == 0 || Vector3.Distance(transform.position, path[^1]) < 0.5f)
            {
                //TODO 5 is just a placeholder
                if (_agentAgentManager.GetCarriedFoodCount() >= 5)
                {
                    //head back home TODO - ideally we head back to the middle, currently don't know how to do that efficiently
                    UpdatePath(false, Vector3.zero, startPosition);
                    m_gettingFood = false;


                }
                else
                {
                    Vector3 foodPosition = getNextFood();
                    Debug.Log("Reached target, still got space - getting new path");
                    UpdatePath(false, Vector3.zero, foodPosition);
                    Debug.Log("Path acquired");
                    m_gettingFood = true;
                    return;
                    //get next food position to map to
                    //update path to the next enemy
                }
            }
        }

        public Vector3 getNextFood()
        {
            var list = _agentAgentManager.GetFoodObjects().Where(obj => TeamAssignmentUtil.CheckTeam(obj) == Team.Blue);
            GameObject[] gameObjects = list as GameObject[] ?? list.ToArray();
            if (m_id == 0)
            {
                Debug.Log("Finding from Front");
                //gets from the front
                return gameObjects[0].transform.position;
                    
            }
            else
            {
                Debug.Log("Finding from back");
                //gets from the back
                return gameObjects[^1].transform.position;
            }
        }
        
        public void UpdatePath(bool avoidEnemy, Vector3 enemyPosition, Vector3 target)
        {
            Vector3 currentpositon = mapManager.grid.WorldToCell(transform.position);
            Vector3 testdestination = mapManager.grid.WorldToCell(target);
            pathfinder = new AStar(mapManager, _map, new Vector2(currentpositon.x, currentpositon.y), new Vector2(testdestination.x, testdestination.y)); //  go to the center
            
            path  = pathfinder.AStarRun();
            
            
        }
        
        private void DrawPath()
        {
            Color pathColor = Color.blue;
            float duration = 10f;
            var c = path;
            for (int i = 0; i <  c.Count; i++)
            {
                Debug.DrawLine(c[i], c[i + 1], pathColor, duration);
            }
        }
    }
}