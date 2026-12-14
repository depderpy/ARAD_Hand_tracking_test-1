using UnityEngine;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public class PalmMarkerFollower : MonoBehaviour
{
    [SerializeField] private HandLandmarkerRunner handRunner;

    [SerializeField] private RectTransform cameraDisplay;
    [SerializeField] private RectTransform palmMarker;
    // Update is called once per frame
    private void Update()
    {
        if (handRunner == null || cameraDisplay == null || palmMarker == null)
        {
            return;
        }

        if(handRunner.TryGetPalmCenter(out Vector3 palmCenter))
        {
            Rect displayRect = cameraDisplay.rect;

            float localX = (palmCenter.x - 0.5f) * displayRect.width;
            float localY = (0.5f - palmCenter.y) * displayRect.height;

            

            palmMarker.anchoredPosition = new Vector2(localX,localY);

            palmMarker.gameObject.SetActive(true);
        }
        else 
        {
            palmMarker.gameObject.SetActive(false);
        }

    }
}
