using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using DeskCity.Core;
using DeskCity.Effects;
using DeskCity.City;
using DeskCity.AR;
using System.IO;

namespace DeskCity.Editor
{
    /// <summary>
    /// Automatic scene assembler for DeskCity AR.
    /// Runs on compile or can be triggered manually from the Unity Editor menu.
    /// </summary>
    [InitializeOnLoad]
    public class SceneSetupTool
    {
        static SceneSetupTool()
        {
            // Run on Unity compile / editor startup
            EditorApplication.delayCall += SetupScene;
        }

        [MenuItem("DeskCity/Setup Scene")]
        public static void SetupScene()
        {
            string scenePath = "Assets/DeskCity_Backup.unity";
            var activeScene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (activeScene.path != scenePath)
            {
                activeScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(scenePath);
            }

            Debug.Log("[SceneSetupTool] Starting scene configuration...");

            // 1. Setup CityManager GameObject
            GameObject cityManager = GameObject.Find("CityManager");
            if (cityManager == null)
            {
                cityManager = new GameObject("CityManager");
            }

            // Remove legacy CityProceduralGenerator if it exists
            var legacyGen = cityManager.GetComponent<CityProceduralGenerator>();
            if (legacyGen != null)
            {
                Object.DestroyImmediate(legacyGen);
                Debug.Log("[SceneSetupTool] Removed legacy CityProceduralGenerator.");
            }

            // Add DeskAnalyzer
            var analyzer = cityManager.GetComponent<DeskAnalyzer>();
            if (analyzer == null)
            {
                analyzer = cityManager.AddComponent<DeskAnalyzer>();
            }

            // Add CityArchetypeSelector
            var selector = cityManager.GetComponent<CityArchetypeSelector>();
            if (selector == null)
            {
                selector = cityManager.AddComponent<CityArchetypeSelector>();
            }
            // Link DeskAnalyzer
            var deskAnalyzerField = typeof(CityArchetypeSelector).GetField("deskAnalyzer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (deskAnalyzerField != null)
            {
                deskAnalyzerField.SetValue(selector, analyzer);
            }

            // Add SimpleCityGenerator
            var generator = cityManager.GetComponent<SimpleCityGenerator>();
            if (generator == null)
            {
                generator = cityManager.AddComponent<SimpleCityGenerator>();
            }
            // Link archetypeSelector
            var archSelectorField = typeof(SimpleCityGenerator).GetField("archetypeSelector", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (archSelectorField != null)
            {
                archSelectorField.SetValue(generator, selector);
            }

            // Set grid size & cells
            var gridWidthField = typeof(SimpleCityGenerator).GetField("gridWidth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (gridWidthField != null) gridWidthField.SetValue(generator, 5);
            var gridHeightField = typeof(SimpleCityGenerator).GetField("gridHeight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (gridHeightField != null) gridHeightField.SetValue(generator, 5);
            var cellSizeField = typeof(SimpleCityGenerator).GetField("cellSize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (cellSizeField != null) cellSizeField.SetValue(generator, 0.045f);

            // Load and link prefabs
            GameObject smallP = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DeskCityProject/Prefabs/Buildings/Building_Small.prefab");
            GameObject mediumP = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DeskCityProject/Prefabs/Buildings/Building_Medium.prefab");
            GameObject largeP = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DeskCityProject/Prefabs/Buildings/Building_Large.prefab");

            if (smallP != null)
            {
                var smallField = typeof(SimpleCityGenerator).GetField("smallBuildings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (smallField != null) smallField.SetValue(generator, new GameObject[] { smallP });
            }
            if (mediumP != null)
            {
                var medField = typeof(SimpleCityGenerator).GetField("mediumBuildings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (medField != null) medField.SetValue(generator, new GameObject[] { mediumP });
            }
            if (largeP != null)
            {
                var largeField = typeof(SimpleCityGenerator).GetField("largeBuildings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (largeField != null) largeField.SetValue(generator, new GameObject[] { largeP });
            }

            // Add CityWobble
            var wobble = cityManager.GetComponent<CityWobble>();
            if (wobble == null)
            {
                wobble = cityManager.AddComponent<CityWobble>();
            }

            // Add ARDragController
            var dragCtrl = cityManager.GetComponent<ARDragController>();
            if (dragCtrl == null)
            {
                dragCtrl = cityManager.AddComponent<ARDragController>();
            }

            // 2. Setup TimeEnvironmentManager & WeatherAPIHandler
            GameObject envManagerObj = GameObject.Find("EnvironmentManager");
            if (envManagerObj == null)
            {
                envManagerObj = new GameObject("EnvironmentManager");
            }
            var envManager = envManagerObj.GetComponent<TimeEnvironmentManager>();
            if (envManager == null)
            {
                envManager = envManagerObj.AddComponent<TimeEnvironmentManager>();
            }
            // Link Sun Light
            GameObject dirLightObj = GameObject.Find("Directional Light");
            if (dirLightObj != null)
            {
                var sunLightField = typeof(TimeEnvironmentManager).GetField("sunLight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (sunLightField != null)
                {
                    sunLightField.SetValue(envManager, dirLightObj.GetComponent<Light>());
                }
            }

            var weatherHandler = envManagerObj.GetComponent<WeatherAPIHandler>();
            if (weatherHandler == null)
            {
                weatherHandler = envManagerObj.AddComponent<WeatherAPIHandler>();
            }
            // Link environmentManager
            var envMgrField = typeof(WeatherAPIHandler).GetField("environmentManager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (envMgrField != null)
            {
                envMgrField.SetValue(weatherHandler, envManager);
            }

            // 3. Setup HUD Canvas
            GameObject hudCanvas = GameObject.Find("HUDCanvas");
            if (hudCanvas == null)
            {
                hudCanvas = CreateHUDCanvasProcedurally(selector, generator, envManager);
            }

            // 4. Update ARWorldAnchorPlacer and WebXRARPlacer links
            var anchorPlacerObj = GameObject.Find("ARWorldAnchorPlacer");
            if (anchorPlacerObj != null)
            {
                var anchorPlacer = anchorPlacerObj.GetComponent<ARWorldAnchorPlacer>();
                if (anchorPlacer != null)
                {
                    var cityAnchorField = typeof(ARWorldAnchorPlacer).GetField("cityAnchor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (cityAnchorField != null) cityAnchorField.SetValue(anchorPlacer, cityManager.transform);
                }
            }

            var webxrPlacerObj = GameObject.Find("WebXRARPlacer");
            if (webxrPlacerObj != null)
            {
                var webxrPlacer = webxrPlacerObj.GetComponent<WebXRARPlacer>();
                if (webxrPlacer != null)
                {
                    var cityAnchorField = typeof(WebXRARPlacer).GetField("cityAnchor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    if (cityAnchorField != null) cityAnchorField.SetValue(webxrPlacer, cityManager.transform);
                }
            }

            // Save scene changes
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(activeScene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[SceneSetupTool] Scene configuration successfully complete!");
        }

        private static GameObject CreateHUDCanvasProcedurally(CityArchetypeSelector selector, SimpleCityGenerator generator, TimeEnvironmentManager envManager)
        {
            GameObject hudObj = new GameObject("HUDCanvas");
            Canvas canvas = hudObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudObj.AddComponent<CanvasScaler>();
            hudObj.AddComponent<GraphicRaycaster>();

            // Ensure EventSystem is present
            if (GameObject.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            // Attach HUD Controller
            var hudCtrl = hudObj.AddComponent<CityHUDController>();

            // Link references
            var selectorField = typeof(CityHUDController).GetField("archetypeSelector", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (selectorField != null) selectorField.SetValue(hudCtrl, selector);

            var generatorField = typeof(CityHUDController).GetField("cityGenerator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (generatorField != null) generatorField.SetValue(hudCtrl, generator);

            var envField = typeof(CityHUDController).GetField("environmentManager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (envField != null) envField.SetValue(hudCtrl, envManager);

            // Create simple UI structures
            // Panel (Dashboard)
            GameObject panelObj = new GameObject("DashboardPanel");
            panelObj.transform.SetParent(hudObj.transform, false);
            var rect = panelObj.AddComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0f, 50f);
            rect.sizeDelta = new Vector2(400f, 100f);
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            var panelImage = panelObj.AddComponent<Image>();
            panelImage.color = new Color(0.01f, 0.03f, 0.07f, 0.75f);

            // Title Text
            GameObject titleTextObj = new GameObject("ArchetypeText");
            titleTextObj.transform.SetParent(panelObj.transform, false);
            var titleText = titleTextObj.AddComponent<TextMeshProUGUI>();
            titleText.text = "DeskCity AR";
            titleText.fontSize = 18;
            titleText.color = Color.cyan;
            var titleRect = titleTextObj.GetComponent<RectTransform>();
            titleRect.anchoredPosition = new Vector2(0f, 25f);
            titleRect.sizeDelta = new Vector2(380f, 30f);

            // Subtitle Stats Text
            GameObject statsTextObj = new GameObject("StatsText");
            statsTextObj.transform.SetParent(panelObj.transform, false);
            var statsText = statsTextObj.AddComponent<TextMeshProUGUI>();
            statsText.text = "GRID: 5x5 | STANDBY";
            statsText.fontSize = 11;
            statsText.color = Color.gray;
            var statsRect = statsTextObj.GetComponent<RectTransform>();
            statsRect.anchoredPosition = new Vector2(0f, 5f);
            statsRect.sizeDelta = new Vector2(380f, 20f);

            // Link text components to CityHUDController
            var archLabelField = typeof(CityHUDController).GetField("archetypeLabel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (archLabelField != null) archLabelField.SetValue(hudCtrl, titleText);

            var statsLabelField = typeof(CityHUDController).GetField("statsLabel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (statsLabelField != null) statsLabelField.SetValue(hudCtrl, statsText);

            return hudObj;
        }
    }
}
