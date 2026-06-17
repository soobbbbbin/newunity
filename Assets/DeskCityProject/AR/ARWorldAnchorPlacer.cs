using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using DeskCity.Effects;
using DeskCity.Core;
#if AR_FOUNDATION_PRESENT
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#endif

namespace DeskCity.AR
{
    /// <summary>
    /// Places the city diorama at a real-world position in AR and locks it there using ARAnchor.
    /// The user taps once to place the city → it becomes fixed in world space.
    /// Walking around the city gives the feel of viewing a real outdoor exhibit.
    ///
    /// Controls:
    ///   - Tap         : Place city at the scanned AR plane point (first time or after reset)
    ///   - Hold 1.5s   : Enter re-placement mode (city follows cursor again until tapped)
    ///
    /// Editor fallback (no AR device):
    ///   - Click       : Place city on mathematical y=0 plane
    ///   - Hold 1.5s   : Reset and re-place
    /// </summary>
    public class ARWorldAnchorPlacer : MonoBehaviour
    {
        // ─── State Machine ────────────────────────────────────────────────────────
        public enum PlacementState
        {
            Scanning,   // Searching for a surface — placement indicator shown
            Placing,    // Surface found, city preview follows pointer, waiting for tap
            Placed      // City is locked in world space via ARAnchor
        }

        // ─── Inspector ────────────────────────────────────────────────────────────
        [Header("City References")]
        [Tooltip("Root transform of the city diorama (CityAnchor GameObject).")]
        [SerializeField] private Transform cityAnchor;

        [Header("Placement Indicator")]
        [Tooltip("GameObject shown on the surface before placement (ring/reticle mesh).")]
        [SerializeField] private GameObject placementIndicator;
        [Tooltip("Color of the indicator when no surface is found.")]
        [SerializeField] private Color indicatorColorSearching = new Color(1f, 0.3f, 0.2f, 0.8f);
        [Tooltip("Color of the indicator when a surface is found and ready to place.")]
        [SerializeField] private Color indicatorColorReady    = new Color(0.2f, 1f, 0.6f, 0.8f);

        [Header("Re-Placement")]
        [Tooltip("Hold duration in seconds to trigger re-placement mode.")]
        [SerializeField] private float holdDurationToReset = 1.5f;

        [Header("Placement Animation")]
        [Tooltip("Duration of the smooth snap-to-position lerp when placing.")]
        [SerializeField] private float snapDuration = 0.35f;

        // ─── Runtime State ───────────────────────────────────────────────────────
        public PlacementState State { get; private set; } = PlacementState.Scanning;

        private Vector3    _indicatorPosition;
        private Quaternion _indicatorRotation;
        private bool       _surfaceFound = false;

        private float      _holdTimer    = 0f;
        private bool       _isHolding    = false;
        private Coroutine  _snapCoroutine;

        private Renderer   _indicatorRenderer;
        private MaterialPropertyBlock _indicatorMPB;

#if AR_FOUNDATION_PRESENT
        private ARRaycastManager  _arRaycastManager;
        private ARAnchorManager   _arAnchorManager;
        private ARAnchor          _placedAnchor;
        private static readonly List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();
#endif

        // ─── Unity Lifecycle ─────────────────────────────────────────────────────
        private void Awake()
        {
            if (cityAnchor == null)
                cityAnchor = transform;

#if AR_FOUNDATION_PRESENT
            _arRaycastManager = FindFirstObjectByType<ARRaycastManager>();
            _arAnchorManager  = FindFirstObjectByType<ARAnchorManager>();
#endif

            // Cache indicator renderer for colour changes
            if (placementIndicator != null)
            {
                _indicatorRenderer = placementIndicator.GetComponentInChildren<Renderer>();
                _indicatorMPB = new MaterialPropertyBlock();
            }

            // Hide city until placed
            SetCityVisible(false);
            SetIndicatorActive(true);
        }

        private void Start()
        {
            // Set isARMode = true on CameraOrbitController in real AR device
            var orbit = Camera.main != null ? Camera.main.GetComponent<CameraOrbitController>() : null;
            if (orbit != null)
            {
#if UNITY_EDITOR || UNITY_STANDALONE
                orbit.isARMode = false;
#else
                orbit.isARMode = true;
#endif
            }
        }

        private void Update()
        {
            UpdateIndicator();
            HandleInput();
        }

        // ─── Indicator ───────────────────────────────────────────────────────────
        private void UpdateIndicator()
        {
            if (State == PlacementState.Placed)
            {
                SetIndicatorActive(false);
                return;
            }

            // Use screen-center for indicator raycast (feels more natural on mobile)
            Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

            _surfaceFound = TryGetHitPoint(screenCenter, out _indicatorPosition, out _indicatorRotation);

            if (placementIndicator != null)
            {
                SetIndicatorActive(true);

                if (_surfaceFound)
                {
                    placementIndicator.transform.SetPositionAndRotation(_indicatorPosition, _indicatorRotation);
                    SetIndicatorColor(indicatorColorReady);

                    // In Placing state keep city preview tracking the indicator
                    if (State == PlacementState.Placing)
                        cityAnchor.SetPositionAndRotation(_indicatorPosition, _indicatorRotation);
                }
                else
                {
                    // Keep indicator at last known position, show "searching" colour
                    SetIndicatorColor(indicatorColorSearching);
                }

                // Pulse scale animation on indicator
                float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.06f;
                placementIndicator.transform.localScale = Vector3.one * pulse;
            }

            // Transition: once surface found, move to Placing so user can see preview
            if (State == PlacementState.Scanning && _surfaceFound)
            {
                State = PlacementState.Placing;
                SetCityVisible(true);
            }
        }

        // ─── Input Handling ──────────────────────────────────────────────────────
        private void HandleInput()
        {
            bool touchDown  = false;
            bool touchUp    = false;
            bool touchHeld  = false;

#if UNITY_EDITOR || UNITY_STANDALONE
            touchDown = Input.GetMouseButtonDown(0);
            touchUp   = Input.GetMouseButtonUp(0);
            touchHeld = Input.GetMouseButton(0);
#else
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                touchDown = t.phase == TouchPhase.Began;
                touchUp   = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                touchHeld = t.phase == TouchPhase.Stationary || t.phase == TouchPhase.Moved;
            }
#endif

            // ── Hold-to-reset (works in Placed state) ──────────────────────────
            if (State == PlacementState.Placed)
            {
                if (touchDown)
                {
                    _isHolding = true;
                    _holdTimer = 0f;
                }
                if (_isHolding && touchHeld)
                {
                    _holdTimer += Time.deltaTime;
                    if (_holdTimer >= holdDurationToReset)
                    {
                        ResetPlacement();
                        _isHolding = false;
                    }
                }
                if (touchUp)
                {
                    _isHolding = false;
                    _holdTimer = 0f;
                }
                return; // No further input processing while placed
            }

            // ── Tap to place ───────────────────────────────────────────────────
            if (State == PlacementState.Placing && touchDown && _surfaceFound)
            {
                PlaceCity(_indicatorPosition, _indicatorRotation);
            }
        }

        // ─── Placement ───────────────────────────────────────────────────────────
        /// <summary>
        /// Locks the city at the given world position/rotation using ARAnchor (if available).
        /// </summary>
        private async void PlaceCity(Vector3 position, Quaternion rotation)
        {
            if (_snapCoroutine != null) StopCoroutine(_snapCoroutine);
            _snapCoroutine = StartCoroutine(SnapToPosition(position, rotation));

            // Attach ARAnchor to keep it fixed in real-world space
#if AR_FOUNDATION_PRESENT
            // Remove previous anchor if any
            if (_placedAnchor != null)
            {
                if (_arAnchorManager != null)
                    _arAnchorManager.TryRemoveAnchor(_placedAnchor);
                _placedAnchor = null;
            }

            if (_arAnchorManager != null)
            {
                Pose pose = new Pose(position, rotation);
                var result = await _arAnchorManager.TryAddAnchorAsync(pose);
                if (result.status.IsSuccess())
                {
                    _placedAnchor = result.value;

                    // Parent city to the anchor so it moves with drift correction
                    if (_placedAnchor != null)
                        cityAnchor.SetParent(_placedAnchor.transform, true);
                }
                else
                {
                    Debug.LogError($"[ARWorldAnchorPlacer] Failed to create ARAnchor: {result.status}");
                    cityAnchor.SetParent(null, true); // Fallback: Detach to root to prevent camera-following
                }
            }
            else
            {
                cityAnchor.SetParent(null, true); // Fallback: Detach to root
            }
#else
            cityAnchor.SetParent(null, true); // Fallback: Detach to root
#endif

            State = PlacementState.Placed;
            SetIndicatorActive(false);

            // Trigger C# printing animation on the city generator
            var generator = cityAnchor.GetComponent<CityProceduralGenerator>();
            if (generator != null)
            {
                generator.StartPrinting();
            }

            // Trigger the 3D printing build-up effect on all buildings
            TriggerBuildEffects();

            Debug.Log($"[ARWorldAnchorPlacer] City placed at {position}. State → Placed.");
        }

        /// <summary>
        /// Smoothly snaps the city to the target position over snapDuration seconds.
        /// </summary>
        private IEnumerator SnapToPosition(Vector3 targetPos, Quaternion targetRot)
        {
            Vector3    startPos = cityAnchor.position;
            Quaternion startRot = cityAnchor.rotation;
            float elapsed = 0f;

            while (elapsed < snapDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / snapDuration);
                cityAnchor.position = Vector3.Lerp(startPos, targetPos, t);
                cityAnchor.rotation = Quaternion.Slerp(startRot, targetRot, t);
                yield return null;
            }

            cityAnchor.position = targetPos;
            cityAnchor.rotation = targetRot;
        }

        /// <summary>
        /// Resets the placement so the user can choose a new location.
        /// </summary>
        public void ResetPlacement()
        {
#if AR_FOUNDATION_PRESENT
            if (_placedAnchor != null)
            {
                cityAnchor.SetParent(null, true);   // Detach from anchor first
                if (_arAnchorManager != null)
                    _arAnchorManager.TryRemoveAnchor(_placedAnchor);
                _placedAnchor = null;
            }
#endif
            State = PlacementState.Scanning;
            SetCityVisible(false);
            SetIndicatorActive(true);
            _surfaceFound = false;

            Debug.Log("[ARWorldAnchorPlacer] Placement reset. State → Scanning.");
        }

        // ─── Helpers ─────────────────────────────────────────────────────────────
        private bool TryGetHitPoint(Vector2 screenPos, out Vector3 hitPoint, out Quaternion hitRotation)
        {
            hitPoint    = Vector3.zero;
            hitRotation = Quaternion.identity;

#if AR_FOUNDATION_PRESENT
            if (_arRaycastManager != null)
            {
                if (_arRaycastManager.Raycast(screenPos, s_Hits, TrackableType.PlaneWithinPolygon))
                {
                    hitPoint    = s_Hits[0].pose.position;
                    hitRotation = s_Hits[0].pose.rotation;
                    return true;
                }
            }
#endif

            // Editor / non-AR fallback: intersect ray with y=0 plane
            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(screenPos);
                Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
                if (groundPlane.Raycast(ray, out float enter))
                {
                    hitPoint = ray.GetPoint(enter);
                    // Align rotation to face the camera on the Y axis
                    Vector3 toCam = Camera.main.transform.position - hitPoint;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                        hitRotation = Quaternion.LookRotation(toCam);
                    return true;
                }
            }

            return false;
        }

        private void SetCityVisible(bool visible)
        {
            if (cityAnchor != null)
                cityAnchor.gameObject.SetActive(visible);
        }

        private void SetIndicatorActive(bool active)
        {
            if (placementIndicator != null)
                placementIndicator.SetActive(active);
        }

        private void SetIndicatorColor(Color color)
        {
            if (_indicatorRenderer == null || _indicatorMPB == null) return;
            _indicatorRenderer.GetPropertyBlock(_indicatorMPB);
            _indicatorMPB.SetColor("_BaseColor", color);  // URP Lit shader property
            _indicatorMPB.SetColor("_Color",     color);  // Legacy fallback
            _indicatorRenderer.SetPropertyBlock(_indicatorMPB);
        }

        private void TriggerBuildEffects()
        {
            if (cityAnchor == null) return;
            DigitalBuildEffect[] effects = cityAnchor.GetComponentsInChildren<DigitalBuildEffect>(true);
            foreach (var fx in effects)
                fx.StartBuildTransition();
        }

        // ─── Public API ──────────────────────────────────────────────────────────
        /// <summary>Returns true when the city has been successfully placed and anchored.</summary>
        public bool IsPlaced => State == PlacementState.Placed;
    }
}
