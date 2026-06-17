/**
 * DeskCity WebXR Bridge Plugin
 * 
 * Connects Unity WebGL to the browser's WebXR Device API.
 * Handles:
 *   - immersive-ar session start/stop
 *   - Real-time hit testing (surface detection without any app install)
 *   - Sending hit-test results to Unity via SendMessage
 * 
 * Users just open a URL in Chrome (Android) or Safari (iOS 17+).
 * No app installation required.
 */

var DeskCityWebXR = {

    // ── State ────────────────────────────────────────────────────────────────
    _session:        null,
    _refSpace:       null,
    _hitTestSource:  null,
    _animFrameId:    null,
    _unityObjectName: "WebXRARPlacer", // Must match the GameObject name in the scene

    // ── Start AR Session ─────────────────────────────────────────────────────
    WebXR_StartARSession: function() {
        if (!navigator.xr) {
            console.warn("[DeskCity WebXR] WebXR not supported in this browser.");
            return;
        }

        navigator.xr.isSessionSupported('immersive-ar').then(function(supported) {
            if (!supported) {
                console.warn("[DeskCity WebXR] immersive-ar not supported.");
                return;
            }

            var sessionInit = {
                requiredFeatures: ['hit-test'],
                optionalFeatures: ['dom-overlay', 'light-estimation'],
                domOverlay: { root: document.body }
            };

            navigator.xr.requestSession('immersive-ar', sessionInit).then(function(session) {
                DeskCityWebXR._session = session;
                console.log("[DeskCity WebXR] AR session started.");

                // Set up reference space
                session.requestReferenceSpace('local').then(function(refSpace) {
                    DeskCityWebXR._refSpace = refSpace;

                    // Set up hit-test source (center of screen)
                    session.requestHitTestSource({ space: refSpace }).then(function(hitTestSource) {
                        DeskCityWebXR._hitTestSource = hitTestSource;
                        console.log("[DeskCity WebXR] Hit test source ready.");
                    });
                });

                // Start render loop
                session.requestAnimationFrame(DeskCityWebXR._onXRFrame.bind(DeskCityWebXR));

                session.addEventListener('end', function() {
                    DeskCityWebXR._cleanup();
                    // Notify Unity
                    if (typeof SendMessage === 'function') {
                        SendMessage(DeskCityWebXR._unityObjectName, 'OnWebXRSessionEnd', '');
                    }
                });
            });
        });
    },

    // ── Stop AR Session ──────────────────────────────────────────────────────
    WebXR_StopARSession: function() {
        if (DeskCityWebXR._session) {
            DeskCityWebXR._session.end();
        }
    },

    // ── Check Support ────────────────────────────────────────────────────────
    WebXR_IsARSupported: function() {
        if (!navigator.xr) return false;
        // Returns immediately — use async check for real support
        return true;
    },

    WebXR_SetStatus: function(messagePtr) {
        var message = UTF8ToString(messagePtr);
        if (typeof window.setStatus === 'function') {
            window.setStatus(message);
        } else {
            console.log("[JS Bridge fallback] " + message);
        }
    },

    // ── XR Frame Loop ────────────────────────────────────────────────────────
    _onXRFrame: function(time, frame) {
        if (!DeskCityWebXR._session) return;

        // Schedule next frame
        DeskCityWebXR._session.requestAnimationFrame(DeskCityWebXR._onXRFrame.bind(DeskCityWebXR));

        if (!DeskCityWebXR._hitTestSource || !DeskCityWebXR._refSpace) return;

        // Get hit test results
        var hitTestResults = frame.getHitTestResults(DeskCityWebXR._hitTestSource);
        if (hitTestResults.length > 0) {
            var hit  = hitTestResults[0];
            var pose = hit.getPose(DeskCityWebXR._refSpace);
            if (!pose) return;

            var p = pose.transform.position;
            var r = pose.transform.orientation;

            // Send to Unity: "x,y,z,rx,ry,rz,rw"
            var poseStr = [
                p.x.toFixed(4), p.y.toFixed(4), p.z.toFixed(4),
                r.x.toFixed(4), r.y.toFixed(4), r.z.toFixed(4), r.w.toFixed(4)
            ].join(',');

            if (typeof SendMessage === 'function') {
                SendMessage(DeskCityWebXR._unityObjectName, 'OnWebXRHitTestResult', poseStr);
            }
        }
    },

    // ── Cleanup ──────────────────────────────────────────────────────────────
    _cleanup: function() {
        if (DeskCityWebXR._hitTestSource) {
            DeskCityWebXR._hitTestSource.cancel();
            DeskCityWebXR._hitTestSource = null;
        }
        DeskCityWebXR._session  = null;
        DeskCityWebXR._refSpace = null;
        console.log("[DeskCity WebXR] Session cleaned up.");
    }
};

// Register the plugin with Unity's jslib system
mergeInto(LibraryManager.library, DeskCityWebXR);
