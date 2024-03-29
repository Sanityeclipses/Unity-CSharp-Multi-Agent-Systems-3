using System;
using System.Collections.Generic;
using System.Linq;
using Scripts.Map;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

namespace PacMan
{
    public class PacManManager : NetworkBehaviour
    {
        public NetworkVariable<FixedString64Bytes> synctag = new NetworkVariable<FixedString64Bytes>();
        public NetworkVariable<Vector3> syncposition;
        public NetworkVariable<bool> isScared;
        public NetworkVariable<double> scaredUntil;
        public NetworkVariable<Int32> foodCarried;
        public NetworkVariable<bool> isGhost;
        public NetworkVariable<Vector3> velocitySync;

        public List<PacManManager> friendlyAgents;

        private PacManAI pacManAI;
        private PacManAction m_action;
        private PacManMovementController _movement;
        private GameManagerPacMan _gameManagerPacMan;
        private GameObject ghostObject;
        private GameObject pacManObject;

        private Vector3 startPosition;
        private List<PacManManager> agents;

        private float nextObservationTime;
        private float observationUpdateInterval = 1;
        private float observationSpread = 8;

        public List<PacManManager> Agents // property
        {
            get
            {
                if (agents == null) agents = FindObjectsOfType<PacManManager>().ToList();
                return agents;
            } // get method
            set { agents = value; } // set method
        }

        private List<PacManObservation> _latestKnownObservations = new List<PacManObservation>();


        public override void OnNetworkSpawn()
        {
            //Called on client and server when the server instantiates the agent object.
            _gameManagerPacMan = FindObjectOfType<GameManagerPacMan>();

            Initialize();
            pacManAI.Initialize();

            NetworkManager.Singleton.NetworkTickSystem.Tick += NetworkTick;

            if (IsServer && !IsHost)
            {
                NetworkObject.CheckObjectVisibility += CheckVisibility;
            }
        }

        public override void OnNetworkDespawn()
        {
            NetworkManager.Singleton.NetworkTickSystem.Tick -= NetworkTick;
            base.OnNetworkDespawn();
        }

        public virtual void Initialize()
        {
            _movement = GetComponent<PacManMovementController>();
            pacManAI = GetComponent<PacManAI>();

            ghostObject = transform.Find("visuals/ghost").gameObject;
            pacManObject = transform.Find("visuals/pacman").gameObject;
        }

        public void NetworkTick()
        {
            startPosition = syncposition.Value;
            tag = synctag.Value.ToString();

            //When reading this, keep in mind that NetworkBehaviors are executed on each instance of the game in parallel.
            if (IsOwner)
            {
                var action = pacManAI.Tick(); // Calculate new action
                if (NetworkManager.IsServer)
                {
                    m_action = action; // If owned by server (host mode) store action directly.
                }
                else
                {
                    UpdateServerSideActionServerRpc(action); // Send latest known action to server. Will be applied by the server.
                }
            }

            if (IsServer)
            {
                velocitySync.Value = GetComponent<Rigidbody>().velocity;

                foreach (var clientId in NetworkManager.ConnectedClientsIds)
                {
                    var shouldBeVisibile = CheckVisibility(clientId);
                    var isVisibile = NetworkObject.IsNetworkVisibleTo(clientId);
                    if (shouldBeVisibile && !isVisibile && !IsHost)
                    {
                        // Note: This will invoke the CheckVisibility check again
                        NetworkObject.NetworkShow(clientId);
                    }
                    else if (!shouldBeVisibile && isVisibile && !IsHost)
                    {
                        NetworkObject.NetworkHide(clientId);
                    }

                    if (clientId != OwnerClientId || IsHost)
                    {
                        if (nextObservationTime < NetworkManager.Singleton.ServerTime.TimeAsFloat)
                        {
                            var pacManObservations = ProducePacManObservations(clientId);
                            UpdateClientSideObservationsClientRpc(pacManObservations);
                            nextObservationTime = NetworkManager.Singleton.ServerTime.TimeAsFloat + (nextObservationTime == 0 ? Random.value * observationUpdateInterval : observationUpdateInterval);
                        }
                    }
                }
            }
        }

        private PacManObservations ProducePacManObservations(ulong clientId)
        {
            var pacManObservations = new PacManObservations();
            var doCheckVisibility = DoCheckVisibility(clientId);
            if (IsHost) doCheckVisibility = doCheckVisibility.ToList().FindAll(pair => !pair.agent.CompareTag(tag));
            pacManObservations.Observations = doCheckVisibility
                .Select(pair =>
                {
                    var agent = pair.agent;
                    var pacManObservation = new PacManObservation();
                    pacManObservation.visible = pair.visible;
                    pacManObservation.isGhost = isGhost.Value;
                    pacManObservation.hasFood = agent.foodCarried.Value > 0;
                    pacManObservation.position = agent.gameObject.transform.position;
                    pacManObservation.velocity = agent.GetComponent<Rigidbody>().velocity;
                    if (!pair.visible)
                    {
                        if (pacManObservation.velocity.magnitude <= 0.71f)
                        {
                            pacManObservation.position = Vector3.zero;
                        }
                        else
                        {
                            var dispersion = observationSpread * 0.5f + observationSpread * 0.5f * (2.34f - pacManObservation.velocity.magnitude) / 1.63f; //1.63f = 2.34f - 0.71f i.e minus minimum OBSERVABLE velocity
                            pacManObservation.readingDispersion = dispersion;
                            pacManObservation.position += new Vector3(Random.value * dispersion - dispersion / 2, 0, Random.value * dispersion - dispersion / 2);
                        }

                        pacManObservation.velocity = Vector3.zero;
                    }

                    return pacManObservation;
                })
                .ToArray();
            return pacManObservations;
        }

        [ClientRpc]
        public void UpdateClientSideObservationsClientRpc(PacManObservations observations)
        {
            _latestKnownObservations = observations.Observations.ToList();
        }

        [ServerRpc]
        public void UpdateServerSideActionServerRpc(PacManAction action)
        {
            m_action = action; // Store latest known action on server side
        }

        public void FixedUpdate()
        {
            if (IsServer)
            {
                UpdateAgentState();

                _movement.ApplyDesiredControl(m_action.acceleration_direction, m_action.acceleration_magnitude); // Apply latest known action on server side fixed update.
            }

            ghostObject.SetActive(isGhost.Value);
            pacManObject.SetActive(!isGhost.Value);
        }


        private void UpdateAgentState()
        {
            if (isScared.Value && scaredUntil.Value < NetworkManager.Singleton.ServerTime.FixedTime)
            {
                isScared.Value = false;
                scaredUntil.Value = 0.0;
            }


            if (gameObject.CompareTag("Red") && gameObject.transform.localPosition.x > 0)
            {
                isGhost.Value = true;
            }
            else if (gameObject.CompareTag("Red"))
            {
                isGhost.Value = false;
            }

            if (gameObject.CompareTag("Blue") && gameObject.transform.localPosition.x < 0)
            {
                isGhost.Value = true;
            }
            else if (gameObject.CompareTag("Blue"))
            {
                isGhost.Value = false;
            }
        }

        private bool CheckVisibility(ulong clientid)
        {
            if (NetworkObject.OwnerClientId == clientid) return true;

            return DoCheckVisibility(clientid).Any(pair => pair.visible);
        }

        private IEnumerable<(PacManManager agent, bool visible)> DoCheckVisibility(ulong clientid) // This client Id will always be the "enemy" client id.
        {
            return Agents
                .FindAll(agent => agent.OwnerClientId == clientid || !agent.gameObject.CompareTag(tag))
                .Select(agent =>
                    {
                        Physics.Raycast(agent.transform.position, transform.position - agent.transform.position, out RaycastHit hit, Mathf.Infinity, -1, QueryTriggerInteraction.Ignore);
                        return (agent, hit.transform != null && hit.transform == transform);
                    }
                );
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsServer)
            {
                if (!IsGhost() && other.gameObject.name == "Food")
                {
                    _gameManagerPacMan.EatFood(this, other.gameObject);
                }

                if (!IsGhost() && other.gameObject.name == "Capsule")
                {
                    _gameManagerPacMan.EatCapsule(this, other.gameObject);
                }

                if (IsGhost() && other.gameObject.name == "Capsule")
                {
                    transform.position = startPosition;
                }

                if (other.gameObject.name == "Red" || other.gameObject.name == "Blue")
                {
                    if (!IsGhost() && foodCarried.Value > 0 && CompareTag(other.gameObject.name))
                    {
                        _gameManagerPacMan.DropFood(this, true);
                    }
                }
            }
        }

        private void OnCollisionStay(Collision other)
        {
            if (IsServer)
            {
                var otherAgent = other.gameObject.GetComponent<PacManManager>();
                if (other.gameObject.name == "PacmanAgent" && other.gameObject.tag != tag && !IsGhost() && otherAgent.IsGhost() && !otherAgent.isScared.Value)
                {
                    _gameManagerPacMan.DropFood(this, false);
                    transform.position = startPosition;
                }

                if (other.gameObject.name == "PacmanAgent" && other.gameObject.tag != tag && IsGhost() && isScared.Value && !otherAgent.IsGhost())
                {
                    transform.position = startPosition;
                }
            }
        }


        public bool IsGhost()
        {
            return isGhost.Value;
        }

        public List<PacManManager> GetFriendlyAgents()
        {
            return FindObjectsOfType<PacManManager>().ToList().FindAll(obj => obj.CompareTag(tag));
        }

        public bool IsScared()
        {
            return isScared.Value;
        }

        public float GetScaredRemainingDuration()
        {
            return (float)(scaredUntil.Value - NetworkManager.Singleton.ServerTime.FixedTime);
        }

        public List<PacManObservation> GetEnemyObservations()
        {
            return _latestKnownObservations;
        }

        public int GetCarriedFoodCount()
        {
            return foodCarried.Value;
        }

        public List<GameObject> GetCapsuleObjects()
        {
            return FindObjectsOfType<CapsuleComponent>().Select(obj => obj.gameObject).ToList();
        }

        public List<GameObject> GetFoodObjects()
        {
            return FindObjectsOfType<FoodComponent>().Select(obj => obj.gameObject).ToList();
        }

        public Vector3 GetVelocity()
        {
            return velocitySync.Value;
        }
    }
}