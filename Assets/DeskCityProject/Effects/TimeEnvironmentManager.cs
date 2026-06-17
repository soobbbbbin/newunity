using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
#if UNITY_2020_1_OR_NEWER
using UnityEngine.Rendering.Universal;
#endif

namespace DeskCity.Effects
{
    /// <summary>
    /// Synchronizes the game environment's lighting and post-processing with System Time (Day/Night cycle)
    /// and retrieves live weather data via OpenWeatherMap API to adjust rendering characteristics.
    /// </summary>
    public class TimeEnvironmentManager : MonoBehaviour
    {
        [System.Serializable]
        public struct WeatherData
        {
            public string main;
            public string description;
        }

        [System.Serializable]
        public struct WeatherResponse
        {
            public WeatherData[] weather;
        }

        [Header("Time Synchronization")]
        [Tooltip("Force system time sync. If disabled, uses the manual timeOfDay slider below.")]
        [SerializeField] private bool useSystemTime = true;
        [Range(0f, 24f)] [SerializeField] private float timeOfDay = 12.0f;
        
        [Header("Sun Settings")]
        [SerializeField] private Light sunLight;
        [SerializeField] private Color daySunColor = new Color(1f, 0.95f, 0.85f);
        [SerializeField] private Color nightSunColor = new Color(0.1f, 0.15f, 0.3f);
        [SerializeField] private float daySunIntensity = 1.2f;
        [SerializeField] private float nightSunIntensity = 0.05f;

        [Header("Emissive & Shader Globals")]
        [SerializeField] private float dayEmissiveIntensity = 0.5f;
        [SerializeField] private float nightEmissiveIntensity = 4.0f;
        [SerializeField] private float drySmoothness = 0.4f;
        [SerializeField] private float wetSmoothness = 0.95f;

        [Header("URP Post-Processing Bloom")]
        [SerializeField] private Volume postProcessVolume;
        [SerializeField] private float dayBloomIntensity = 0.5f;
        [SerializeField] private float nightBloomIntensity = 3.0f;

        [Header("Weather Integration (OpenWeatherMap)")]
        [SerializeField] private string cityName = "Seoul";
        [SerializeField] private string apiKey = ""; // User supplies API key
        [SerializeField] private float apiCheckInterval = 300.0f; // Fetch weather every 5 minutes
        [SerializeField] private ParticleSystem rainParticleSystem;
        [SerializeField] private bool isRainyDebugOverride = false;

        private float dayNightWeight = 1.0f; // 0 = Night, 1 = Day
        private bool isRainy = false;
        private Coroutine weatherCoroutine;

        public bool UseSystemTime
        {
            get => useSystemTime;
            set => useSystemTime = value;
        }

        public float TimeOfDay
        {
            get => timeOfDay;
            set => timeOfDay = Mathf.Clamp(value, 0f, 24f);
        }

        public bool IsRainy
        {
            get => isRainy;
            set => isRainy = value;
        }

        // Cache global shader property IDs to avoid string lookups in Update
        private static readonly int GlobalEmissiveIntensityID = Shader.PropertyToID("_GlobalEmissiveIntensity");
        private static readonly int GlobalSmoothnessID = Shader.PropertyToID("_GlobalSmoothness");

#if UNITY_2020_1_OR_NEWER
        private Bloom bloomEffect;
#endif

        private void Start()
        {
            if (sunLight == null)
            {
                // Fallback to active directional light
                Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                foreach (var l in lights)
                {
                    if (l.type == LightType.Directional)
                    {
                        sunLight = l;
                        break;
                    }
                }
            }

            // Cache URP Bloom Override
            if (postProcessVolume != null && postProcessVolume.profile != null)
            {
#if UNITY_2020_1_OR_NEWER
                postProcessVolume.profile.TryGet(out bloomEffect);
#endif
            }

            // Start Weather API fetching if API key is supplied, else log fallback
            if (!string.IsNullOrEmpty(apiKey))
            {
                weatherCoroutine = StartCoroutine(FetchWeatherRoutine());
            }
            else
            {
                Debug.LogWarning("[TimeEnvironmentManager] OpenWeatherMap API key is empty. Using default/debug weather status.");
            }
        }

        private void OnDestroy()
        {
            if (weatherCoroutine != null)
            {
                StopCoroutine(weatherCoroutine);
            }
        }

        private void Update()
        {
            UpdateTimeOfDay();
            ApplyEnvironmentBlending();
            ApplyWeatherEffects();
        }

        private void UpdateTimeOfDay()
        {
            if (useSystemTime)
            {
                DateTime now = DateTime.Now;
                timeOfDay = now.Hour + now.Minute / 60.0f + now.Second / 3600.0f;
            }

            // Calculate Day/Night weight
            // Standard sunrise: 6:00, sunset: 18:00. Peak day at 12:00. Peak night at 24:00.
            if (timeOfDay >= 6.0f && timeOfDay <= 18.0f)
            {
                // Normalized day progression from 0.0 to 1.0 back to 0.0
                float normalizedTime = (timeOfDay - 6.0f) / 12.0f;
                dayNightWeight = Mathf.Sin(normalizedTime * Mathf.PI);
            }
            else
            {
                dayNightWeight = 0.0f; // Pure night
            }
        }

        private void ApplyEnvironmentBlending()
        {
            if (sunLight != null)
            {
                // Blend intensity
                sunLight.intensity = Mathf.Lerp(nightSunIntensity, daySunIntensity, dayNightWeight);
                
                // Blend light color
                sunLight.color = Color.Lerp(nightSunColor, daySunColor, dayNightWeight);

                // Rotate light to simulate sun position
                float sunAngle = (timeOfDay / 24.0f) * 360.0f - 90.0f; // Offset to start sunrise at 6AM
                sunLight.transform.rotation = Quaternion.Euler(sunAngle, -30f, 0f);
            }

            // Blend global building emissive intensity (Higher at night to highlight cyberpunk look)
            float currentEmissive = Mathf.Lerp(nightEmissiveIntensity, dayEmissiveIntensity, dayNightWeight);
            Shader.SetGlobalFloat(GlobalEmissiveIntensityID, currentEmissive);

            // Blend Post-processing Bloom intensity
#if UNITY_2020_1_OR_NEWER
            if (bloomEffect != null)
            {
                float targetBloom = Mathf.Lerp(nightBloomIntensity, dayBloomIntensity, dayNightWeight);
                bloomEffect.intensity.Override(targetBloom);
            }
#endif
        }

        private void ApplyWeatherEffects()
        {
            // Evaluate weather state
            isRainy = isRainyDebugOverride || isRainy;

            // Handle particle effects
            if (rainParticleSystem != null)
            {
                var emission = rainParticleSystem.emission;
                emission.enabled = isRainy;

                if (isRainy && !rainParticleSystem.isPlaying)
                {
                    rainParticleSystem.Play();
                }
                else if (!isRainy && rainParticleSystem.isPlaying)
                {
                    rainParticleSystem.Stop();
                }
            }

            // Set global building smoothness shader variable to simulate wet reflections
            float targetSmoothness = isRainy ? wetSmoothness : drySmoothness;
            Shader.SetGlobalFloat(GlobalSmoothnessID, targetSmoothness);
        }

        private IEnumerator FetchWeatherRoutine()
        {
            while (true)
            {
                string url = $"https://api.openweathermap.org/data/2.5/weather?q={Uri.EscapeDataString(cityName)}&appid={apiKey}";
                using (UnityWebRequest webRequest = UnityWebRequest.Get(url))
                {
                    yield return webRequest.SendWebRequest();

                    if (webRequest.result == UnityWebRequest.Result.Success)
                    {
                        try
                        {
                            string json = webRequest.downloadHandler.text;
                            WeatherResponse response = JsonUtility.FromJson<WeatherResponse>(json);
                            if (response.weather != null && response.weather.Length > 0)
                            {
                                string condition = response.weather[0].main.ToLower();
                                isRainy = condition.Contains("rain") || condition.Contains("drizzle") || condition.Contains("thunderstorm");
                                Debug.Log($"[TimeEnvironmentManager] Live Weather in {cityName}: {response.weather[0].main} ({response.weather[0].description}). Wet rendering={isRainy}");
                            }
                        }
                        catch (Exception ex)
                        {
                            Debug.LogError($"[TimeEnvironmentManager] JSON parsing exception: {ex.Message}");
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"[TimeEnvironmentManager] Weather fetch failed: {webRequest.error}");
                    }
                }

                yield return new WaitForSeconds(apiCheckInterval);
            }
        }
    }
}
