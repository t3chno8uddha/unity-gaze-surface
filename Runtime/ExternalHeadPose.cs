using UnityEngine;

namespace GazeSurface
{
    /// <summary>
    /// Head rotation pushed in by the glasses' own SDK (or a native plugin). Call SetRotation from C#, or
    /// UnitySendMessage("Glasses Rig", "OnHeadRotation", "x,y,z,w") from Java/Kotlin, with the rotation already in
    /// Unity's convention (left-handed, Y up, Z forward). Falls back to <see cref="fallback"/> until the first value.
    /// </summary>
    public class ExternalHeadPose : HeadPoseSource
    {
        public HeadPoseSource fallback;
        Quaternion rotation = Quaternion.identity, offset = Quaternion.identity;
        bool hasValue;

        public void SetRotation(Quaternion r) { rotation = r; hasValue = true; }

        public override HeadPoseStatus Status =>
            hasValue ? HeadPoseStatus.Ready : fallback != null && fallback != this ? fallback.Status : HeadPoseStatus.Starting;
        public override string StatusMessage =>
            hasValue ? null : fallback != null && fallback != this ? fallback.StatusMessage : GyroHeadPose.StartingMessage;

        /// <summary>For UnitySendMessage: "x,y,z,w" (invariant culture).</summary>
        public void OnHeadRotation(string xyzw)
        {
            var p = xyzw.Split(',');
            if (p.Length != 4) return;
            var c = System.Globalization.CultureInfo.InvariantCulture;
            SetRotation(new Quaternion(float.Parse(p[0], c), float.Parse(p[1], c), float.Parse(p[2], c), float.Parse(p[3], c)));
        }

        public override bool TryGetRotation(out Quaternion r)
        {
            if (!hasValue)
            {
                if (fallback != null && fallback != this) return fallback.TryGetRotation(out r);
                r = Quaternion.identity;
                return false;
            }
            r = offset * rotation;
            return true;
        }

        public override void Recenter()
        {
            if (!hasValue) { if (fallback != null && fallback != this) fallback.Recenter(); return; }
            offset = Quaternion.Euler(0f, -rotation.eulerAngles.y, 0f);
        }
    }
}
