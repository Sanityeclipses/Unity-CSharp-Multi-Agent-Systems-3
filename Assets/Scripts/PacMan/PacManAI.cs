using System.Collections.Generic;
using Scripts.Map;
using UnityEngine;

namespace PacMan
{
    public class PacManAI : MonoBehaviour
    {
        private PacManManager agentManager;
        private ObstacleMapManager obstacleMap;
        private ObstacleMap _map;


        public void Initialize() // Ticked when all agents spawned by the network, but game has not yet started. Not the same as Start or Awake in this assignment.
        {
            agentManager = GetComponent<PacManManager>();
            obstacleMap = FindObjectOfType<ObstacleMapManager>();
            obstacleMap.Start();
            if (obstacleMap.ObstacleMap == null) obstacleMap.Start();
            _map = obstacleMap.ObstacleMap;

            //obstacleMap.Initialize(new List<GameObject>()); //Can use this to get a new copy of map. The list can take in food or capsule objects, if you want to do that for some reason.
        }

        public PacManAction Tick() //The Tick from the network controller
        {
            bool isGhost = agentManager.IsGhost();
            bool isScared = agentManager.IsScared();
            float scaredDuration = agentManager.GetScaredRemainingDuration();

            float carriedFoodCount = agentManager.GetCarriedFoodCount();

            List<GameObject> foodPositions = agentManager.GetFoodObjects();
            List<GameObject> capsulePositions = agentManager.GetCapsuleObjects();

            var isGlobalPointTraversable = _map?.IsGlobalPointTraversable(transform.position);

            var friendlyAgentManager = agentManager.GetFriendlyAgents()[0];
            friendlyAgentManager.IsGhost();

            List<PacManObservation> fetchEnemyObservations = agentManager.GetEnemyObservations();
            if (fetchEnemyObservations?.Count > 0)
            {
              //  Debug.Log(fetchEnemyObservations[0].position + " :" + fetchEnemyObservations[0].readingDispersion); //Uniform random
            }

            // Since the RigidBody is updated server side and the client only syncs position, rigidbody.Velocity does not report a velocity
            agentManager.GetVelocity(); // Use the manager method to get the true velocity from the server
            friendlyAgentManager.GetVelocity(); // Given the damping, max velocity magnitude is around 2.34

            // // replace the human input below with some AI stuff
            var x = 0;
            var z = 0;

            if (gameObject.CompareTag("Blue") && Input.GetKey("w") || gameObject.CompareTag("Red") && Input.GetKey("up"))
            {
                z = 1;
            }

            if (gameObject.CompareTag("Blue") && Input.GetKey("a") || gameObject.CompareTag("Red") && Input.GetKey("left"))
            {
                x = -1;
            }

            if (gameObject.CompareTag("Blue") && Input.GetKey("s") || gameObject.CompareTag("Red") && Input.GetKey("down"))
            {
                z = -1;
            }

            if (gameObject.CompareTag("Blue") && Input.GetKey("d") || gameObject.CompareTag("Red") && Input.GetKey("right"))
            {
                x = 1;
            }

            var droneAction = new PacManAction
            {
                acceleration_direction = new Vector2(x, z), // Controller converts to [0; 1] normalized acceleration vector,
                acceleration_magnitude = 1f // 1 means max acceleration in chosen direction // 0.3 guarantees not observed
            };

            return droneAction;
        }
    }
}