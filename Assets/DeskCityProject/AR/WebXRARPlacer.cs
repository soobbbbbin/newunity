using System.Collections;
using UnityEngine;
using DeskCity.Effects;
using DeskCity.Core;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace DeskCity.AR
{
    /// <summary>
    /// Web AR world-anchor placer powered by the browser's WebXR Device API.
    /// Supports one-finger dragging (on the plane) and two-finger twist rotation (Y-axis).
    /// </summary>
    [AddComponentMenu("DeskCity/WebXR AR Placer")]
    public class WebXRARPlacer : MonoBehaviour
    {
        // ── State ─────────────────────────────────────────────────────────────
        public enum PlacementState { Scanning, Placing, Placed }
        public PlacementState State { get; private set; } = PlacementState.Scanning;
        public bool IsPlaced => State == PlacementState.Placed;

        // ── Inspector ─────────────────────────────────────────────────────────
        [Header("City Reference")]
        [Tooltip("Root transform of the city diorama (CityAnchor).")]
        [SerializeField] private Transform cityAnchor;

        [Header("Placement Indicator")]
        [Tooltip("Ring GameObject shown on the detected surface.")]
        [SerializeField] private GameObject placementIndicator;
        [SerializeField] private Color colorSearching = new Color(1f, 0.3f, 0.2f, 0.8f);
        [SerializeField] private Color colorReady     = new Color(0.2f, 1f, 0.6f, 0.8f);

        [Header("Interaction")]
        [Tooltip("Seconds to hold before entering re-placement mode.")]
        [SerializeField] private float holdToResetDuration = 1.5f;
        [Tooltip("Duration of the snap-to-place animation.")]
        [SerializeField] private float snapDuration = 0.35f;

        // ── Private state ──────────────────────────────────────────────────────
        private bool       _surfaceFound = false;
        private Vector3    _surfacePos   = Vector3.zero;
        private Quaternion _surfaceRot   = Quaternion.identity;
        private float      _holdTimer    = 0f;
        private bool       _isHolding    = false;
        private Coroutine  _snapRoutine;
        private Renderer   _indicatorRenderer;
        private MaterialPropertyBlock _mpb;

        // Interaction state
        private bool       _isDragging   = false;
        private Plane      _dragPlane;
        private Vector3    _dragOffset;

        // ── WebXR JS Imports (WebGL only) ─────────────────────────────────────
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WebXR_StartARSession();
        [DllImport("__Internal")] private static extern void WebXR_StopARSession();
        [DllImport("__Internal")] private static extern void WebXR_SetStatus(string message);
#else
        private static void WebXR_StartARSession() {}
        private static void WebXR_StopARSession() {}
        private static void WebXR_SetStatus(string message)
        {
            Debug.Log("[WebXR AR Placer] SetStatus: " + message);
        }
#endif

        // ── Unity Lifecycle ───────────────────────────────────────────────────
        private void Awake()
        {
            if (cityAnchor == null)
                cityAnchor = transform;

            if (placementIndicator != null)
            {
                _indicatorRenderer = placementIndicator.GetComponentInChildren<Renderer>();
                _mpb = new MaterialPropertyBlock();
            }

            SetCityVisible(false);
            SetIndicatorActive(false);
        }

        private void Start()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            // Editor mode: immediately go to placing, surface always found at y=0
            _surfaceFound = true;
            State = PlacementState.Placing;
            SetCityVisible(true);
            SetIndicatorActive(true);
            WebXR_SetStatus("SURFACE FOUND! TAP TO PRINT");

            // Enable CameraOrbitController in the Editor for viewport preview controls
            var orbit = Camera.main != null ? Camera.main.GetComponent<CameraOrbitController>() : null;
            if (orbit != null)
            {
                orbit.enabled = true;
                orbit.isARMode = false;
            }

            Debug.Log("[WebXRARPlacer] EDITOR mode — click on viewport to place city. Orbit controls enabled (Right-click drag).");
#else
            // WebGL WebXR mode: set isARMode = true on CameraOrbitController by default
            var orbit = Camera.main != null ? Camera.main.GetComponent<CameraOrbitController>() : null;
            if (orbit != null)
            {
                orbit.isARMode = true;
            }
#endif
        }

        private void Update()
        {
            UpdateSurfaceIndicator();
            HandleInput();
        }

        // ── JavaScript → Unity Messages ───────────────────────────────────────
        /// <summary>Called by DeskCityWebXR.jslib with hit-test pose "x,y,z,rx,ry,rz,rw".</summary>
        public void OnWebXRHitTestResult(string poseData)
        {
            if (State == PlacementState.Placed) return;
            string[] p = poseData.Split(',');
            if (p.Length < 7) return;
            if (float.TryParse(p[0], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float px) &&
                float.TryParse(p[1], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float py) &&
                float.TryParse(p[2], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float pz) &&
                float.TryParse(p[3], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float rx) &&
                float.TryParse(p[4], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float ry) &&
                float.TryParse(p[5], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float rz) &&
                float.TryParse(p[6], System.Globalization.NumberStyles.Float,
                               System.Globalization.CultureInfo.InvariantCulture, out float rw))
            {
                _surfacePos   = new Vector3(px, py, pz);
                _surfaceRot   = new Quaternion(rx, ry, rz, rw);
                _surfaceFound = true;
            }
        }

        /// <summary>Called by the HTML "Start AR" button via SendMessage.</summary>
        public void StartARFromJS(string _)
        {
            var orbit = Camera.main != null ? Camera.main.GetComponent<CameraOrbitController>() : null;
            if (orbit != null)
            {
                orbit.isARMode = true;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            WebXR_StartARSession();
#else
            _surfaceFound = true;
            State = PlacementState.Placing;
            SetCityVisible(true);
            SetIndicatorActive(true);
            WebXR_SetStatus("SURFACE FOUND! TAP TO PRINT");
#endif
        }

        /// <summary>Called by DeskCityWebXR.jslib when the XR session ends.</summary>
        public void OnWebXRSessionEnd(string _)
        {
            var orbit = Camera.main != null ? Camera.main.GetComponent<CameraOrbitController>() : null;
            if (orbit != null)
            {
                orbit.isARMode = false;
            }
            Debug.Log("[WebXRARPlacer] WebXR session ended.");
        }

        // ── Surface Indicator ─────────────────────────────────────────────────
        private void UpdateSurfaceIndicator()
        {
            if (State == PlacementState.Placed)
            {
                SetIndicatorActive(false);
                return;
            }

            // Editor: compute surface hit from mouse
#if UNITY_EDITOR || UNITY_STANDALONE
            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float dist))
                {
                    _surfacePos   = ray.GetPoint(dist);
                    _surfaceRot   = Quaternion.identity;
                    _surfaceFound = true;
                }
            }
#endif

            if (!_surfaceFound) 
            { 
                SetIndicatorColor(colorSearching); 
                return; 
            }

            // Transition Scanning → Placing once surface is found
            if (State == PlacementState.Scanning)
            {
                State = PlacementState.Placing;
                SetCityVisible(true);
                SetIndicatorActive(true);
                WebXR_SetStatus("SURFACE FOUND! TAP TO PRINT");
            }

            // Track indicator and city preview to surface
            if (placementIndicator != null)
                placementIndicator.transform.SetPositionAndRotation(_surfacePos, _surfaceRot);

            cityAnchor.SetPositionAndRotation(_surfacePos, _surfaceRot);

            // Pulse animation
            float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.06f;
            if (placementIndicator != null)
                placementIndicator.transform.localScale = Vector3.one * pulse;

            SetIndicatorColor(colorReady);
        }

        // ── Input ─────────────────────────────────────────────────────────────
        private void HandleInput()
        {
            if (State == PlacementState.Placed)
            {
                // 1. Two-finger twist rotation (Y-axis)
                if (Input.touchCount == 2)
                {
                    Touch t0 = Input.GetTouch(0);
                    Touch t1 = Input.GetTouch(1);
                    
                    if (t0.phase == TouchPhase.Moved || t1.phase == TouchPhase.Moved)
                    {
                        Vector2 prevDir = (t0.position - t0.deltaPosition) - (t1.position - t1.deltaPosition);
                        Vector2 currDir = t0.position - t1.position;
                        
                        if (prevDir.sqrMagnitude > 0.001f && currDir.sqrMagnitude > 0.001f)
                        {
                            float angle = Vector2.SignedAngle(prevDir, currDir);
                            // Rotate around Y axis in world space
                            cityAnchor.Rotate(Vector3.up, -angle, Space.World);
                        }
                    }
                    _isDragging = false;
                }
                // 2. One-finger drag translation (restricted to X/Z plane)
                else if (Input.touchCount == 1)
                {
                    Touch t = Input.GetTouch(0);
                    if (t.phase == TouchPhase.Began)
                    {
                        Ray ray = Camera.main.ScreenPointToRay(t.position);
                        if (Physics.Raycast(ray, out RaycastHit hit))
                        {
                            if (hit.transform.IsChildOf(cityAnchor) || hit.transform == cityAnchor)
                            {
                                _isDragging = true;
                                _dragPlane = new Plane(Vector3.up, cityAnchor.position);
                                if (_dragPlane.Raycast(ray, out float enter))
                                {
                                    _dragOffset = cityAnchor.position - ray.GetPoint(enter);
                                }
                            }
                        }
                    }
                    else if (t.phase == TouchPhase.Moved && _isDragging)
                    {
                        Ray ray = Camera.main.ScreenPointToRay(t.position);
                        if (_dragPlane.Raycast(ray, out float enter))
                        {
                            Vector3 newPos = ray.GetPoint(enter) + _dragOffset;
                            newPos.y = cityAnchor.position.y; // Lock to the current ground height
                            cityAnchor.position = newPos;
                        }
                    }
                    else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                    {
                        _isDragging = false;
                    }
                }
                // Editor mouse fallbacks
#if UNITY_EDITOR || UNITY_STANDALONE
                else
                {
                    if (Input.GetMouseButtonDown(0))
                    {
                        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                        if (Physics.Raycast(ray, out RaycastHit hit))
                        {
                            if (hit.transform.IsChildOf(cityAnchor) || hit.transform == cityAnchor)
                            {
                                _isDragging = true;
                                _dragPlane = new Plane(Vector3.up, cityAnchor.position);
                                if (_dragPlane.Raycast(ray, out float enter))
                                {
                                    _dragOffset = cityAnchor.position - ray.GetPoint(enter);
                                }
                            }
                        }
                    }
                    else if (Input.GetMouseButton(0) && _isDragging)
                    {
                        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
                        if (_dragPlane.Raycast(ray, out float enter))
                        {
                            Vector3 newPos = ray.GetPoint(enter) + _dragOffset;
                            newPos.y = cityAnchor.position.y;
                            cityAnchor.position = newPos;
                        }
                    }
                    else if (Input.GetMouseButtonUp(0))
                    {
                        _isDragging = false;
                    }

                    // Rotate using mouse wheel in editor
                    float scroll = Input.GetAxis("Mouse ScrollWheel");
                    if (scroll != 0)
                    {
                        cityAnchor.Rotate(Vector3.up, scroll * 300f, Space.World);
                    }
                }
#endif
                return;
            }

            // Placement Input (before Placed)
            bool down = false;
#if UNITY_EDITOR || UNITY_STANDALONE
            down = Input.GetMouseButtonDown(0);
#else
            if (Input.touchCount > 0)
            {
                down = Input.GetTouch(0).phase == TouchPhase.Began;
            }
#endif

            if (State == PlacementState.Placing && down && _surfaceFound)
                CommitPlacement(_surfacePos, _surfaceRot);
        }

        // ── Placement ─────────────────────────────────────────────────────────
        private void CommitPlacement(Vector3 pos, Quaternion rot)
        {
            if (_snapRoutine != null) StopCoroutine(_snapRoutine);
            _snapRoutine = StartCoroutine(SnapTo(pos, rot));

            // Ensure the city is detached from the camera or any other moving parent to remain fully world-locked
            cityAnchor.SetParent(null, true);

            State = PlacementState.Placed;
            SetIndicatorActive(false);
            
            // Trigger C# printing animation
            var generator = cityAnchor.GetComponent<CityProceduralGenerator>();
            if (generator != null)
            {
                generator.StartPrinting();
            }
            
            TriggerBuildEffects();

            Debug.Log($"[WebXRARPlacer] City PLACED at {pos} — fixed in world space.");

#if UNITY_WEBGL && !UNITY_EDITOR
            Application.ExternalCall("window.onCityPlaced");
#endif
        }

        private IEnumerator SnapTo(Vector3 targetPos, Quaternion targetRot)
        {
            var startPos = cityAnchor.position;
            var startRot = cityAnchor.rotation;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / Mathf.Max(snapDuration, 0.01f);
                float s = Mathf.SmoothStep(0f, 1f, t);
                cityAnchor.position = Vector3.Lerp(startPos, targetPos, s);
                cityAnchor.rotation = Quaternion.Slerp(startRot, targetRot, s);
                yield return null;
            }
            cityAnchor.SetPositionAndRotation(targetPos, targetRot);
        }

        /// <summary>Reset to scanning state so user can pick a new location.</summary>
        public void ResetPlacement()
        {
            State = PlacementState.Scanning;
            _surfaceFound = false;
            SetCityVisible(false);
            SetIndicatorActive(true);
            WebXR_SetStatus("SCANNING ENVIRONMENT...");
            Debug.Log("[WebXRARPlacer] Placement reset. Scanning...");
        }

        // ── Helpers ───────────────────────────────────────────────────────────
        private void SetCityVisible(bool v)
        {
            if (cityAnchor != null) cityAnchor.gameObject.SetActive(v);
        }

        private void SetIndicatorActive(bool v)
        {
            if (placementIndicator != null) placementIndicator.SetActive(v);
        }

        private void SetIndicatorColor(Color c)
        {
            if (_indicatorRenderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _indicatorRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor("_BaseColor", c);
            _mpb.SetColor("_Color",     c);
            _indicatorRenderer.SetPropertyBlock(_mpb);
        }

        private void TriggerBuildEffects()
        {
            if (cityAnchor == null) return;
            foreach (var fx in cityAnchor.GetComponentsInChildren<DigitalBuildEffect>(true))
                fx.StartBuildTransition();
        }
    }
}
