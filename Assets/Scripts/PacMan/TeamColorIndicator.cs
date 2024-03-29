using System.Linq;
using UnityEngine;

namespace PacMan
{
    public class TeamColorIndicator : MonoBehaviour
    {
        public string redMaterialResource = "Materials/RedMaterial";
        public string blueMaterialResource = "Materials/BlueMaterial";
        public string lightRedMaterialResource = "Materials/LightRedMaterial";
        public string lightBlueMaterialResource = "Materials/LightBlueMaterial";
        public int materialIndex = -1;
        public GameObject taggedObject;

        private Material _lightRedMaterial;
        private Material _lightBlueMaterial;
        private Material _redMaterial;
        private Material _blueMaterial;
        private Renderer _rendererComponent;
        private PacManManager _manager;

        public void Start()
        {
            if (taggedObject == null) taggedObject = gameObject;
            _manager = taggedObject.GetComponent<PacManManager>();
            _redMaterial = Resources.Load(redMaterialResource, typeof(Material)) as Material;
            _blueMaterial = Resources.Load(blueMaterialResource, typeof(Material)) as Material;
            _lightRedMaterial = Resources.Load(lightRedMaterialResource, typeof(Material)) as Material;
            _lightBlueMaterial = Resources.Load(lightBlueMaterialResource, typeof(Material)) as Material;
            _rendererComponent = gameObject.GetComponent<Renderer>();
        }

        private void FixedUpdate()
        {
            var materialToSet = taggedObject.CompareTag("Blue") ? _blueMaterial : _redMaterial;
            if (_manager != null && _manager.isScared.Value && _manager.IsGhost())
            {
                materialToSet = taggedObject.CompareTag("Blue") ? _lightBlueMaterial : _lightRedMaterial;
            }

            if (materialIndex >= 0)
            {
                var materials = _rendererComponent.materials;
                materials[materialIndex] = materialToSet;
                _rendererComponent.SetMaterials(materials.ToList());
            }
            else
            {
                _rendererComponent.material = materialToSet;
            }
        }
    }
}