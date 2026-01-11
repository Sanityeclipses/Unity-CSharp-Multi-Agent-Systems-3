using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ParticleFilter
{
    /// <summary>
    /// Generator of double values with uniform distribution 
    /// </summary>
    public class UniformDistribution : IDistribution
    {
        private int _minValue;
        private int _maxValue;

        public UniformDistribution(int minValue, int maxValue)
        {
            _minValue = minValue;
            _maxValue = maxValue;
        }

        public double Generate()
        {
            return RandomProportional.NextDouble(_minValue, _maxValue);
        }
    }

}
