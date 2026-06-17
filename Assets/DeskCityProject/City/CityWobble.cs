using UnityEngine;

namespace DeskCity.City
{
    /// <summary>
    /// Calculates spring-damper physics based on the drag velocity and acceleration of the city anchor.
    /// Applies a jelly-like tilt, squash, and stretch effect to all child buildings,
    /// scaling the effect dynamically based on each building's height.
    /// </summary>
    public class CityWobble : MonoBehaviour
    {
        [Header("Spring Settings")]
        [Tooltip("Stiffness of the spring. Higher values make it return to center faster.")]
        [SerializeField] private float stiffness = 120.0f;
        [Tooltip("Damping of the spring. Prevents perpetual oscillation.")]
        [SerializeField] private float damping = 8.0f;
        [Tooltip("Sensitivity of the wobble to acceleration.")]
        [SerializeField] private float accelerationSensitivity = 0.08f;
        [Tooltip("Maximum tilt angle in degrees.")]
        [SerializeField] private float maxTiltAngle = 15.0f;
        [Tooltip("Squash and stretch intensity.")]
        [SerializeField] private float squashFactor = 0.2f;

        [Header("Target Properties")]
        [Tooltip("Reference to the parent/anchor that is being dragged. If null, uses this transform.")]
        [SerializeField] private Transform trackAnchor;

        // Position & Velocity tracking
        private Vector3 lastPosition;
        private Vector3 velocity;
        private Vector3 acceleration;

        // Spring physics state
        private Vector2 wobbleAmount = Vector2.zero;
        private Vector2 wobbleVelocity = Vector2.zero;

        private void Start()
        {
            if (trackAnchor == null)
            {
                trackAnchor = transform;
            }
            lastPosition = trackAnchor.position;
        }

        private void Update()
        {
            UpdateSpringPhysics();
        }

        private void LateUpdate()
        {
            ApplyWobbleToBuildings();
        }

        private void UpdateSpringPhysics()
        {
            if (Time.deltaTime <= 0) return;

            Vector3 currentPosition = trackAnchor.position;
            
            // Calculate velocity: v = dx / dt
            Vector3 currentVelocity = (currentPosition - lastPosition) / Time.deltaTime;
            
            // Calculate acceleration: a = dv / dt
            acceleration = (currentVelocity - velocity) / Time.deltaTime;

            velocity = currentVelocity;
            lastPosition = currentPosition;

            // Project acceleration to 2D plane (X/Z)
            Vector2 accel2D = new Vector2(acceleration.x, acceleration.z);

            // Hooke's Law with damping: F = -k*x - c*v
            // External force is opposite to acceleration: F_ext = -a
            Vector2 springForce = -accel2D * accelerationSensitivity - stiffness * wobbleAmount - damping * wobbleVelocity;

            // Update physics state (mass = 1)
            wobbleVelocity += springForce * Time.deltaTime;
            wobbleAmount += wobbleVelocity * Time.deltaTime;

            // Clamp wobble amount to avoid extreme distortions
            wobbleAmount.x = Mathf.Clamp(wobbleAmount.x, -1f, 1f);
            wobbleAmount.y = Mathf.Clamp(wobbleAmount.y, -1f, 1f);
        }

        private void ApplyWobbleToBuildings()
        {
            float wobbleMagnitude = wobbleAmount.magnitude;
            if (wobbleMagnitude < 0.001f) return;

            // Loop through child buildings
            int childCount = transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = transform.GetChild(i);
                
                // Use the height (localScale.y) as a multiplier: taller buildings wobble/tilt more
                float heightMultiplier = child.localScale.y;

                // 1. Tilt calculation (Rotation around X/Z axes)
                // Wobble on X moves it forward/back -> rotate around Z
                // Wobble on Y moves it left/right -> rotate around X
                float angleX = wobbleAmount.y * maxTiltAngle * heightMultiplier;
                float angleZ = -wobbleAmount.x * maxTiltAngle * heightMultiplier;

                // Apply rotation relative to grid space (offset from identity or original layout)
                child.localRotation = Quaternion.Euler(angleX, child.localRotation.eulerAngles.y, angleZ);

                // 2. Squash & Stretch calculation (Scale Y down, X/Z up when wobbling)
                float squash = wobbleMagnitude * squashFactor;
                float scaleY = Mathf.Max(0.5f, 1.0f - squash);
                float scaleXZ = 1.0f + squash * 0.5f;

                // Preserving base layout height scale
                child.localScale = new Vector3(scaleXZ, heightMultiplier * scaleY, scaleXZ);
            }
        }

        /// <summary>
        /// Instantly dampens any running wobble, resetting buildings to standard pose.
        /// </summary>
        public void ResetWobble()
        {
            wobbleAmount = Vector2.zero;
            wobbleVelocity = Vector2.zero;
            
            int childCount = transform.childCount;
            for (int i = 0; i < childCount; i++)
            {
                Transform child = transform.GetChild(i);
                child.localRotation = Quaternion.Euler(0, child.localRotation.eulerAngles.y, 0);
            }
        }
    }
}
