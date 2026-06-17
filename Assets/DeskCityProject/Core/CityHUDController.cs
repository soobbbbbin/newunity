using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DeskCity.Effects;
using DeskCity.City;

namespace DeskCity.Core
{
    /// <summary>
    /// Manages the visual Canvas HUD, linking UI components (sliders, toggles, buttons)
    /// to the underlying City Generation, Archetype scoring, and Time/Weather systems.
    /// </summary>
    public class CityHUDController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private CityArchetypeSelector archetypeSelector;
        [SerializeField] private SimpleCityGenerator cityGenerator;
        [SerializeField] private TimeEnvironmentManager environmentManager;

        [Header("UI Panels")]
        [SerializeField] private GameObject devPanel;

        [Header("UI Text Labels")]
        [SerializeField] private TMP_Text archetypeLabel;
        [SerializeField] private TMP_Text statsLabel;
        [SerializeField] private TMP_Text clutterValueLabel;

        [Header("UI Toggles & Sliders")]
        [SerializeField] private Toggle nightToggle;
        [SerializeField] private Toggle rainToggle;
        [SerializeField] private Slider clutterSlider;

        [Header("UI Buttons")]
        [SerializeField] private Button devPanelToggleBtn;
        [SerializeField] private Button reprintBtn;
        [SerializeField] private Button chaosBtn;
        [SerializeField] private Button harmonyBtn;
        [SerializeField] private Button flowBtn;
        [SerializeField] private Button ruinsBtn;

        private void Start()
        {
            // Auto find missing references
            if (archetypeSelector == null) archetypeSelector = FindFirstObjectByType<CityArchetypeSelector>();
            if (cityGenerator == null) cityGenerator = FindFirstObjectByType<SimpleCityGenerator>();
            if (environmentManager == null) environmentManager = FindFirstObjectByType<TimeEnvironmentManager>();

            // Setup listeners
            if (devPanelToggleBtn != null) devPanelToggleBtn.onClick.AddListener(ToggleDevPanel);
            if (reprintBtn != null) reprintBtn.onClick.AddListener(OnReprintClicked);
            
            if (chaosBtn != null) chaosBtn.onClick.AddListener(() => OnArchetypeBtnClicked(CityArchetype.ChaosNeonDistrict));
            if (harmonyBtn != null) harmonyBtn.onClick.AddListener(() => OnArchetypeBtnClicked(CityArchetype.MinimalHarmonyCity));
            if (flowBtn != null) flowBtn.onClick.AddListener(() => OnArchetypeBtnClicked(CityArchetype.DynamicFlowCity));
            if (ruinsBtn != null) ruinsBtn.onClick.AddListener(() => OnArchetypeBtnClicked(CityArchetype.SilentRuinsCity));

            if (nightToggle != null) nightToggle.onValueChanged.AddListener(OnNightToggleChanged);
            if (rainToggle != null) rainToggle.onValueChanged.AddListener(OnRainToggleChanged);
            if (clutterSlider != null) clutterSlider.onValueChanged.AddListener(OnClutterSliderChanged);

            if (archetypeSelector != null)
            {
                archetypeSelector.OnArchetypeChanged += UpdateHUDTexts;
                UpdateHUDTexts(archetypeSelector.ActiveArchetype, 0);
            }

            // Sync initial values
            if (environmentManager != null)
            {
                if (nightToggle != null) nightToggle.SetIsOnWithoutNotify(environmentManager.TimeOfDay > 18f || environmentManager.TimeOfDay < 6f);
                if (rainToggle != null) rainToggle.SetIsOnWithoutNotify(environmentManager.IsRainy);
            }

            // Default dev panel state: hidden
            if (devPanel != null) devPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (archetypeSelector != null)
            {
                archetypeSelector.OnArchetypeChanged -= UpdateHUDTexts;
            }
        }

        private void ToggleDevPanel()
        {
            if (devPanel != null)
            {
                bool active = !devPanel.activeSelf;
                devPanel.SetActive(active);
                Debug.Log($"[CityHUDController] Developer Panel set to: {active}");
            }
        }

        private void OnArchetypeBtnClicked(CityArchetype archetype)
        {
            if (archetypeSelector != null)
            {
                archetypeSelector.ForceArchetype(archetype);
            }
        }

        private void OnReprintClicked()
        {
            if (cityGenerator != null && archetypeSelector != null)
            {
                int newSeed = Random.Range(0, 100000);
                cityGenerator.RegenerateCity(archetypeSelector.ActiveArchetype, newSeed);
            }
        }

        private void OnNightToggleChanged(bool isNight)
        {
            if (environmentManager != null)
            {
                environmentManager.UseSystemTime = false;
                environmentManager.TimeOfDay = isNight ? 0f : 12f; // Midnight or Noon
                Debug.Log($"[CityHUDController] Time of day forced to: {(isNight ? "Night (0h)" : "Day (12h)")}");
            }
        }

        private void OnRainToggleChanged(bool isRainy)
        {
            if (environmentManager != null)
            {
                environmentManager.IsRainy = isRainy;
                Debug.Log($"[CityHUDController] Rain set to: {isRainy}");
            }
        }

        private void OnClutterSliderChanged(float value)
        {
            if (clutterValueLabel != null)
            {
                clutterValueLabel.text = $"{Mathf.RoundToInt(value * 100)}%";
            }

            if (cityGenerator != null && archetypeSelector != null)
            {
                cityGenerator.RegenerateCity(archetypeSelector.ActiveArchetype, Random.Range(0, 100000));
            }
        }

        private void UpdateHUDTexts(CityArchetype archetype, int seed)
        {
            if (archetypeLabel != null)
            {
                archetypeLabel.text = GetFriendlyArchetypeName(archetype);
            }

            if (statsLabel != null)
            {
                statsLabel.text = GetFriendlyArchetypeDesc(archetype);
            }
        }

        private string GetFriendlyArchetypeName(CityArchetype archetype)
        {
            switch (archetype)
            {
                case CityArchetype.ChaosNeonDistrict: return "Chaos Neon District";
                case CityArchetype.MinimalHarmonyCity: return "Minimal Harmony City";
                case CityArchetype.DynamicFlowCity: return "Dynamic Flow City";
                case CityArchetype.SilentRuinsCity: return "Silent Ruins City";
                default: return "Unknown";
            }
        }

        private string GetFriendlyArchetypeDesc(CityArchetype archetype)
        {
            switch (archetype)
            {
                case CityArchetype.ChaosNeonDistrict: return "GRID: 6x6 | NEON HIGH";
                case CityArchetype.MinimalHarmonyCity: return "GRID: 6x6 | ECO CALM";
                case CityArchetype.DynamicFlowCity: return "GRID: 6x6 | STEEL DYNAMIC";
                case CityArchetype.SilentRuinsCity: return "GRID: 6x6 | RUINS SILENT";
                default: return "GRID: 6x6 | STANDBY";
            }
        }
    }
}
