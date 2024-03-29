using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PacMan
{
    public struct PacManAction : INetworkSerializable
    {
        public Vector2 acceleration_direction;
        public float acceleration_magnitude;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref acceleration_direction);
            serializer.SerializeValue(ref acceleration_magnitude);
        }
    }

    public struct PacManObservations : INetworkSerializable
    {
        public PacManObservation[] Observations;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Observations);
        }
    }

    public struct PacManObservation : INetworkSerializable
    {
        public Vector3 position;
        public Vector3 velocity;
        public bool isGhost;
        public bool visible;
        public float readingDispersion;
        public bool hasFood;
        

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref velocity);
            serializer.SerializeValue(ref visible);
            serializer.SerializeValue(ref readingDispersion);
            serializer.SerializeValue(ref isGhost);
            serializer.SerializeValue(ref hasFood);
        }
    }
}