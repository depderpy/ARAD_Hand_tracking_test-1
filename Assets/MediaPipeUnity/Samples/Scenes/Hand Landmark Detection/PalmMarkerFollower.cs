using UnityEngine;
using Mediapipe.Unity;
using Mediapipe.Unity.CoordinateSystem;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

// Moves a UI marker so it sits on the palm centre calculated by HandLandmarkerRunner.
//
// Setup (scene "Hand Landmark Detection"):
//   - Palm Marker must be a CHILD of "Annotatable Screen" (the RawImage that shows the webcam),
//     not of Main Canvas. Anchors and pivot at (0.5, 0.5).
//   - Camera Display = "Annotatable Screen".
//   - Annotation Controller = "Annotation Layer" (we copy its mirroring/rotation so the marker
//     lines up with the white/cyan landmark dots exactly).
public class PalmMarkerFollower : MonoBehaviour
{
    [Header("MediaPipe")]
    [SerializeField] private HandLandmarkerRunner handRunner;
    [SerializeField] private HandLandmarkerResultAnnotationController annotationController;

    [Header("UI")]
    [SerializeField] private RectTransform cameraDisplay; // Annotatable Screen
    [SerializeField] private RectTransform palmMarker;

    [Header("Smoothing")]
    [Tooltip("0 = no smoothing. Higher = steadier but laggier.")]
    [Range(0f, 0.95f)]
    [SerializeField] private float smoothing = 0.5f;

    private Vector2 _smoothedPosition;
    private bool _wasVisible;

    private void Update()
    {
        if (handRunner == null || cameraDisplay == null || palmMarker == null)
        {
            return;
        }

        if (handRunner.TryGetPalmCenter(out Vector3 palmCenter))
        {
            // Use the same mirroring/rotation the plugin uses to draw its landmarks.
            RotationAngle rotation = annotationController != null ? annotationController.rotationAngle : RotationAngle.Rotation0;
            bool mirrored = annotationController != null && annotationController.isMirrored;

            // Converts normalised MediaPipe coords (0..1, Y down) into a local point
            // inside the camera display's rectangle.
            Vector3 local = ImageCoordinate.ImageNormalizedToPoint(cameraDisplay.rect, palmCenter.x, palmCenter.y, rotation, mirrored);
            Vector2 target = new Vector2(local.x, local.y);

            // Snap on first frame, then smooth to reduce jitter.
            _smoothedPosition = _wasVisible ? Vector2.Lerp(target, _smoothedPosition, smoothing) : target;

            //This is what's moving the green square to the actual calculated position.
            palmMarker.anchoredPosition = _smoothedPosition;

            
            palmMarker.gameObject.SetActive(false);
            _wasVisible = true;
        }
        else
        {
            palmMarker.gameObject.SetActive(false);
            _wasVisible = false;
        }
    }
}
