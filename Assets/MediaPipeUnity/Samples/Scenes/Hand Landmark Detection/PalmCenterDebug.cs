using UnityEngine;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public class PalmCenterDebug : MonoBehaviour
{

    [SerializeField] private HandLandmarkerRunner handrunner;

    private void Update()
    {
        if(handrunner == null)
        {
            return;
        }

        if(handrunner.TryGetPalmCenter(out Vector3 palmCenter))
        {
            Debug.Log("Palm Center: " + palmCenter);
        }
    }
}
