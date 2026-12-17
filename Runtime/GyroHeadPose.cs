using UnityEngine;
using UnityEngine.InputSystem;

namespace GazeSurface
{
    /// <summary>
    /// Head rotation from the device's rotation sensor (Input System AttitudeSensor, i.e. Android's fused
    /// gyroscope + accelerometer rotation vector). In the Editor, or when there's no sensor, hold the right
    /// mouse button and move the mouse to look around (arrow keys work too).
    /// On a device it waits for the sensor: nothing is reported until readings have been coming in for
    /// settleSeconds (the fused sensor's first samples can be off), and "straight ahead" is taken from the first
    /// settled reading. If no sensor shows up within sensorTimeout, Status turns Unavailable and says so.
    /// </summary>
    public class GyroHeadPose : HeadPoseSource
    {
        [Tooltip("Rotation applied after the sensor-to-Unity conversion, to match how the sensor is mounted in the glasses (degrees). Phones held in landscape need (0,0,0).")]
        public Vector3 mountCorrection = Vector3.zero;
        [Tooltip("Turn the view to match how the screen is rotated from the device's natural orientation (Android's display " +
                 "rotation). Without it, a landscape app on a portrait-first device (or the other way round) is tilted 90°.")]
        public bool matchScreenRotation = true;
        [Tooltip("Make the first reading face the world's forward.")]
        public bool recenterOnStart = true;
        [Tooltip("Seconds of readings to let the sensor settle before the head pose is used (and centred).")]
        public float settleSeconds = 0.6f;
        [Tooltip("Seconds to wait for a sensor before giving up and saying there's none.")]
        public float sensorTimeout = 3f;

        public const string StartingMessage = "Starting the motion sensor…";
        public const string UnavailableMessage = "No motion sensor found: this device can't follow your head";

        [Header("Editor / no sensor")]
        public float mouseSensitivity = 0.15f;
        public float keySpeed = 70f;
        [Tooltip("Starting pitch for mouse look (degrees, positive looks down): starts looking down at the table.")]
        public float startPitch = 30f;

        float yawOffset;
        bool centred;
        Vector2 look; // x = yaw, y = pitch (degrees)
        HeadPoseStatus status = HeadPoseStatus.Starting;
        float startTime;
        float firstReadingTime = -1f;
        int displayRotation;          // 0..3: Android Surface.ROTATION_0..270
        float nextRotationCheck;

        public override HeadPoseStatus Status => Application.isEditor ? HeadPoseStatus.Ready : status;
        public override string StatusMessage => Status switch
        {
            HeadPoseStatus.Starting => StartingMessage,
            HeadPoseStatus.Unavailable => UnavailableMessage,
            _ => null,
        };

        void OnEnable()
        {
            look = new Vector2(0f, startPitch);
            status = HeadPoseStatus.Starting;
            startTime = Time.unscaledTime;
            firstReadingTime = -1f;
            centred = false;
            TakeOverScreenCompensation();
            EnableSensor();
        }

        /// <summary>
        /// The Input System turns attitude readings by the screen orientation on its own, assuming every device is
        /// portrait by nature, so on a landscape-first device (e.g. AR glasses) a landscape app came out a quarter
        /// turn off. Its compensation is switched off on the device; DisplayRotation() does it from Android's actual
        /// display rotation instead, which is right for phones and glasses alike.
        /// </summary>
        void TakeOverScreenCompensation()
        {
            if (Application.isEditor || !matchScreenRotation) return;
            if (InputSystem.settings != null && InputSystem.settings.compensateForScreenOrientation)
                InputSystem.settings.compensateForScreenOrientation = false;
        }

        static void EnableSensor()
        {
            var s = AttitudeSensor.current;
            if (s != null && !s.enabled) InputSystem.EnableDevice(s);
        }

        void OnDisable()
        {
            if (AttitudeSensor.current != null && AttitudeSensor.current.enabled) InputSystem.DisableDevice(AttitudeSensor.current);
        }

        public override bool TryGetRotation(out Quaternion rotation)
        {
            if (Application.isEditor)
            {
                UpdateMouseLook();
                rotation = Quaternion.Euler(look.y, look.x, 0f);
                return true;
            }

            rotation = Quaternion.identity;
            var s = AttitudeSensor.current;
            var q = s != null && s.enabled ? s.attitude.ReadValue() : default;
            if (q.x == 0f && q.y == 0f && q.z == 0f && q.w == 0f)
            {
                // No reading (yet): keep asking for the sensor; give up visibly after the timeout.
                if (s == null || !s.enabled) EnableSensor();
                firstReadingTime = -1f;
                if (status != HeadPoseStatus.Ready && Time.unscaledTime - startTime > sensorTimeout) status = HeadPoseStatus.Unavailable;
                return false;
            }

            // Android rotation vector (right-handed, Z out of the screen) to Unity (left-handed, Y up).
            // The rotation vector is in the device's natural frame (x right, y to the top, z out of the screen), so this
            // looks out of the back with the natural top up; the screen's own rotation then rolls the view to match.
            var r = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(q.x, q.y, -q.z, -q.w)
                    * Quaternion.Euler(0f, 0f, matchScreenRotation ? -90f * DisplayRotation() : 0f)
                    * Quaternion.Euler(mountCorrection);
            if (status != HeadPoseStatus.Ready)
            {
                // Readings are coming in: give them a moment to settle before trusting (and centring on) them.
                status = HeadPoseStatus.Starting;
                if (firstReadingTime < 0f) firstReadingTime = Time.unscaledTime;
                if (Time.unscaledTime - firstReadingTime < settleSeconds) return false;
                status = HeadPoseStatus.Ready;
                centred = !recenterOnStart;
            }
            if (!centred) { yawOffset = r.eulerAngles.y; centred = true; }
            rotation = Quaternion.Euler(0f, -yawOffset, 0f) * r;
            return true;
        }

        /// <summary>How the screen is turned from the device's natural orientation (checked once a second).</summary>
        int DisplayRotation()
        {
            if (Time.unscaledTime < nextRotationCheck) return displayRotation;
            nextRotationCheck = Time.unscaledTime + 1f;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var windows = activity.Call<AndroidJavaObject>("getWindowManager");
                using var display = windows.Call<AndroidJavaObject>("getDefaultDisplay");
                displayRotation = display.Call<int>("getRotation") & 3;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"GazeSurface: couldn't read the screen rotation ({e.Message}); assuming the natural one.");
                nextRotationCheck = float.MaxValue;
            }
#endif
            return displayRotation;
        }

        public override void Recenter()
        {
            if (Application.isEditor) { look.x = 0f; return; }
            centred = false;
        }

        void UpdateMouseLook()
        {
            float dt = Time.unscaledDeltaTime;
            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                var d = mouse.delta.ReadValue();
                look.x += d.x * mouseSensitivity;
                look.y -= d.y * mouseSensitivity;
            }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.isPressed) look.x -= keySpeed * dt;
                if (kb.rightArrowKey.isPressed) look.x += keySpeed * dt;
                if (kb.upArrowKey.isPressed) look.y -= keySpeed * dt;
                if (kb.downArrowKey.isPressed) look.y += keySpeed * dt;
            }
            look.y = Mathf.Clamp(look.y, -80f, 85f);
        }
    }
}
