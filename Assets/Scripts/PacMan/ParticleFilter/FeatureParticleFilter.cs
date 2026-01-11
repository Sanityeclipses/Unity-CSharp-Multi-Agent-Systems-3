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
    public class FeatureParticleFilter : IParticleFilter<FeatureParticle>
    {
        IList<FeatureParticle> _particles;
        private ObstacleMap m_ObstacleMap;

        public FeatureParticleFilter(ObstacleMap obstacleMap)
        {
            _particles = new List<FeatureParticle>();
            m_ObstacleMap = obstacleMap;
        }



        public IList<FeatureParticle> Particles
        {
            get
            {
                return _particles;
            }
        }

        public void GenerateParticles(int numberOfParticles, IList<IDistribution> distributions)
        {
            if (_particles == null)
                throw new ArgumentNullException("The provided collection must not be null.");


            var nDim = distributions.Count;

            // Access cell bounds on the X and Y axes
            int minX = m_ObstacleMap.cellBounds.min.x;
            int minY = m_ObstacleMap.cellBounds.min.y;
            int maxX = m_ObstacleMap.cellBounds.max.x;
            int maxY = m_ObstacleMap.cellBounds.max.y;
            int variance = 1;
            for (int i = 0; i < numberOfParticles; i++)
            {
                FeatureParticle p = null;
                bool isTraversable = false;
                while (!isTraversable)
                {
                    var randomParam = new double[nDim];
                    for (int dimIdx = 0; dimIdx < nDim; dimIdx++)
                    {
                        // Generate random parameters based on distributions
                        randomParam[dimIdx] = distributions[dimIdx].Generate();
                    }

                    p = FeatureParticle.FromArray(m_ObstacleMap, randomParam, variance);
                    p.Weight = 1d / numberOfParticles;
                    // Debug.Log(p.Weight);  // good
                    // Convert the position to a cell coordinate and check traversability
                    var cellPos = new Vector2Int((int)Math.Floor(p.Position.X), (int)Math.Floor(p.Position.Y));

                    // Check if the cell position is within the map bounds
                    if (cellPos.x > minX && cellPos.x < maxX && cellPos.y > minY && cellPos.y < maxY)
                    {
                        isTraversable = m_ObstacleMap.IsCellTraversable(cellPos) == ObstacleMap.Traversability.Free;
                    }
                }

                _particles.Add(p);
            }
        }

        public IList<FeatureParticle> Resample(int sampleCount)
        {
            var resampledParticles = new List<FeatureParticle>(sampleCount);

            var filteredParticles = _filterParticles(_particles.Count);
            foreach (var dP in filteredParticles)
            {
                var newP = (FeatureParticle)dP.Clone();
                newP.Weight = 1d / _particles.Count;
                resampledParticles.Add(newP);
            }

            return resampledParticles;
        }


        private IList<FeatureParticle> _filterParticles(int sampleCount)
        {
            double[] cumulativeWeights = new double[_particles.Count];

            int cumSumIdx = 0;
            double cumSum = 0;
            foreach (var p in _particles)
            {
                cumSum += p.Weight;
                cumulativeWeights[cumSumIdx++] = cumSum;
            }

            var maxCumWeight = cumulativeWeights[_particles.Count - 1];
            var minCumWeight = cumulativeWeights[0];
            var filteredParticles = new List<FeatureParticle>();

            double initialWeight = 1d / _particles.Count;

            for (int i = 0; i < sampleCount; i++)
            {
                var randWeight = minCumWeight + RandomProportional.NextDouble(1) * (maxCumWeight - minCumWeight);
                int particleIdx = 0;
                while (cumulativeWeights[particleIdx] < randWeight)
                {
                    particleIdx++;
                }

                var p = _particles[particleIdx];
                filteredParticles.Add(p);
            }

            return filteredParticles;
        }

        public void Predict(float effectiveCountMinRatio)
        {
            List<FeatureParticle> newParticles = null;
            var effectiveCountRatio = (double)_effectiveParticleCount(GetNormalizedWeights(_particles)) / _particles.Count;
            // Debug.Log("effectiveCountMinRatio: " + effectiveCountMinRatio + "effectiveCCountRatio: " + effectiveCountRatio);
            if (effectiveCountRatio > Single.Epsilon &&
                effectiveCountRatio < effectiveCountMinRatio)
            {
                newParticles = Resample(_particles.Count).ToList();
                
            }
            else
            {
                newParticles = _particles.Select(p => (FeatureParticle)p.Clone()).ToList();

            }
            foreach (var p in newParticles)
            {
                p.Diffuse();
            }

            _particles = new List<FeatureParticle>(newParticles);
        }

        // this is does not work so well
        public void UpdateWeightsBasedOnObservations(IEnumerable<PacMan.PacManObservation> observations)
        {

            foreach (var observation in observations)
            {
                PointF obsPosition = new PointF(observation.Position.x, observation.Position.y);


                double baseLikelihoodBoost = 1; // Lower likelihood for lower-confidence observations
                double distanceScale = 5.0;

                foreach (var particle in _particles)
                {
                    double distance = Math.Sqrt(Math.Pow(particle.Position.X - obsPosition.X, 2) + Math.Pow(particle.Position.Y - obsPosition.Y, 2));
                    double likelihood = baseLikelihoodBoost * Math.Exp(-distance / distanceScale);
                    particle.Weight *= likelihood; // Apply the modified likelihood calculation
                }

            }
            // Debug.Log($"Number of particles adjusted based on visible observations: {countHandledParticles}");

            // Normalize weights after all observations have been processed
            double totalWeight = _particles.Sum(p => p.Weight) + Single.Epsilon; // Avoid division by zero
            foreach (var particle in _particles)
            {
                particle.Weight /= totalWeight;
            }
        }

        private double _effectiveParticleCount(IEnumerable<double> weights)
        {
            var sumSqr = weights.Sum(x => x * x) + Single.Epsilon;
            return weights.Sum() / sumSqr;
        }

        public IList<double> GetNormalizedWeights(IEnumerable<IParticle> particles)
        {
            List<double> normalizedWeights = new List<double>();

            var weightSum = particles.Sum(x => x.Weight) + Single.Epsilon;

            foreach (var p in particles)
            {
                var normalizedWeight = p.Weight / weightSum;
                normalizedWeights.Add(normalizedWeight);
            }

            return normalizedWeights;
        }

        public void Update(FeatureParticle measure)
        {
            foreach (var p in _particles)
            {
                var dX = p.Position.X - measure.Position.X;
                var dY = p.Position.Y - measure.Position.Y;
                p.Weight = 1 / Math.Sqrt(dX * dX + dY * dY);
                //Debug.Log(p.Weight);
            }
        }

        // the original, works better 
        public void AdjustWeights(FeatureParticle measurement)
        {
            Update(measurement); // Update weights based on the measurement
            var normalizedWeights = GetNormalizedWeights(_particles); // Normalize the weights
            for (int i = 0; i < _particles.Count; i++)
            {
                _particles[i].Weight = normalizedWeights[i];
            }
        }
    }
}
