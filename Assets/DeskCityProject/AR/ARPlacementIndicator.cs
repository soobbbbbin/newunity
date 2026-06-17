using UnityEngine;

namespace DeskCity.AR
{
    /// <summary>
    /// Generates a flat ring mesh at runtime to act as the AR placement indicator
    /// (the reticle shown on the scanned surface before city placement).
    /// Attach this to an empty GameObject and reference it in ARWorldAnchorPlacer.
    ///
    /// The ring pulses between indicatorColorReady (green) and indicatorColorSearching (red)
    /// based on surface detection — colours are driven by ARWorldAnchorPlacer via MaterialPropertyBlock.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ARPlacementIndicator : MonoBehaviour
    {
        [Header("Ring Geometry")]
        [Tooltip("Outer radius of the ring in metres.")]
        [SerializeField] private float outerRadius = 0.25f;
        [Tooltip("Inner radius of the ring (creates the hole).")]
        [SerializeField] private float innerRadius = 0.20f;
        [Tooltip("Number of segments around the ring.")]
        [SerializeField] private int   segments    = 48;

        [Header("Visuals")]
        [Tooltip("Optional material. If none, a simple Unlit/Color material is created automatically.")]
        [SerializeField] private Material overrideMaterial;
        [Tooltip("Base colour used when no override material is assigned.")]
        [SerializeField] private Color    defaultColor = new Color(0.2f, 1f, 0.6f, 0.8f);

        private MeshFilter   _meshFilter;
        private MeshRenderer _meshRenderer;

        private void Awake()
        {
            _meshFilter   = GetComponent<MeshFilter>();
            _meshRenderer = GetComponent<MeshRenderer>();

            _meshFilter.mesh = BuildRingMesh();

            // Assign material
            if (overrideMaterial != null)
            {
                _meshRenderer.sharedMaterial = overrideMaterial;
            }
            else
            {
                // Create a simple transparent Unlit material at runtime
                Material mat = CreateIndicatorMaterial();
                _meshRenderer.material = mat;
            }

            // Lie flat on the XZ plane
            transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        // ─── Mesh Construction ────────────────────────────────────────────────────
        private Mesh BuildRingMesh()
        {
            int vertCount = segments * 2;
            Vector3[]  verts  = new Vector3[vertCount];
            Vector2[]  uvs    = new Vector2[vertCount];
            int[]      tris   = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2f;
                float cos   = Mathf.Cos(angle);
                float sin   = Mathf.Sin(angle);

                verts[i * 2]     = new Vector3(cos * outerRadius, sin * outerRadius, 0f);
                verts[i * 2 + 1] = new Vector3(cos * innerRadius, sin * innerRadius, 0f);

                float u = (float)i / segments;
                uvs[i * 2]     = new Vector2(u, 1f);
                uvs[i * 2 + 1] = new Vector2(u, 0f);
            }

            // Build triangles (two per segment, connecting to the next segment)
            for (int i = 0; i < segments; i++)
            {
                int next  = (i + 1) % segments;
                int t     = i * 6;

                int a = i    * 2;
                int b = i    * 2 + 1;
                int c = next * 2;
                int d = next * 2 + 1;

                // Triangle 1
                tris[t]     = a;
                tris[t + 1] = c;
                tris[t + 2] = b;

                // Triangle 2
                tris[t + 3] = b;
                tris[t + 4] = c;
                tris[t + 5] = d;
            }

            Mesh mesh = new Mesh
            {
                name      = "PlacementIndicatorRing",
                vertices  = verts,
                uv        = uvs,
                triangles = tris
            };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Material CreateIndicatorMaterial()
        {
            // Try URP Unlit first, fallback to legacy Unlit
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Standard");

            Material mat = new Material(shader)
            {
                name = "M_PlacementIndicator"
            };

            // Enable transparency
            mat.SetFloat("_Surface", 1f);   // URP: Transparent surface
            mat.SetFloat("_Blend",   0f);   // URP: Alpha blend
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", defaultColor);
            mat.SetColor("_Color",     defaultColor);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

            return mat;
        }
    }
}
