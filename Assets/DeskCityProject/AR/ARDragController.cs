using System.Collections.Generic;
using UnityEngine;
#if AR_FOUNDATION_PRESENT
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#endif

namespace DeskCity.AR
{
    /// <summary>
    /// Handles user touch/drag input to translate, rotate, and scale the City's root object (CityAnchor).
    /// - One-finger drag: Translate diorama along scanned AR plane (disabled when ARWorldAnchorPlacer handles placement).
    /// - Two-finger pinch: Scale diorama.
    /// - Two-finger twist: Rotate diorama.
    /// </summary>
    public class ARDragController : MonoBehaviour
    {
        [Header("Target References")]
        [Tooltip("The root transform of the city (CityAnchor) that will be modified.")]
        [SerializeField] private Transform cityAnchor;

        [Header("Movement Settings")]
        [Tooltip("Smooth time for the position damping (SmoothDamp).")]
        [SerializeField] private float smoothTime = 0.1f;
        [Tooltip("Maximum movement speed.")]
        [SerializeField] private float maxSpeed = 10f;

        [Header("Scale & Rotation Settings")]
        [Tooltip("Minimum scale factor.")]
        [SerializeField] private float minScale = 0.05f;
        [Tooltip("Maximum scale factor.")]
        [SerializeField] private float maxScale = 5.0f;
        [Tooltip("Sensitivity of the pinch zoom gesture.")]
        [SerializeField] private float scaleSensitivity = 0.005f;

        [Header("AR Layer / Raycast Settings")]
        [Tooltip("Layer mask for the desk/plane when using standard physics raycast fallback in the Editor.")]
        [SerializeField] private LayerMask planeLayerMask;

        [Header("Compatibility")]
        [Tooltip("When true, drag translation is forcibly disabled regardless of ARWorldAnchorPlacer.")]
        [SerializeField] private bool forceDisable = false;

        // Internals for position tracking and damping
        private Vector3 targetPosition;
        private Vector3 currentVelocity;
        private bool isDragging = false;
        private Vector3 dragOffset;
        private bool _autoDisabled = false;

#if AR_FOUNDATION_PRESENT
        private ARRaycastManager arRaycastManager;
        private static List<ARRaycastHit> s_Hits = new List<ARRaycastHit>();
#endif

        private void Awake()
        {
            if (cityAnchor == null)
            {
                cityAnchor = this.transform;
            }

            targetPosition = cityAnchor.position;

#if AR_FOUNDATION_PRESENT
            arRaycastManager = FindFirstObjectByType<ARRaycastManager>();
#endif

            // Auto-disable translation drag if ARWorldAnchorPlacer is present — it takes over placement.
            if (FindFirstObjectByType<ARWorldAnchorPlacer>() != null)
            {
                _autoDisabled = true;
                Debug.Log("[ARDragController] ARWorldAnchorPlacer detected — translate drag disabled. Rotate and scale remain enabled.");
            }
        }

        private void Update()
        {
            // Always process scale and rotation (useful even when anchored)
            HandleScaleAndRotation();

            // Handle translation dragging if allowed
            if (!_autoDisabled && !forceDisable)
            {
                HandleTranslationInput();
                UpdatePosition();
            }
        }

        /// <summary>
        /// Captures touch and keyboard/mouse input for scaling and rotation.
        /// </summary>
        private void HandleScaleAndRotation()
        {
            // Two-finger gestures on mobile
            if (Input.touchCount == 2)
            {
                Touch t0 = Input.GetTouch(0);
                Touch t1 = Input.GetTouch(1);

                if (t0.phase == TouchPhase.Moved || t1.phase == TouchPhase.Moved)
                {
                    // 1. Pinch to Zoom (Scale)
                    Vector2 prevTouch0Pos = t0.position - t0.deltaPosition;
                    Vector2 prevTouch1Pos = t1.position - t1.deltaPosition;

                    float prevTouchDeltaMag = (prevTouch0Pos - prevTouch1Pos).magnitude;
                    float touchDeltaMag = (t0.position - t1.position).magnitude;

                    float deltaDistance = touchDeltaMag - prevTouchDeltaMag;
                    
                    Vector3 newScale = cityAnchor.localScale + Vector3.one * (deltaDistance * scaleSensitivity);
                    newScale.x = Mathf.Clamp(newScale.x, minScale, maxScale);
                    newScale.y = Mathf.Clamp(newScale.y, minScale, maxScale);
                    newScale.z = Mathf.Clamp(newScale.z, minScale, maxScale);
                    cityAnchor.localScale = newScale;

                    // 2. Twist to Rotate
                    Vector2 prevDir = prevTouch0Pos - prevTouch1Pos;
                    Vector2 currDir = t0.position - t1.position;

                    if (prevDir.sqrMagnitude > 0.001f && currDir.sqrMagnitude > 0.001f)
                    {
                        float angle = Vector2.SignedAngle(prevDir, currDir);
                        cityAnchor.Rotate(Vector3.up, -angle, Space.World);
                    }
                }
                isDragging = false; // Lock out translation while multi-touching
            }
            // Mouse/keyboard fallbacks in the Editor
#if UNITY_EDITOR || UNITY_STANDALONE
            else
            {
                float scroll = Input.GetAxis("Mouse ScrollWheel");
                if (scroll != 0)
                {
                    if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    {
                        // Shift + Scroll: Scale (Zoom)
                        Vector3 newScale = cityAnchor.localScale + Vector3.one * (scroll * 1.5f);
                        newScale.x = Mathf.Clamp(newScale.x, minScale, maxScale);
                        newScale.y = Mathf.Clamp(newScale.y, minScale, maxScale);
                        newScale.z = Mathf.Clamp(newScale.z, minScale, maxScale);
                        cityAnchor.localScale = newScale;
                    }
                    else
                    {
                        // Scroll: Rotate
                        cityAnchor.Rotate(Vector3.up, scroll * 300f, Space.World);
                    }
                }
            }
#endif
        }

        /// <summary>
        /// Captures touch input or mouse fallbacks for translation.
        /// </summary>
        private void HandleTranslationInput()
        {
            if (Input.touchCount == 1)
            {
                Touch touch = Input.GetTouch(0);

                if (touch.phase == TouchPhase.Began)
                {
                    StartDrag(touch.position);
                }
                else if (touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary)
                {
                    if (isDragging)
                    {
                        ContinueDrag(touch.position);
                    }
                }
                else if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    EndDrag();
                }
            }
            // Mouse fallback for Editor testing
            else if (Input.touchCount == 0)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    StartDrag(Input.mousePosition);
                }
                else if (Input.GetMouseButton(0))
                {
                    if (isDragging)
                    {
                        ContinueDrag(Input.mousePosition);
                    }
                }
                else if (Input.GetMouseButtonUp(0))
                {
                    EndDrag();
                }
            }
        }

        private void StartDrag(Vector2 screenPosition)
        {
            Vector3 hitPoint;
            if (TryGetPlaneHitPoint(screenPosition, out hitPoint))
            {
                isDragging = true;
                dragOffset = cityAnchor.position - hitPoint;
                dragOffset.y = cityAnchor.position.y - hitPoint.y;
                targetPosition = hitPoint + dragOffset;
            }
        }

        private void ContinueDrag(Vector2 screenPosition)
        {
            Vector3 hitPoint;
            if (TryGetPlaneHitPoint(screenPosition, out hitPoint))
            {
                targetPosition = hitPoint + dragOffset;
            }
        }

        private void EndDrag()
        {
            isDragging = false;
        }

        private void UpdatePosition()
        {
            cityAnchor.position = Vector3.SmoothDamp(
                cityAnchor.position,
                targetPosition,
                ref currentVelocity,
                smoothTime,
                maxSpeed,
                Time.deltaTime
            );
        }

        private bool TryGetPlaneHitPoint(Vector2 screenPosition, out Vector3 hitPoint)
        {
            hitPoint = Vector3.zero;

#if AR_FOUNDATION_PRESENT
            if (arRaycastManager != null)
            {
                if (arRaycastManager.Raycast(screenPosition, s_Hits, TrackableType.PlaneWithinPolygon))
                {
                    hitPoint = s_Hits[0].pose.position;
                    return true;
                }
            }
#endif

            if (Camera.main != null)
            {
                Ray ray = Camera.main.ScreenPointToRay(screenPosition);
                RaycastHit hit;

                if (planeLayerMask != 0)
                {
                    if (Physics.Raycast(ray, out hit, 100f, planeLayerMask))
                    {
                        hitPoint = hit.point;
                        return true;
                    }
                }
                else
                {
                    Plane plane = new Plane(Vector3.up, Vector3.zero);
                    float enter;
                    if (plane.Raycast(ray, out enter))
                    {
                        hitPoint = ray.GetPoint(enter);
                        return true;
                    }
                }
            }

            return false;
        }
    }
}

