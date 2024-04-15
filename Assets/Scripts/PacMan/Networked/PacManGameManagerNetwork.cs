using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace PacMan
{
    public class PacManGameManagerNetwork : PacManGameManager
    {
        public override void Start()
        {
        }

        public override void StartGame()
        {
            base.StartGame();
            StartTime = NetworkManager.Singleton.ServerTime.TimeAsFloat;

            var singletonConnectedClients = NetworkManager.Singleton.ConnectedClients;
            blueAgents.ForEach(agent => agent.GetComponent<NetworkObject>().ChangeOwnership(singletonConnectedClients.Keys.First()));
            redAgents.ForEach(agent => agent.GetComponent<NetworkObject>().ChangeOwnership(singletonConnectedClients.Keys.Last()));
        }

        new void FixedUpdate()
        {
            if (started)
            {
                LazyLoadForClient();

                if (!finished)
                {
                    matchTime = (float)(NetworkManager.Singleton.ServerTime.FixedTime - StartTime);
                    blueFood = foodList.FindAll(food => TeamAssignmentUtil.CheckTeam(food) == Team.Blue).Count;
                    redFood = foodList.FindAll(food => TeamAssignmentUtil.CheckTeam(food) == Team.Red).Count;
                    blueScore = blueFood - redFood;
                    redScore = redFood - blueFood;
                    if (matchTime > matchLength) finished = true;
                }
            }

            if (NetworkManager.Singleton.IsServer && finished && AutomaticRestart)
            {
                RestartGame();
            }
        }

        private void LazyLoadForClient()
        {
            if (foodList.Count == 0 || agents.Count == 0)
            {
                foreach (Transform transf in transform)
                {
                    if (transf.name.ToLower().Contains("pacman")) agents.Add(transf.gameObject);
                    if (transf.name.ToLower().Contains("food")) foodList.Add(transf.gameObject);
                    if (transf.name.ToLower().Contains("capsule")) capsules.Add(transf.gameObject);
                }
            }
        }
    }
}