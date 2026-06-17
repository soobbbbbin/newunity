using UnityEngine;
using System;
#if AR_FOUNDATION_PRESENT
using UnityEngine.XR.ARFoundation;
#endif

namespace DeskCity.Core
{
    /// <summary>
    /// Analyzes the physical desk space using ARPlane features.
    /// Extracts Clutter, Flatness, and Activity vectors.
    /// </summary>
    public class DeskAnalyzer : MonoBehaviour
    {
        // Singleton Instance
        public static DeskAnalyzer Instance { get; private set; }

        [Header("Desk Personality Vector")]
        [Range(0f, 1f)] [SerializeField] private float clutter = 0.2f;
        [Range(0f, 1f)] [SerializeField] private float flatness = 0.8f;
        [Range(0f, 1f)] [SerializeField] private float activity = 0.0f;

        [Header("Analysis Settings")]
        [SerializeField] private float maxDensityThreshold = 20.0f;
        [SerializeField] private float activityDecayRate = 0.1f;
        [SerializeField] private float activityIncreaseRate = 0.2f;

        public float Clutter => clutter;
        public float Flatness => flatness;
        public float Activity => activity;

        public event Action OnPersonalityVectorChanged;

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

#if AR_FOUNDATION_PRESENT
        /// <summary>
        /// Analyzes a specific ARPlane and updates Clutter and Flatness.
        /// </summary>
        public void AnalyzePlane(ARPlane plane)
        {
            if (plane == null) return;

            // extents represents half-extents, so actual area is width * height * 4
            float area = plane.extents.x * plane.extents.y * 4.0f;
            int vertexCount = 0;

            if (plane.boundary.IsCreated)
            {
                vertexCount = plane.boundary.Length;
            }

            // Calculate boundary vertex density (vertices per square meter)
            float density = area > 0.001f ? (float)vertexCount / area : 0f;

            // Map density to Clutter (0.0 ~ 1.0)
            clutter = Mathf.Clamp01(density / maxDensityThreshold);
            flatness = 1.0f - clutter;

            Debug.Log($"[DeskAnalyzer] Analyzed Plane: Area={area:F2}, Vertices={vertexCount}, Density={density:F2} -> Clutter={clutter:F2}, Flatness={flatness:F2}");
            OnPersonalityVectorChanged?.Invoke();
        }
#endif

        private void Update()
        {
            // Track touch/drag frequency for activity increase
            bool isInteracting = false;
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                {
                    isInteracting = true;
                }
            }
            else if (Input.GetMouseButton(0))
            {
                // Fallback for Editor testing
                isInteracting = true;
            }

            if (isInteracting)
            {
                activity = Mathf.Min(1.0f, activity + activityIncreaseRate * Time.deltaTime);
                OnPersonalityVectorChanged?.Invoke();
            }
            else if (activity > 0f)
            {
                // Natural decay over time
                activity = Mathf.Max(0f, activity - activityDecayRate * Time.deltaTime);
                OnPersonalityVectorChanged?.Invoke();
            }

            // Debug Input: Press 'C' to manually increase Clutter
            if (Input.GetKeyDown(KeyCode.C))
            {
                clutter = Mathf.Min(1.0f, clutter + 0.1f);
                flatness = 1.0f - clutter;
                Debug.Log($"[Debug] Clutter increased to: {clutter:F2}, Flatness: {flatness:F2}");
                OnPersonalityVectorChanged?.Invoke();
            }
        }

        /// <summary>
        /// Manually triggers an activity increase from external scripts (like ARDragController).
        /// </summary>
        public void RegisterInteraction()
        {
            activity = Mathf.Min(1.0f, activity + 0.05f);
            OnPersonalityVectorChanged?.Invoke();
        }
    }
}
