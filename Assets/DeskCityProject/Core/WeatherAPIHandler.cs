using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using DeskCity.Effects;

namespace DeskCity.Core
{
    /// <summary>
    /// Connects to Open-Meteo forecast API using Geolocation coordinates on mobile devices.
    /// Synchronizes day/night light weighting and rain particles on TimeEnvironmentManager.
    /// </summary>
    public class WeatherAPIHandler : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private TimeEnvironmentManager environmentManager;

        [Header("Configuration")]
        [SerializeField] private float checkInterval = 300f; // 5 minutes
        [SerializeField] private bool useGeolocation = true;

        [Header("Default Fallback (Seoul)")]
        [SerializeField] private float fallbackLatitude = 37.5665f;
        [SerializeField] private float fallbackLongitude = 126.9780f;

        [System.Serializable]
        private struct WeatherResponse
        {
            public CurrentWeatherData current;
        }

        [System.Serializable]
        private struct CurrentWeatherData
        {
            public int weather_code;
            public int is_day;
        }

        private Coroutine fetchCoroutine;

        private void Start()
        {
            if (environmentManager == null)
            {
                environmentManager = FindFirstObjectByType<TimeEnvironmentManager>();
            }

            fetchCoroutine = StartCoroutine(WeatherSyncRoutine());
        }

        private void OnDestroy()
        {
            if (fetchCoroutine != null)
            {
                StopCoroutine(fetchCoroutine);
            }
        }

        private IEnumerator WeatherSyncRoutine()
        {
            while (true)
            {
                float lat = fallbackLatitude;
                float lon = fallbackLongitude;

                if (useGeolocation)
                {
                    #if UNITY_ANDROID || UNITY_IOS
                    if (Input.location.isEnabledByUser)
                    {
                        Input.location.Start();
                        int maxWait = 20;
                        while (Input.location.status == LocationServiceStatus.Initializing && maxWait > 0)
                        {
                            yield return new WaitForSeconds(1);
                            maxWait--;
                        }

                        if (Input.location.status != LocationServiceStatus.Failed && Input.location.status == LocationServiceStatus.Running)
                        {
                            lat = Input.location.lastData.latitude;
                            lon = Input.location.lastData.longitude;
                            Debug.Log($"[WeatherAPIHandler] Geolocation active. Lat: {lat}, Lon: {lon}");
                        }
                        else
                        {
                            Debug.LogWarning("[WeatherAPIHandler] Geolocation initialization failed or timed out. Using fallback coordinates.");
                        }
                        Input.location.Stop();
                    }
                    else
                    {
                        Debug.LogWarning("[WeatherAPIHandler] Geolocation not enabled by user. Using fallback coordinates.");
                    }
                    #else
                    Debug.Log("[WeatherAPIHandler] Geolocation not supported on this platform. Using fallback coordinates.");
                    #endif
                }

                yield return StartCoroutine(FetchOpenMeteoWeather(lat, lon));

                yield return new WaitForSeconds(checkInterval);
            }
        }

        private IEnumerator FetchOpenMeteoWeather(float lat, float lon)
        {
            string url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=weather_code,is_day";
            
            using (UnityWebRequest webRequest = UnityWebRequest.Get(url))
            {
                yield return webRequest.SendWebRequest();

                if (webRequest.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        string json = webRequest.downloadHandler.text;
                        WeatherResponse response = JsonUtility.FromJson<WeatherResponse>(json);
                        
                        bool isDay = response.current.is_day == 1;
                        int code = response.current.weather_code;
                        
                        // Open-Meteo weather codes for rain
                        int[] rainCodes = { 51, 53, 55, 61, 63, 65, 80, 81, 82, 95, 96, 99 };
                        bool isRaining = Array.IndexOf(rainCodes, code) >= 0;

                        if (environmentManager != null)
                        {
                            // Sync weather
                            environmentManager.IsRainy = isRaining;
                            
                            // Sync time of day (12 for day, 24/0 for night)
                            environmentManager.UseSystemTime = false;
                            environmentManager.TimeOfDay = isDay ? 12f : 0f;
                            
                            Debug.Log($"[WeatherAPIHandler] Synced live weather. Code: {code} (Raining={isRaining}), Day={isDay}");
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogError($"[WeatherAPIHandler] JSON parsing exception: {ex.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[WeatherAPIHandler] Open-Meteo fetch failed: {webRequest.error}");
                }
            }
        }
    }
}
