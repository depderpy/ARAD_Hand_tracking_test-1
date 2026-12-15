using UnityEngine;
using UnityEngine.Events;
using Mediapipe.Unity;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public enum HandGesture
{
    None,
    Unknown,
    Fist,
    OpenPalm,
    OpenWrongAngle
}

public class HandGestureDetector : MonoBehaviour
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

    //Makes sure that only when the palm MUST face up .1= flat and facing stright up, 0 = upright or sideways, negative number = facing down
    [SerializeField] private bool requirePalmUp = true;

    //This is how much the palm must face up so .1 = falt and facing straight up, 0 = upright or sideways, negative = facing down
    [SerializeField, Range(-1f, 1f)] private float minPalmUp = 0.45f;


    // if 'palm ---> camera' shows a negative number when the palm faces the camera
    [SerializeField] private bool invertPalmNormal = false;

    //How many frames the gesture must be seen in before it counts
    [SerializeField] private int stableFrames = 4;

    //Time between 2 fists to open palm triggers
    [SerializeField] private float triggerCooldown = 0.5f;


    public UnityEvent onFistToOpen;
    public UnityEvent onOpenToFist;
    public UnityEvent onPalmTurnedAway;
    public UnityEvent onHandLost;

    [SerializeField] private bool showDebugOnScreen = true;
    [SerializeField] private bool logTransitions = true;

    public HandGesture CurrentGesture { get; private set; } = HandGesture.None;
    public int ExtendedCount { get; private set; }
    public int CurledCount { get; private set; }
    public bool IsRightHand { get; private set; }
    public float PalmUp { get; private set; }
    public float PalmToCamera { get; private set; }

    private static readonly int[] Tips = { 8, 12, 16, 20 };
    private static readonly int[] Pips = { 6, 10, 14, 18 };
    private static readonly string[] FingerNames = { "Index", "Middle", "Ring", "Pinky" };

    private readonly Vector3[] _landmarks = new Vector3[21];
    private readonly Vector3[] _world = new Vector3[21];
    private readonly float[] _ratios = new float[4];
    private bool _hasWorld;
    private float _aspect = 1f;
    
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

        //This counts how many frames in a row we see the same raw gesture.
        if(raw == _candidate)
        {
            _candidateFrames++;
        }
        else
        {
            _candidate = raw;
            _candidateFrames = 1;
        }

        //Unknown will replace the current gesture of the hand is half open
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
            _hasWorld = false;
            return HandGesture.None;
        }

        _hasWorld = handRunner.TryGetHandPose(_world, out bool isRight);

        if(_hasWorld)
        {
            IsRightHand = isRight;
            UpdatePalmOrientation();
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

        Vector3 wrist= Point(0);
        
        int extended = 0;
        int curled = 0;

        for(int i = 0; i < 4; i++)
        {
            float wristToTip = Vector3.Distance(wrist, Point(Tips[i]));
            float wristToPip = Vector3.Distance(wrist, Point(Pips[i]));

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
            if(!requirePalmUp)
            {
                return HandGesture.OpenPalm;
            }

            if(!_hasWorld)
            {
                return HandGesture.Unknown;
            }

            return PalmUp >= minPalmUp ? HandGesture.OpenPalm : HandGesture.OpenWrongAngle;
        }
        
        if(curled >= fingersForFist)
        {
            return HandGesture.Fist;
        }

        return HandGesture.Unknown;
    }

    private void UpdatePalmOrientation()
    {
        Vector3 wrist = _world[0];
        Vector3 indexKnuckle = _world[5];
        Vector3 pinkyKnuckle = _world[17];

        Vector3 normal = Vector3.Cross(indexKnuckle - wrist, pinkyKnuckle - wrist);

        if(IsRightHand)
        {
            normal = -normal;
        }

        if(invertPalmNormal)
        {
            normal = -normal;
        }

        if(normal.sqrMagnitude < 1e-12f)
        {
            PalmUp = 0f;
            PalmToCamera = 0f;
            return;
        }

        normal.Normalize();

        PalmUp = Vector3.Dot(normal, Vector3.down);
        PalmToCamera = Vector3.Dot(normal, Vector3.back);

    }

    private Vector3 Point(int index)
    {
        if(_hasWorld)
        {
            return _world[index];
        }

        Vector3 p = _landmarks[index];
        return new Vector3(p.x * _aspect, p.y, p.z * _aspect);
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

        string text = $"Gesture: {CurrentGesture}\n" + $"Raw: {_candidate}\n" + $"Extended: {ExtendedCount}/4 Curled{CurledCount}/4 \n" + $"Hand: {(IsRightHand ? "Right": "Left")} 3D data: {(_hasWorld ? "yes" : "No")} \n"
        + $"Palm up: {PalmUp:F2} (Need {minPalmUp:F2})\n" + $"Palm ---> Camera: {PalmToCamera:F2} \n" ;

        for(int i = 0; i < 4; i++)
        {
            text += $"{FingerNames[i]}: {_ratios[i]: F2}\n";
        }

        GUI.Box(new Rect(10,10,340,230), text, _debugStyle);
    }
}

