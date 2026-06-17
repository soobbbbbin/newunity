using UnityEngine;
using System;

namespace DeskCity.Core
{
    public enum CityArchetype
    {
        ChaosNeonDistrict,
        MinimalHarmonyCity,
        DynamicFlowCity,
        SilentRuinsCity
    }

    /// <summary>
    /// Analyzes the personality vector from DeskAnalyzer to classify the space into
    /// one of the 4 city archetypes.
    /// </summary>
    public class CityArchetypeSelector : MonoBehaviour
    {
        // Singleton Instance
        public static CityArchetypeSelector Instance { get; private set; }

        [Header("Desk Data Source")]
        [SerializeField] private DeskAnalyzer deskAnalyzer;

        [Header("Scoring Weights")]
        [SerializeField] private float chaosWeight = 1.0f;
        [SerializeField] private float minimalWeight = 1.0f;
        [SerializeField] private float dynamicWeight = 1.2f;
        [SerializeField] private float silentRuinsThreshold = 0.2f;

        private CityArchetype activeArchetype = CityArchetype.SilentRuinsCity;
        public CityArchetype ActiveArchetype => activeArchetype;

        /// <summary>
        /// Event fired when the active archetype changes.
        /// Passes the new archetype and a pseudo-random seed.
        /// </summary>
        public event Action<CityArchetype, int> OnArchetypeChanged;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            if (deskAnalyzer == null)
            {
                deskAnalyzer = FindFirstObjectByType<DeskAnalyzer>();
            }

            if (deskAnalyzer != null)
            {
                deskAnalyzer.OnPersonalityVectorChanged += EvaluateArchetype;
                EvaluateArchetype(); // Initial evaluation
            }
        }

        private void OnDestroy()
        {
            if (deskAnalyzer != null)
            {
                deskAnalyzer.OnPersonalityVectorChanged -= EvaluateArchetype;
            }
        }

        /// <summary>
        /// Manually forces a specific city archetype and generates a new random seed.
        /// </summary>
        public void ForceArchetype(CityArchetype archetype)
        {
            activeArchetype = archetype;
            int seed = UnityEngine.Random.Range(0, 100000);
            Debug.Log($"[CityArchetypeSelector] Forcing Archetype: {activeArchetype} (Seed: {seed})");
            OnArchetypeChanged?.Invoke(activeArchetype, seed);
        }

        /// <summary>
        /// Evaluates the active archetype based on DeskAnalyzer vector scores.
        /// </summary>
        public void EvaluateArchetype()
        {
            if (deskAnalyzer == null) return;

            CityArchetype newArchetype = ClassifySpace(deskAnalyzer.Clutter, deskAnalyzer.Flatness, deskAnalyzer.Activity);

            // Only notify if archetype changes
            if (newArchetype != activeArchetype)
            {
                activeArchetype = newArchetype;
                int seed = UnityEngine.Random.Range(0, 100000);
                Debug.Log($"[CityArchetypeSelector] Archetype changed to: {activeArchetype} (Seed: {seed})");
                OnArchetypeChanged?.Invoke(activeArchetype, seed);
            }
        }

        /// <summary>
        /// Classifies the space into one of the 4 city archetypes based on weighted scoring.
        /// </summary>
        public CityArchetype ClassifySpace(float clutter, float flatness, float activity)
        {
            float cScore = clutter * chaosWeight;
            float fScore = flatness * minimalWeight;
            float aScore = activity * dynamicWeight;

            CityArchetype selectedArchetype = CityArchetype.SilentRuinsCity;
            float highestScore = silentRuinsThreshold;

            if (cScore > highestScore)
            {
                highestScore = cScore;
                selectedArchetype = CityArchetype.ChaosNeonDistrict;
            }

            if (fScore > highestScore)
            {
                highestScore = fScore;
                selectedArchetype = CityArchetype.MinimalHarmonyCity;
            }

            if (aScore > highestScore)
            {
                highestScore = aScore;
                selectedArchetype = CityArchetype.DynamicFlowCity;
            }

            return selectedArchetype;
        }
    }
}
