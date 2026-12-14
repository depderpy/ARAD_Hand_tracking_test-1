using UnityEngine;
using UnityEngine.Events;
using Mediapipe.Unity;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public enum HandGesture
{
    None,
    Unknown,
    Fist,
    OpenPalm
}

public class HandGestrueDetector : MonoBehaviour
{

    [SerializeField] private HandLandmarkerRunner handRunner;
    [SerializeField] private HandLandmarkerResultAnnotationController annotationController;

    // At or above this ratio the finger counts as extended
    [SerializeField] private float extendedRatio = 1.25f;

    //At or below this ratio the finger counts as curled
    [SerializeField] private float curledRatio = 1.0f;

    //How many of the 4 fingers must be extended to count as an Open Palm
    [SerializeField, Range(1, 4)] private int fingersForOpen = 4;

    //How many of the 4 fingers must be curled to count as a fist
    [SerializeField, Range(1, 4)] private int fingersForFist = 3;

    //How many frames the gesture must be seen in before it counts
    [SerializeField] private int stableFrames = 4;

    //Time between 2 fists to open palm triggers
    [SerializeField] private float triggerCooldown = 0.5f;


    public UnityEvent onFistToOpen;
    public UnityEvent onOpenToFist;
    public UnityEvent onHandLost;

    [SerializeField] private bool showDebugOnScreen = true;
    [SerializeField] private bool logTransitions = true;

    public HandGesture CurrentGesture { get; private set; } = HandGesture.None;
    public int ExtendedCount { get; private set; }
    public int CurledCount { get; private set; }

    private static readonly int[] Tips = { 8, 12, 16, 20 };
    private static readonly int[] Pips = { 6, 10, 14, 18 };
    private static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky" };

    private readonly Vector3[] _landmarks = new Vector3[21];
    private readonly float[] _ratios = new float[4];

    private HandGesture _candidate = HandGesture.None;
    private int _candidateFrames;
    private float _lastTriggerTime = -999f;
    private GUIStyle _debugStyle;

    // Update is called once per frame
    private void Update()
    {
        if(handRunner == null)
        {
            return;
        }

        HandGesture raw = ClassifyCurrentFrame();

        if(raw == _candidate)
        {
            _candidateFrames++;
        }
        else
        {
            _candidate = raw;
            _candidateFrames = 1;
        }

        if(_candidateFrames >= stableFrames && _candidate != CurrentGesture && _candidate != HandGesture.Unknown)
        {
            ChangeGesture(_candidate);
        }

    }

    private HandGesture ClassifyCurrentFrame()
    {
        if(!handRunner.TryGetLandmarks(_landmarks))
        {
            ExtendedCount = 0;
            CurledCount = 0;
            return HandGesture.None;
        }

        float aspect = 1f;
        if(annotationController != null)
        {
            Vector2Int size = annotationController.imageSize;
            if(size.x > 0 && size.y > 0)
            {
                aspect = (float)size.x / size.y;
            }
        }

        Vector3 wrist= ToEvenScale(_landmarks[0], aspect);
        
        int extended = 0;
        int curled = 0;

        for(int i = 0; i < 4; i++)
        {
            Vector3 tip = ToEvenScale(_landmarks[Tips[i]], aspect);
            Vector3 pip = ToEvenScale(_landmarks[Pips[i]], aspect);

            float wristToTip = Vector3.Distance(wrist, tip);
            float wristToPip = Vector3.Distance(wrist, pip);

            float ratio = wristToPip > 0.00001f ? wristToTip / wristToPip: 0f;
            _ratios[i] = ratio;

            if(ratio >= extendedRatio)
            {
                extended++;
            }
            else if (ratio <= curledRatio)
            {
                curled++;
            }
        }

        ExtendedCount = extended;
        CurledCount = curled;

        if(extended >= fingersForOpen)
        {
            return HandGesture.OpenPalm;
        }

        if(curled >= fingersForFist)
        {
            return HandGesture.Fist;
        }

        return HandGesture.Unknown;
    }

    private void ChangeGesture(HandGesture next)
    {
        HandGesture previous = CurrentGesture;
        CurrentGesture = next;

        if(logTransitions)
        {
            Debug.Log($"Gesture {previous} ---> {next}");
        }

        if(previous == HandGesture.Fist && next == HandGesture.OpenPalm)
        {
            if(Time.time - _lastTriggerTime >= triggerCooldown)
            {
                _lastTriggerTime = Time.time;
            }
            if(logTransitions)
            {
                Debug.Log("Gesture FIST ---> OPEN PALM TRIGGERED");
            }
            onFistToOpen?.Invoke();
        }
        else if (previous == HandGesture.OpenPalm && next == HandGesture.Fist)
        {
            onOpenToFist?.Invoke();
        }
        else if(next == HandGesture.None)
        {
            onHandLost?.Invoke();
        }
    }
    private static Vector3 ToEvenScale(Vector3 p, float aspect)
    {
        return new Vector3 (p.x * aspect, p.y, p.z * aspect);
    }

    private void OnGUI()
    {
        if(!showDebugOnScreen)
        {
            return;
        }

        if(_debugStyle == null)
        {
            _debugStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize =22, alignment = TextAnchor.UpperLeft
            };
        }

        string text = $"Gesture: {CurrentGesture}\n" + $"Raw: {_candidate}\n" + $"Extended: {ExtendedCount}/4 Curled{CurledCount}/4 \n";

        for(int i = 0; i < 4; i++)
        {
            text += $"{FingerNames[i]}: {_ratios[i]: F2}\n";
        }

        GUI.Box(new Rect(10,10,340,230), text, _debugStyle);
    }
}

