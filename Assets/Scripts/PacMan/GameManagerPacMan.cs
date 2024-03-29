using System;
using System.Collections.Generic;
using System.Linq;
using Scripts.Map;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Serialization;

namespace PacMan
{
    public class GameManagerPacMan : MonoBehaviour
    {
        public MapManager mapManager;
        public ObstacleMapManager obstacleMap;
        public GameObject agentPrefab;
        public GameObject foodPrefab;
        public GameObject capsulePrefab;

        public int blue_score;
        public int red_score;

        float start_time;
        public float match_time;
        public float match_length = 240; //From original 3000 / 4

        public bool finished = false;
        public int agents_per_team;
        public string team_name = "";

        public List<GameObject> agents;
        public List<GameObject> red_agents;
        public List<GameObject> blue_agents;
        public List<GameObject> cameras;
        public List<GameObject> foodList;
        public List<GameObject> capsules;
        private bool started;


        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 300, 300));
            if (!NetworkManager.Singleton.IsClient && !NetworkManager.Singleton.IsServer)
            {
                StartButtons();
            }
            else
            {
                StatusLabels(red_score, blue_score, team_name, match_time);
                if (!started && NetworkManager.Singleton.IsServer && NetworkManager.Singleton.ConnectedClients.Count == 2)
                {
                    StartGame();
                    started = true;
                }
                else if (!started && NetworkManager.Singleton.IsHost)
                {
                    StartGame();
                    started = true;
                }

                // if (!NetworkManager.Singleton.IsServer && !NetworkManager.Singleton.IsHost)
                // {
                //     cameras[0].SetActive(false);
                // }
                //
                // if (!NetworkManager.Singleton.IsServer && NetworkManager.Singleton.LocalClientId == 1)
                // {
                //     cameras[0].SetActive(true);
                // }
                //
                // if (!NetworkManager.Singleton.IsServer && NetworkManager.Singleton.LocalClientId == 2)
                // {
                //     cameras[0].SetActive(true);
                // }
            }


            GUILayout.EndArea();
        }

        static void StartButtons()
        {
            if (GUILayout.Button("Host")) NetworkManager.Singleton.StartHost();
            if (GUILayout.Button("Client")) NetworkManager.Singleton.StartClient();
            if (GUILayout.Button("Server")) NetworkManager.Singleton.StartServer();
        }

        static void StatusLabels(int redScore, int blueScore, string team_name, float match_time)
        {
            var mode = NetworkManager.Singleton.IsHost ? "Host" : NetworkManager.Singleton.IsServer ? "Server" : "Client";
            var style = new GUIStyle();
            style.fontSize = 20;
            style.normal.textColor = Color.white;

            GUILayout.Label("Transport: " + NetworkManager.Singleton.NetworkConfig.NetworkTransport.GetType().Name, style);
            GUILayout.Label("Mode: " + mode, style);
            if (NetworkManager.Singleton.IsServer)
            {
                GUILayout.Label("Clients: " + NetworkManager.Singleton.ConnectedClients.Count, style);
                GUILayout.Label("Time: " + match_time.ToString("0.00"), style);
                GUILayout.Label("Red Food: " + redScore, style);
                GUILayout.Label("Blue Food: " + blueScore, style);
                if (redScore > blueScore)
                {
                    GUILayout.Label("Red Lead: " + (redScore - blueScore), style);
                }
                else if (blueScore > redScore)
                {
                    GUILayout.Label("Blue Lead: " + (blueScore - redScore), style);
                }
                else
                {
                    GUILayout.Label("Tied!", style);
                }

                GUILayout.Label("", style);
            }

            if (NetworkManager.Singleton.IsClient)
            {
                if (NetworkManager.Singleton.LocalClientId == 1) GUILayout.Label("Team: Blue", style);
                if (NetworkManager.Singleton.LocalClientId == 2) GUILayout.Label("Team: Red", style);
                GUILayout.Label("Team Name: " + team_name, style);
            }
        }

        void Awake()
        {
            start_time = Time.time;
        }

        public void StartGame()
        {
            start_time = NetworkManager.Singleton.ServerTime.TimeAsFloat;

            agents_per_team = mapManager.startPositions.Count / 2;
            agents = new List<GameObject>();

            var singletonConnectedClients = NetworkManager.Singleton.ConnectedClients;
            AddTeam("Blue", singletonConnectedClients.First().Key);
            AddTeam("Red", singletonConnectedClients.Last().Key);
            SpawnEdibles();
        }

        public void AddTeam(string team_tag, ulong clientId)
        {
            int index = team_tag == "Blue" ? 1 : 2;
            for (int i = 0; i < agents_per_team; i++)
            {
                var position = mapManager.startPositions[i + (index - 1) * agents_per_team];
                var agent = CreateAgent(position, team_tag);
                var networkObject = agent.GetComponent<NetworkObject>();
                networkObject.ChangeOwnership(clientId);
                agents.Add(agent);
                if (team_tag == "Blue")
                {
                    blue_agents.Add(agent);
                }
                else
                {
                    red_agents.Add(agent);
                }
            }
        }

        private void SpawnEdibles()
        {
            foodList = mapManager.targetPositions.Select(pos => SpawnEdible(foodPrefab, pos)).ToList();
            foreach (Transform transform in mapManager.transform.Find("Grid/Capsules"))
            {
                capsules.Add(SpawnEdible(capsulePrefab, transform.position));
            }
        }

        private GameObject SpawnEdible(GameObject prefab, Vector3 position)
        {
            GameObject spawn = Instantiate(prefab, position, Quaternion.identity);
            spawn.GetComponent<NetworkObject>().Spawn();
            spawn.name = prefab.name;
            return spawn;
        }

        private GameObject CreateAgent(Vector3 position, string team_tag)
        {
            agentPrefab.tag = team_tag;
            GameObject agent = Instantiate(agentPrefab, Vector3.zero, Quaternion.identity);

            var manager = agent.GetComponent<PacManManager>();
            var networkObject = agent.GetComponent<NetworkObject>();

            agent.tag = team_tag;
            agent.name = agentPrefab.name;
            agent.transform.position = position + agentPrefab.transform.position;

            networkObject.Spawn();

            manager.synctag.Value = team_tag;
            manager.syncposition.Value = agent.transform.position;


            return agent;
        }

        // Update is called once per frame
        void FixedUpdate()
        {
            var currentFinished = finished;
            if (!finished)
            {
                match_time = NetworkManager.Singleton.ServerTime.TimeAsFloat - start_time;
                blue_score = foodList.FindAll(food => food.CompareTag("Blue")).Count;
                red_score = foodList.FindAll(food => food.CompareTag("Red")).Count;
                if (match_time > match_length) finished = true;
            }

            if (!currentFinished && finished)
            {
                agents.ForEach(agent => agent.GetComponent<PacManMovementController>().MovementEnabled = false);
            }
        }

        public void DropFood(PacManManager pacMan, bool success)
        {
            if (pacMan.foodCarried.Value > 0)
            {
                var worldToCell = obstacleMap.grid.WorldToCell(pacMan.transform.position);
                var agentPos = new Vector2Int(worldToCell.x, worldToCell.y);

                Func<float, bool> predicate = null;
                if (pacMan.CompareTag("Red") && success)
                    predicate = x => x >= 0;
                if (pacMan.CompareTag("Blue") && success)
                    predicate = x => x < 0;
                if (pacMan.CompareTag("Red") && !success)
                    predicate = x => x < 0;
                if (pacMan.CompareTag("Blue") && !success)
                    predicate = x => x >= 0;

                var tempObst = new List<GameObject>();
                tempObst.AddRange(foodList);
                tempObst.AddRange(capsules);
                var map = obstacleMap.Initialize(tempObst);

                var nearestFreeCells = map.traversabilityPerCell.ToList()
                    .FindAll(pair => pair.Value == ObstacleMap.Traversability.Free && predicate.Invoke(pair.Key.x)) //TODO: Does not filter food or capsules in the way
                    .Select(pair => pair.Key)
                    .Select(cell => (cell, cell - agentPos))
                    .OrderBy(tuple => Mathf.Abs(tuple.Item2.x) + Mathf.Abs(tuple.Item2.y))
                    .Select(tuple => tuple.cell)
                    .Take(pacMan.foodCarried.Value)
                    .ToList();

                foodList.AddRange(
                    nearestFreeCells
                        .Select(cell => SpawnEdible(foodPrefab, new Vector3(cell.x + 0.5f, 0.4f, cell.y + 0.5f))).ToList()
                );

                pacMan.foodCarried.Value = 0;
            }
        }

        public void EatFood(PacManManager pacMan, GameObject gameObject)
        {
            var foodNetwork = gameObject.GetComponent<NetworkObject>();
            if (foodList.Contains(gameObject) && foodNetwork.IsSpawned)
            {
                pacMan.foodCarried.Value += 1;
                foodList.Remove(gameObject);
                gameObject.GetComponent<NetworkObject>().Despawn();
            }
        }

        public void EatCapsule(PacManManager pacMan, GameObject gameObject)
        {
            var capsuleNetwork = gameObject.GetComponent<NetworkObject>();
            if (capsules.Contains(gameObject) && capsuleNetwork.IsSpawned)
            {
                var scaredTeam = pacMan.tag == "Red" ? blue_agents : red_agents;

                scaredTeam.ForEach(agent =>
                {
                    var otherAgent = agent.GetComponent<PacManManager>();
                    otherAgent.isScared.Value = true;
                    otherAgent.scaredUntil.Value = NetworkManager.Singleton.ServerTime.FixedTime + 10;
                });

                capsules.Remove(gameObject);
                capsuleNetwork.Despawn();
            }
        }
    }
}