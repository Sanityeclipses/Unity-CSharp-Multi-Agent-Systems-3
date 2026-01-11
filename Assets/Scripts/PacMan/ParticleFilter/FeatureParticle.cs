using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Scripts.Map;
using UnityEngine;

namespace ParticleFilter
{
    public class FeatureParticle : IParticle
    {
        public double Weight { get; set; }
        public PointF Position { get; set; }
        private int _variance;
        private ObstacleMap m_ObstacleMap;

        public FeatureParticle(ObstacleMap obstacleMap, int variance = 1)
        {
            m_ObstacleMap = obstacleMap;
            _variance = variance;
        }

        public void Diffuse()
        {
            // Save the original position
            PointF originalPosition = this.Position;

            int minX = m_ObstacleMap.cellBounds.min.x;
            int minY = m_ObstacleMap.cellBounds.min.y;
            int maxX = m_ObstacleMap.cellBounds.max.x;
            int maxY = m_ObstacleMap.cellBounds.max.y;

            // Compute the new position
            PointF newPosition = new PointF
            {
                X = this.Position.X + (float)RandomProportional.NextDouble(-_variance, _variance),
                Y = this.Position.Y + (float)RandomProportional.NextDouble(-_variance, _variance)

            };

            // Convert the potential position to a cell coordinate and check bounds and traversability
            var cellPos = new Vector2Int((int)Math.Floor(newPosition.X), (int)Math.Floor(newPosition.Y));
            if (cellPos.x > minX && cellPos.x < maxX && cellPos.y > minY && cellPos.y < maxY)
            {
                // Check if the position is traversable
                bool isTraversable = m_ObstacleMap.IsCellTraversable(cellPos) == ObstacleMap.Traversability.Free;
                if (isTraversable)
                {
                    // Update position to the new valid position
                    this.Position = newPosition;
                }
            }
        }

        public static FeatureParticle FromArray(ObstacleMap m_ObstacleMap, double[] arr, int variance = 1)
        {
            FeatureParticle particle = new FeatureParticle(m_ObstacleMap, variance)
            {
                Position = new PointF((float)arr[0], (float)arr[1]),
            };
            return particle;
        }

        public object Clone()
        {
            return new FeatureParticle(m_ObstacleMap, _variance)
            {
                Position = this.Position,
                Weight = this.Weight
            };
        }

    }
}
