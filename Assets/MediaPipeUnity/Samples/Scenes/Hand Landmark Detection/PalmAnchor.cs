using UnityEngine;
using Mediapipe.Unity;
using Mediapipe.Unity.CoordinateSystem;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public class PalmAnchor : MonoBehaviour
{
    [SerializeField] private HandLandmarkerRunner handRunner;
    [SerializeField] private HandLandmarkerResultAnnotationController annotationController;

    [SerializeField] private RectTransform cameraDisplay;

    [SerializeField] private Camera arCamera;

    [SerializeField] private float distanceFromCamera = 10f;

    public bool IsTracked { get; private set; }
    public Vector3 WorldPosition { get; private set; }

    public float PalmWorldLength {get; private set;} = 1f;

    public Camera ArCamera => arCamera;

    private readonly Vector3[] _landmarks = new Vector3[21];
    private Canvas _canvas;

    private void Awake()
    {
        if(arCamera == null)
        {
            arCamera = Camera.main;
        }

        if(cameraDisplay != null)
        {
            _canvas = cameraDisplay.GetComponentInParent<Canvas>();
        }
    }

    // Update is called once per frame
    private void Update()
    {
        IsTracked = false;

        if(handRunner == null || cameraDisplay == null || arCamera == null)
        {
            return;
        }

        if(!handRunner.TryGetPalmCenter(out Vector3 palm))
        {
            return;
        }
        WorldPosition = NormalizedToWorld(palm.x, palm.y);

        if(handRunner.TryGetLandmarks(_landmarks))
        {
            Vector3 wrist = NormalizedToWorld(_landmarks[0].x, _landmarks[0].y);
            Vector3 middleKnuckle = NormalizedToWorld(_landmarks[9].x, _landmarks[9].y);
            PalmWorldLength = Vector3.Distance(wrist, middleKnuckle);
        }
        IsTracked = true;
    }

    private Vector3 NormalizedToWorld(float x, float y)
    {
        RotationAngle rotation = annotationController != null? annotationController.rotationAngle: RotationAngle.Rotation0;
        bool mirrored = annotationController != null && annotationController.isMirrored;

        Vector3 local = ImageCoordinate.ImageNormalizedToPoint(cameraDisplay.rect, x, y, rotation, mirrored);
        Vector3 uiWorld = cameraDisplay.TransformPoint(local);

        Camera uiCamera = (_canvas != null && _canvas.renderMode != RenderMode.ScreenSpaceOverlay) ? _canvas.worldCamera : null;
        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, uiWorld);

        return arCamera.ScreenPointToRay(screenPoint).GetPoint(distanceFromCamera);
    }
}
