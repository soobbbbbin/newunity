using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

#if AR_FOUNDATION_PRESENT
using UnityEngine.XR.ARFoundation;
#endif

/// <summary>
/// Editor utility to set up the DeskCity AR scene correctly.
/// Run via menu: DeskCity > Setup AR Scene
/// 
/// What this does:
/// 1. Adds ARSession GameObject
/// 2. Adds XR Origin (AR Session Origin) with AR Camera
/// 3. Adds ARRaycastManager and ARAnchorManager
/// 4. Adds ARPlaneManager for surface detection
/// 5. Adds ARWorldAnchorPlacer + PlacementIndicator
/// 6. Disables the old CameraOrbitController virtual camera
/// 7. Ensures CityManager/CityAnchor is properly referenced
/// </summary>
public class ARSceneSetupTool : MonoBehaviour
{
#if UNITY_EDITOR
    [MenuItem("DeskCity/Setup AR Scene (World Anchor)")]
    public static void SetupARScene()
    {
        bool confirm = EditorUtility.DisplayDialog(
            "Setup AR Scene",
            "This will modify the current scene to use AR Foundation world-anchoring.\n\n" +
            "- AR Session + XR Origin will be created\n" +
            "- ARRaycastManager, ARAnchorManager, ARPlaneManager added\n" +
            "- ARWorldAnchorPlacer set up\n" +
            "- Old CameraOrbitController disabled\n\n" +
            "Proceed?",
            "Yes, Setup!", "Cancel"
        );

        if (!confirm) return;

#if AR_FOUNDATION_PRESENT
        SetupARFoundationScene();
#else
        EditorUtility.DisplayDialog(
            "AR Foundation Not Found",
            "AR Foundation package is not yet installed.\n\n" +
            "Unity is loading the packages from manifest.json.\n" +
            "Please wait for the package import to complete, then run this tool again.",
            "OK"
        );
#endif
    }

#if AR_FOUNDATION_PRESENT
    private static void SetupARFoundationScene()
    {
        // ── 1. ARSession ──────────────────────────────────────────────────────
        GameObject arSessionGO = GameObject.Find("AR Session");
        if (arSessionGO == null)
        {
            arSessionGO = new GameObject("AR Session");
            arSessionGO.AddComponent<ARSession>();
            Debug.Log("[ARSetup] Created AR Session");
        }

        // ── 2. XR Origin ──────────────────────────────────────────────────────
        GameObject xrOriginGO = GameObject.Find("XR Origin");
        if (xrOriginGO == null)
        {
            xrOriginGO = new GameObject("XR Origin");
            var xrOrigin = xrOriginGO.AddComponent<Unity.XR.CoreUtils.XROrigin>();

            // Camera Offset child
            GameObject cameraOffsetGO = new GameObject("Camera Offset");
            cameraOffsetGO.transform.SetParent(xrOriginGO.transform, false);

            // AR Camera
            GameObject arCameraGO = GameObject.Find("Main Camera");
            if (arCameraGO == null)
            {
                arCameraGO = new GameObject("Main Camera");
                arCameraGO.tag = "MainCamera";
                arCameraGO.AddComponent<Camera>();
                arCameraGO.AddComponent<AudioListener>();
            }
            arCameraGO.transform.SetParent(cameraOffsetGO.transform, false);
            
            // Disable old CameraOrbitController
            var orbit = arCameraGO.GetComponent<DeskCity.Core.CameraOrbitController>();
            if (orbit != null)
            {
                orbit.enabled = false;
                Debug.Log("[ARSetup] Disabled CameraOrbitController — AR device handles camera.");
            }

            // Add ARCameraManager and ARCameraBackground to camera
            if (arCameraGO.GetComponent<ARCameraManager>() == null)
                arCameraGO.AddComponent<ARCameraManager>();
            if (arCameraGO.GetComponent<ARCameraBackground>() == null)
                arCameraGO.AddComponent<ARCameraBackground>();

            xrOrigin.Camera = arCameraGO.GetComponent<Camera>();
            xrOrigin.CameraFloorOffsetObject = cameraOffsetGO;
            Debug.Log("[ARSetup] Created XR Origin with AR Camera");
        }

        // ── 3. AR Managers on XR Origin ───────────────────────────────────────
        if (xrOriginGO.GetComponent<ARRaycastManager>() == null)
        {
            xrOriginGO.AddComponent<ARRaycastManager>();
            Debug.Log("[ARSetup] Added ARRaycastManager");
        }
        if (xrOriginGO.GetComponent<ARAnchorManager>() == null)
        {
            xrOriginGO.AddComponent<ARAnchorManager>();
            Debug.Log("[ARSetup] Added ARAnchorManager");
        }
        if (xrOriginGO.GetComponent<ARPlaneManager>() == null)
        {
            var planeManager = xrOriginGO.AddComponent<ARPlaneManager>();
            planeManager.planePrefab = null; // Will detect planes silently (no visual)
            Debug.Log("[ARSetup] Added ARPlaneManager");
        }

        // ── 4. PlacementIndicator ─────────────────────────────────────────────
        GameObject indicatorGO = GameObject.Find("PlacementIndicatorRing");
        if (indicatorGO == null)
        {
            indicatorGO = new GameObject("PlacementIndicatorRing");
            indicatorGO.AddComponent<DeskCity.AR.ARPlacementIndicator>();
            Debug.Log("[ARSetup] Created PlacementIndicatorRing");
        }

        // ── 5. ARWorldAnchorPlacer ────────────────────────────────────────────
        var placer = FindFirstObjectByType<DeskCity.AR.ARWorldAnchorPlacer>();
        GameObject placerGO;
        if (placer == null)
        {
            placerGO = new GameObject("ARWorldAnchorPlacer");
            placer = placerGO.AddComponent<DeskCity.AR.ARWorldAnchorPlacer>();
            Debug.Log("[ARSetup] Created ARWorldAnchorPlacer");
        }
        else
        {
            placerGO = placer.gameObject;
        }

        // Wire up the CityAnchor reference
        GameObject cityManager = GameObject.Find("CityManager");
        if (cityManager != null)
        {
            // Use SerializedObject to set private serialized field
            var so = new SerializedObject(placer);
            var cityAnchorProp = so.FindProperty("cityAnchor");
            var indicatorProp  = so.FindProperty("placementIndicator");
            if (cityAnchorProp != null)
            {
                cityAnchorProp.objectReferenceValue = cityManager.transform;
                Debug.Log("[ARSetup] Linked CityManager → ARWorldAnchorPlacer.cityAnchor");
            }
            if (indicatorProp != null)
            {
                indicatorProp.objectReferenceValue = indicatorGO;
                Debug.Log("[ARSetup] Linked PlacementIndicatorRing → ARWorldAnchorPlacer.placementIndicator");
            }
            so.ApplyModifiedProperties();
        }
        else
        {
            Debug.LogWarning("[ARSetup] CityManager not found in scene! Please manually link it to ARWorldAnchorPlacer.cityAnchor");
        }

        // ── 6. Disable ARDragController ───────────────────────────────────────
        var drag = FindFirstObjectByType<DeskCity.AR.ARDragController>();
        if (drag != null)
        {
            drag.enabled = false;
            Debug.Log("[ARSetup] Disabled ARDragController");
        }

        // Save scene
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        EditorUtility.DisplayDialog(
            "AR Scene Setup Complete!",
            "Scene configured for AR world-anchoring.\n\n" +
            "Next steps:\n" +
            "1. File > Build Settings → switch to Android/iOS\n" +
            "2. Project Settings > XR Plug-in Management → enable ARCore (Android) or ARKit (iOS)\n" +
            "3. Build & deploy to a real AR device\n\n" +
            "In Editor: Click to place city on the y=0 plane for testing.",
            "Got it!"
        );
    }
#endif
#endif
}
