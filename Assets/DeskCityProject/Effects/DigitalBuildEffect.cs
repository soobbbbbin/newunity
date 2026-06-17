using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DeskCity.Effects
{
    /// <summary>
    /// Controls the 3D printing/dissolve shader parameter (_BuildProgress) over time.
    /// Utilizes MaterialPropertyBlock to prevent instancing unique materials and keep SRP batching intact.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class DigitalBuildEffect : MonoBehaviour
    {
        [Header("Build Settings")]
        [Tooltip("Duration of the 3D printing/dissolve transition in seconds.")]
        [SerializeField] private float buildDuration = 1.5f;

        [Tooltip("Curve controlling the interpolation of build progress.")]
        [SerializeField] private AnimationCurve buildCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        // Cached shader parameter ID
        private static readonly int BuildProgressID = Shader.PropertyToID("_BuildProgress");

        // Cached components
        private List<Renderer> cachedRenderers = new List<Renderer>();
        private MaterialPropertyBlock propertyBlock;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();

            // Find all renderers in this object and its children (handles multi-mesh prefabs)
            GetComponentsInChildren(true, cachedRenderers);
            
            // Set initial state to fully unbuilt (0.0)
            SetProgress(0.0f);
        }

        /// <summary>
        /// Starts the build transition coroutine with an optional start delay.
        /// </summary>
        public void StartBuildTransition(float delay = 0f)
        {
            StopAllCoroutines();
            StartCoroutine(BuildRoutine(delay));
        }

        /// <summary>
        /// Coroutine that smoothly interpolates build progress from 0.0 to 1.0.
        /// </summary>
        private IEnumerator BuildRoutine(float delay)
        {
            // Set initial state to fully unbuilt (0.0)
            SetProgress(0.0f);

            if (delay > 0f)
            {
                yield return new WaitForSeconds(delay);
            }

            float elapsed = 0.0f;
            while (elapsed < buildDuration)
            {
                elapsed += Time.deltaTime;
                float normalizedTime = Mathf.Clamp01(elapsed / buildDuration);
                float progress = buildCurve.Evaluate(normalizedTime);

                SetProgress(progress);
                yield return null;
            }

            // Ensure we hit exactly 1.0 at the end
            SetProgress(1.0f);
        }

        /// <summary>
        /// Updates the MaterialPropertyBlock for all cached renderers.
        /// </summary>
        private void SetProgress(float progress)
        {
            if (cachedRenderers == null || cachedRenderers.Count == 0) return;

            foreach (var renderer in cachedRenderers)
            {
                if (renderer == null) continue;

                // Read current block to preserve other properties if any
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetFloat(BuildProgressID, progress);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
