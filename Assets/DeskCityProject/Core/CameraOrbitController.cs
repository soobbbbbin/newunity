using UnityEngine;

namespace DeskCity.Core
{
    /// <summary>
    /// Provides smooth camera controls for a simulated AR experience.
    /// Supports right-click/touch drag orbiting around the city diorama,
    /// mouse scroll zooming, and a dynamic mouse-parallax holographic effect.
    ///
    /// In AR mode (isARMode = true), virtual orbit is disabled — the real device
    /// camera handles all viewpoint changes as the user physically walks around.
    /// </summary>
    public class CameraOrbitController : MonoBehaviour
    {
        [Header("Target settings")]
        [Tooltip("The focus point of the camera. If null, tries to find CityManager.")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 targetOffset = Vector3.zero;

        [Header("Orbit Controls")]
        [SerializeField] private float orbitSpeed = 120.0f;
        [SerializeField] private float zoomSpeed = 5.0f;
        [SerializeField] private float minDistance = 2.0f;
        [SerializeField] private float maxDistance = 15.0f;
        
        [Header("Limits")]
        [SerializeField] private float minPitch = 10.0f;
        [SerializeField] private float maxPitch = 80.0f;

        [Header("Smoothness")]
        [SerializeField] private float smoothTime = 0.15f;

        [Header("AR Mode")]
        [Tooltip("Enable this on a real AR device. Disables virtual orbit — the physical device camera takes over.")]
        [SerializeField] private bool isARMode = false;

        [Header("AR Parallax Effect (Hologram Look)")]
        [Tooltip("Strength of the camera tilt offset based on mouse position/movement.")]
        [SerializeField] private float parallaxStrength = 0.8f;
        [Tooltip("How fast the parallax adapts to mouse movement.")]
        [SerializeField] private float parallaxDamping = 5.0f;

        private float currentYaw = 0.0f;
        private float currentPitch = 45.0f;
        private float currentDistance = 6.0f;

        private float targetYaw = 0.0f;
        private float targetPitch = 45.0f;
        private float targetDistance = 6.0f;

        private float yawVelocity = 0.0f;
        private float pitchVelocity = 0.0f;
        private float distanceVelocity = 0.0f;

        private Vector2 parallaxOffset = Vector2.zero;
        private Vector2 targetParallaxOffset = Vector2.zero;

        private void Start()
        {
            if (target == null)
            {
                var generator = FindFirstObjectByType<CityProceduralGenerator>();
                if (generator != null)
                {
                    target = generator.transform;
                }
            }

            // Initialize angles based on current camera orientation relative to target
            if (target != null)
            {
                Vector3 direction = transform.position - target.position;
                targetDistance = direction.magnitude;
                currentDistance = targetDistance;

                Vector3 angles = transform.eulerAngles;
                targetYaw = angles.y;
                currentYaw = targetYaw;
                targetPitch = angles.x;
                currentPitch = targetPitch;
            }
        }

        private void Update()
        {
            // In AR mode the real device camera is the viewpoint — skip virtual controls
            if (isARMode) return;

            HandleInput();
            CalculateParallax();
        }

        private void LateUpdate()
        {
            // Also skip applying virtual camera transform in AR mode
            if (isARMode) return;

            ApplyCameraTransform();
        }

        private void HandleInput()
        {
            // Right-click drag to orbit
            if (Input.GetMouseButton(1))
            {
                targetYaw += Input.GetAxis("Mouse X") * orbitSpeed * Time.deltaTime * 50f;
                targetPitch -= Input.GetAxis("Mouse Y") * orbitSpeed * Time.deltaTime * 50f;
                targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
            }

            // Scroll wheel to zoom
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetDistance -= scroll * zoomSpeed;
                targetDistance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
            }
        }

        private void CalculateParallax()
        {
            // Parallax based on normalized mouse screen position (-1.0 to 1.0)
            Vector2 mousePosNormalized = new Vector2(
                (Input.mousePosition.x / Screen.width) * 2f - 1f,
                (Input.mousePosition.y / Screen.height) * 2f - 1f
            );

            // Set target offset
            targetParallaxOffset.x = mousePosNormalized.x * parallaxStrength;
            targetParallaxOffset.y = mousePosNormalized.y * parallaxStrength;

            // Interpolate smoothly
            parallaxOffset = Vector2.Lerp(parallaxOffset, targetParallaxOffset, Time.deltaTime * parallaxDamping);
        }

        private void ApplyCameraTransform()
        {
            if (target == null) return;

            // Damping angles and distance
            currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVelocity, smoothTime);
            currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVelocity, smoothTime);
            currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref distanceVelocity, smoothTime);

            // Add parallax offset to the active orbit rotation angles
            float finalYaw = currentYaw + parallaxOffset.x * 10f;
            float finalPitch = currentPitch - parallaxOffset.y * 10f;
            finalPitch = Mathf.Clamp(finalPitch, minPitch, maxPitch);

            // Calculate rotation and position
            Quaternion rotation = Quaternion.Euler(finalPitch, finalYaw, 0);
            Vector3 focusPoint = target.position + targetOffset;
            Vector3 position = focusPoint - (rotation * Vector3.forward * currentDistance);

            // Apply to transform
            transform.rotation = rotation;
            transform.position = position;
        }
    }
}
