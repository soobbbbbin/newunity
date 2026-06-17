using UnityEngine;
using DeskCity.Core;
using DeskCity.Effects;

namespace DeskCity.City
{
    /// <summary>
    /// Generates a grid-based city layout procedurally.
    /// Adapts the layout, density, and building selection based on the active CityArchetype and Seed.
    /// Integrates with DigitalBuildEffect to trigger 3D printing transitions.
    /// </summary>
    public class SimpleCityGenerator : MonoBehaviour
    {
        [Header("Archetype Source")]
        [SerializeField] private CityArchetypeSelector archetypeSelector;

        [Header("Grid Configuration")]
        [SerializeField] private int gridWidth = 6;
        [SerializeField] private int gridHeight = 6;
        [SerializeField] private float cellSize = 1.0f;

        [Header("Building Prefabs")]
        [SerializeField] private GameObject[] smallBuildings;
        [SerializeField] private GameObject[] mediumBuildings;
        [SerializeField] private GameObject[] largeBuildings;

        [Header("Visual Effects")]
        [Tooltip("Material used for procedural cubes if prefabs are not assigned.")]
        [SerializeField] private Material fallbackBuildMaterial;

        private void Start()
        {
            if (archetypeSelector == null)
            {
                archetypeSelector = FindFirstObjectByType<CityArchetypeSelector>();
            }

            if (archetypeSelector != null)
            {
                archetypeSelector.OnArchetypeChanged += RegenerateCity;
                // Initial generation if starting with an active archetype
                RegenerateCity(archetypeSelector.ActiveArchetype, UnityEngine.Random.Range(0, 100000));
            }
        }

        private void OnDestroy()
        {
            if (archetypeSelector != null)
            {
                archetypeSelector.OnArchetypeChanged -= RegenerateCity;
            }
        }

        /// <summary>
        /// Clears the existing city structures and spawns a new grid layout procedurally.
        /// </summary>
        public void RegenerateCity(CityArchetype archetype, int seed)
        {
            Debug.Log($"[SimpleCityGenerator] Regenerating city. Archetype: {archetype}, Seed: {seed}");
            ClearCity();

            // Initialize state with the archetype seed
            Random.InitState(seed);

            float halfWidth = (gridWidth - 1) * cellSize * 0.5f;
            float halfHeight = (gridHeight - 1) * cellSize * 0.5f;

            // Determine spawning probability and building class depending on archetype
            float spawnProbability = 0.7f;
            switch (archetype)
            {
                case CityArchetype.ChaosNeonDistrict:
                    spawnProbability = 0.9f; // High density slums
                    break;
                case CityArchetype.MinimalHarmonyCity:
                    spawnProbability = 0.5f; // Spacious parks and streets
                    break;
                case CityArchetype.DynamicFlowCity:
                    spawnProbability = 0.75f;
                    break;
                case CityArchetype.SilentRuinsCity:
                    spawnProbability = 0.25f; // Abandoned sparse ruins
                    break;
            }

            for (int x = 0; x < gridWidth; x++)
            {
                for (int z = 0; z < gridHeight; z++)
                {
                    // Introduce pseudo-randomness for layout variance
                    if (Random.value > spawnProbability) continue;

                    Vector3 localPos = new Vector3(
                        x * cellSize - halfWidth,
                        0f,
                        z * cellSize - halfHeight
                    );

                    // Add minor offset to avoid rigid grid feel for certain archetypes
                    if (archetype == CityArchetype.ChaosNeonDistrict)
                    {
                        localPos.x += Random.Range(-0.1f, 0.1f) * cellSize;
                        localPos.z += Random.Range(-0.1f, 0.1f) * cellSize;
                    }

                    // Choose building prefab class based on archetype rules
                    GameObject prefab = GetBuildingPrefabForArchetype(archetype);
                    GameObject buildingObj = null;

                    if (prefab != null)
                    {
                        buildingObj = Instantiate(prefab, transform);
                    }
                    else
                    {
                        // Defensive fallback: Spawn a procedural cube if no prefabs are loaded
                        buildingObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        buildingObj.name = $"Procedural_Building_{x}_{z}";
                        
                        // Scale height based on archetype size rules
                        float height = Random.Range(1.0f, 3.0f);
                        if (archetype == CityArchetype.ChaosNeonDistrict) height = Random.Range(3.0f, 6.0f);
                        else if (archetype == CityArchetype.MinimalHarmonyCity) height = Random.Range(0.8f, 1.5f);
                        else if (archetype == CityArchetype.SilentRuinsCity) height = Random.Range(0.5f, 1.2f);

                        buildingObj.transform.localScale = new Vector3(cellSize * 0.8f, height, cellSize * 0.8f);
                        buildingObj.transform.localPosition = localPos + new Vector3(0, height * 0.5f, 0); // Offset Y to sit on plane
                        buildingObj.transform.SetParent(transform);

                        if (fallbackBuildMaterial != null)
                        {
                            buildingObj.GetComponent<Renderer>().sharedMaterial = fallbackBuildMaterial;
                        }
                    }

                    if (buildingObj != null)
                    {
                        if (prefab != null)
                        {
                            buildingObj.transform.localPosition = localPos;
                            // Random rotation
                            buildingObj.transform.localRotation = Quaternion.Euler(0, Random.Range(0, 4) * 90f, 0);
                            // Adjust height scale slightly
                            float scaleY = Random.Range(0.8f, 1.3f);
                            buildingObj.transform.localScale = new Vector3(1f, scaleY, 1f);
                        }

                        // Attach/trigger 3D Printing Effect
                        DigitalBuildEffect buildEffect = buildingObj.GetComponent<DigitalBuildEffect>();
                        if (buildEffect == null)
                        {
                            buildEffect = buildingObj.AddComponent<DigitalBuildEffect>();
                        }
                        
                        // Calculate delay based on distance from the center of the diorama
                        float maxDistance = Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight);
                        float distance = localPos.magnitude;
                        float delay = (maxDistance > 0.01f) ? (distance / maxDistance) * 0.8f : 0f;
                        
                        buildEffect.StartBuildTransition(delay);
                    }
                }
            }
        }

        private GameObject GetBuildingPrefabForArchetype(CityArchetype archetype)
        {
            GameObject[] targetArray = smallBuildings;

            switch (archetype)
            {
                case CityArchetype.ChaosNeonDistrict:
                    targetArray = (largeBuildings != null && largeBuildings.Length > 0) ? largeBuildings : mediumBuildings;
                    break;
                case CityArchetype.MinimalHarmonyCity:
                    targetArray = smallBuildings;
                    break;
                case CityArchetype.DynamicFlowCity:
                    targetArray = (mediumBuildings != null && mediumBuildings.Length > 0) ? mediumBuildings : smallBuildings;
                    break;
                case CityArchetype.SilentRuinsCity:
                    targetArray = smallBuildings;
                    break;
            }

            if (targetArray == null || targetArray.Length == 0) return null;
            return targetArray[Random.Range(0, targetArray.Length)];
        }

        /// <summary>
        /// Clears all existing building game objects under this anchor.
        /// </summary>
        public void ClearCity()
        {
            // Destroy all children
            int childCount = transform.childCount;
            for (int i = childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }
        }
    }
}
