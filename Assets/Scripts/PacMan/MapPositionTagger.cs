using System;
using UnityEngine;

namespace PacMan
{
    public class MapPositionTagger : MonoBehaviour
    {
        public void Start()
        {
            if (transform.localPosition.x < 0) tag = "Blue";
            if (transform.localPosition.x > 0) tag = "Red";
        }
    }
}