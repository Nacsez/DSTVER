using System.Numerics;

namespace DSTVER.Core.Rendering.Camera;

/// <summary>
/// Resolves an arbitrary orbit orientation to the nearest named part face. Roll is
/// intentionally ignored: the viewed face is determined only by gaze direction.
/// </summary>
public static class OrientationFaceResolver
{
    public static CanonicalCameraView GetNearestFace(CameraOrientation orientation)
    {
        ArgumentNullException.ThrowIfNull(orientation);

        CanonicalCameraView nearest = CanonicalCameraView.Front;
        float bestAlignment = float.NegativeInfinity;
        foreach (CanonicalCameraView candidate in Enum.GetValues<CanonicalCameraView>())
        {
            Vector3 candidateForward = CameraOrientation.ForCanonicalView(candidate).Forward;
            float alignment = Vector3.Dot(orientation.Forward, candidateForward);
            if (alignment > bestAlignment)
            {
                bestAlignment = alignment;
                nearest = candidate;
            }
        }

        return nearest;
    }
}
