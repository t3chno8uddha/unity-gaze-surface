using UnityEngine;

namespace GazeSurface
{
    /// <summary>
    /// Where the head's orientation comes from (3DoF: rotation only). Use
    /// GyroHeadPose (the Android rotation sensor, with mouse look in the Editor) or ExternalHeadPose (fed by the
    /// glasses' own SDK), or derive your own. HeadPoseDriver applies it to the camera.
    /// </summary>
    public enum HeadPoseStatus { Starting, Ready, Unavailable }

    public abstract class HeadPoseSource : MonoBehaviour
    {
        /// <summary>Starting: waiting for the sensor to deliver settled readings. Unavailable: none is coming.</summary>
        public virtual HeadPoseStatus Status => HeadPoseStatus.Ready;

        /// <summary>A line for the player while Status isn't Ready (null when it is).</summary>
        public virtual string StatusMessage => null;

        /// <summary>Head rotation in the app's world (Y up). False while no reading is available.</summary>
        public abstract bool TryGetRotation(out Quaternion rotation);

        /// <summary>Makes the direction the head faces now the world's forward (yaw only).</summary>
        public virtual void Recenter() { }
    }
}
