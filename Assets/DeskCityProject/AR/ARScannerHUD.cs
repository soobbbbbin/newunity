using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

namespace DeskCity.AR
{
    /// <summary>
    /// Manages the on‑screen AR scanning HUD (ring, crosshair, status text).
    /// Attach to a Canvas GameObject that contains the required UI elements.
    /// </summary>
    public class ARScannerHUD : MonoBehaviour
    {
        [Header("References")] 
        [Tooltip("Text element showing status messages.")]
        [SerializeField] private TextMeshProUGUI statusText;
        [Tooltip("Ring image that pulses while scanning.")]
        [SerializeField] private Image ringImage;
        [Tooltip("Crosshair shown when a surface is found.")]
        [SerializeField] private RectTransform crosshair;

        private Color scanningColor = new Color(0f, 0.66f, 1f, 0.8f); // cyan
        private Color readyColor = new Color(0f, 1f, 0.53f, 0.8f);   // green
        private Coroutine pulseCoroutine;

        private void Awake()
        {
            // Ensure UI is hidden initially.
            SetScanning();
        }

        /// <summary>
        /// Call when the system is searching for a plane.
        /// </summary>
        public void SetScanning()
        {
            if (statusText != null) statusText.text = "SCANNING ENVIRONMENT...";
            if (ringImage != null)
            {
                ringImage.color = scanningColor;
                // Simple pulse via coroutine scale animation (replaces LeanTween).
                ringImage.transform.localScale = Vector3.one;
                if (pulseCoroutine != null) StopCoroutine(pulseCoroutine);
                pulseCoroutine = StartCoroutine(PulseAnimation(ringImage.transform, 1.12f, 1.5f));
            }
            if (crosshair != null) crosshair.gameObject.SetActive(false);
        }

        /// <summary>
        /// Call when a suitable surface is detected.
        /// </summary>
        public void SetReady()
        {
            if (statusText != null) statusText.text = "SURFACE FOUND! TAP TO PRINT";
            if (ringImage != null)
            {
                ringImage.color = readyColor;
                if (pulseCoroutine != null)
                {
                    StopCoroutine(pulseCoroutine);
                    pulseCoroutine = null;
                }
                ringImage.transform.localScale = Vector3.one;
            }
            if (crosshair != null) crosshair.gameObject.SetActive(true);
        }

        /// <summary>
        /// Hide the HUD after placement.
        /// </summary>
        public void Hide()
        {
            if (pulseCoroutine != null)
            {
                StopCoroutine(pulseCoroutine);
                pulseCoroutine = null;
            }
            if (statusText != null) statusText.gameObject.SetActive(false);
            if (ringImage != null) ringImage.gameObject.SetActive(false);
            if (crosshair != null) crosshair.gameObject.SetActive(false);
        }

        /// <summary>
        /// Simple ping‑pong scale animation coroutine (replaces LeanTween dependency).
        /// </summary>
        private IEnumerator PulseAnimation(Transform target, float maxScale, float duration)
        {
            Vector3 minS = Vector3.one;
            Vector3 maxS = Vector3.one * maxScale;
            while (true)
            {
                // Scale up
                float t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / (duration * 0.5f);
                    target.localScale = Vector3.Lerp(minS, maxS, Mathf.SmoothStep(0f, 1f, t));
                    yield return null;
                }
                // Scale down
                t = 0f;
                while (t < 1f)
                {
                    t += Time.deltaTime / (duration * 0.5f);
                    target.localScale = Vector3.Lerp(maxS, minS, Mathf.SmoothStep(0f, 1f, t));
                    yield return null;
                }
            }
        }

        // Bridge to JavaScript for status updates
        [System.Runtime.InteropServices.DllImport("__Internal")]
        private static extern void WebXR_SetStatus(string status);
        public void SetStatus(string msg) => WebXR_SetStatus(msg);
    }
}
