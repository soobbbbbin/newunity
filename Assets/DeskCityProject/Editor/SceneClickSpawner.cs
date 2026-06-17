using UnityEditor;
using UnityEngine;

namespace DeskCity.Editor
{
    /// <summary>
    /// An Editor-only utility that spawns a cube primitive in the Scene View on click.
    /// Used to visually verify that the Unity MCP integration is active and compiling.
    /// </summary>
    [InitializeOnLoad]
    public static class SceneClickSpawner
    {
        private static bool isEnabled = true;

        static SceneClickSpawner()
        {
            // Subscribe to the Scene View GUI event to intercept mouse clicks in Edit Mode
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private static void OnSceneGUI(SceneView sceneView)
        {
            if (!isEnabled) return;

            Event e = Event.current;
            // Check for Left-Click down, ignoring camera navigation (Alt) or editor shortcuts (Ctrl/Shift)
            if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && !e.control && !e.shift)
            {
                // Cast a ray from the mouse cursor's screen point into the 3D space
                Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
                Vector3 spawnPos;

                RaycastHit hit;
                // If it hits an existing collider, spawn on the hit surface
                if (Physics.Raycast(ray, out hit))
                {
                    spawnPos = hit.point;
                }
                else
                {
                    // Otherwise, project the ray onto the default ground grid plane (y = 0)
                    float enter;
                    Plane plane = new Plane(Vector3.up, Vector3.zero);
                    if (plane.Raycast(ray, out enter))
                    {
                        spawnPos = ray.GetPoint(enter);
                    }
                    else
                    {
                        spawnPos = ray.GetPoint(10f); // Default distance if parallel to the plane
                    }
                }

                // Create a cube primitive as our verification "square" object
                GameObject square = GameObject.CreatePrimitive(PrimitiveType.Cube);
                square.transform.position = spawnPos;
                square.transform.localScale = new Vector3(0.5f, 0.5f, 0.5f); // scaled to look like a small block
                square.name = $"MCP_Square_{System.DateTime.Now:HHmmss}";

                // Register with Unity's Undo system so it can be cleared with Ctrl+Z
                Undo.RegisterCreatedObjectUndo(square, "Spawn MCP Square");

                Debug.Log($"<color=cyan>[MCP Connection Confirmed]</color> Spawned verification square '{square.name}' at {spawnPos}");

                // Consume the event to prevent selection box drag or deselecting other items in the scene
                e.Use();
            }
        }
    }
}
