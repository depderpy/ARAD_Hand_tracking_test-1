using UnityEngine;
using System.Collections;
using UnityEngine.Events;

public class PalmCharacterSpawner : MonoBehaviour
{
    [SerializeField] private HandGestureDetector gestureDetector;
    [SerializeField] private PalmAnchor palmAnchor;

    [SerializeField] private GameObject characterPrefab;

    [SerializeField] private float sizeRelativeToPalm = 0.8f;

    [SerializeField] private float liftFactor = 0.5f;
    
    [SerializeField, Range(0f, 0.95f)] private float positionSmoothing = 0.6f;

    [SerializeField, Range(0f, 0.95f)] private float sizeSmoothing = 0.8f;

    [SerializeField] private float autoHideAfter = 0f;

    [SerializeField] private float popDuration = 0.25f;

    [SerializeField] private Color placeholderColor = new Color(0.3f, 0.9f, 1f);

    [SerializeField] private float placeholderSpin = 45f;

    private GameObject _instance;
    private bool _isPlaceholder;
    private float _modelHeight = 1f;

    private bool _visible;
    private float _shownAt;
    private Vector3 _smoothedPosition;
    private float _smoothedSize;
    private float _popScale;
    private float _spinAngle;
    private Coroutine _popRoutine;

    public UnityEvent onCharacterShown;
    public UnityEvent onCharacterHidden;

    public bool IsCharacterVisible => _visible;
    

    private void OnEnable()
    {
        if(gestureDetector == null)
        {
            return;
        }

        gestureDetector.onFistToOpen.AddListener(Show);
        gestureDetector.onOpenToFist.AddListener(Hide);
        gestureDetector.onHandLost.AddListener(Hide);
        gestureDetector.onPalmTurnedAway.AddListener(Hide);
    }

    private void OnDisable()
    {
        if(gestureDetector == null)
        {
            return;
        }

        gestureDetector.onFistToOpen.RemoveListener(Show);
        gestureDetector.onOpenToFist.RemoveListener(Hide);
        gestureDetector.onHandLost.RemoveListener(Hide);
        gestureDetector.onPalmTurnedAway.RemoveListener(Hide);
    }

    private void Show()
    {
        if(_visible || palmAnchor == null || !palmAnchor.IsTracked)
        {
            return;
        }

        EnsureInstance();

        _visible = true;
        _shownAt = Time.time;

        _smoothedSize = palmAnchor.PalmWorldLength * sizeRelativeToPalm;
        _smoothedPosition = TargetPosition(_smoothedSize);

        _instance.SetActive(true);
        StartPop(0f,1f,false);

        onCharacterShown?.Invoke();
    }

    public void Hide()
    {
        if(!_visible || _instance == null)
        {
            return;
        }
        _visible = false;
        StartPop(_popScale,0f,true);

        onCharacterHidden?.Invoke();
    }

    private void LateUpdate()
    {
        if(_instance == null || !_instance.activeSelf)
        {
            return;
        }

        Transform cam = palmAnchor.ArCamera.transform;

        if(palmAnchor.IsTracked)
        {
            float targetSize = palmAnchor.PalmWorldLength * sizeRelativeToPalm;
            _smoothedSize = Mathf.Lerp(targetSize, _smoothedSize, sizeSmoothing);
            _smoothedPosition = Vector3.Lerp(TargetPosition(_smoothedSize), _smoothedPosition, positionSmoothing);
        }

        _instance.transform.position = _smoothedPosition;
        _instance.transform.localScale = Vector3.one * (_smoothedSize / _modelHeight) * _popScale;

        // THis makes the character face the camera
        Quaternion faceCamera = Quaternion.LookRotation(-cam.forward, cam.up);

        if(_isPlaceholder && placeholderSpin != 0f)
        {
            _spinAngle += placeholderSpin * Time.deltaTime;
            faceCamera *= Quaternion.Euler(0f, _spinAngle, 0f);
        }

        _instance.transform.rotation = faceCamera;

        if(_visible && autoHideAfter > 0f && Time.time - _shownAt >= autoHideAfter)
        {
            Hide();
        }
    }

    private Vector3 TargetPosition(float size)
    {
        Vector3 up = palmAnchor.ArCamera.transform.up;
        return palmAnchor.WorldPosition + up * (size * liftFactor);
    }

    private void EnsureInstance()
    {
        if(_instance != null)
        {
            return;
        }

        if(characterPrefab != null)
        {
            _instance = Instantiate(characterPrefab);
            _isPlaceholder = false;
        }
        else 
        {
            //This is mainly for testing before i get the model inside
            _instance = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _instance.name ="PlaceHolder";
            Destroy(_instance.GetComponent<Collider>());
            _instance.GetComponent<Renderer>().material.color = placeholderColor;
            _isPlaceholder = true;
        }

        _instance.transform.rotation = Quaternion.identity;
        _instance.transform.localScale = Vector3.one;
        _modelHeight = MeasureHeight(_instance);
        _instance.SetActive(false);
    }

    private static float MeasureHeight(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if(renderers.Length == 0 )
        {
            return 1f;
        }

        Bounds bounds = renderers[0].bounds;
        for(int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds.size.y > 0.0001f ? bounds.size.y : 1f;
    }

    private void StartPop(float from, float to, bool deactivateAtEnd)
    {
        if(_popRoutine != null)
        {
            StopCoroutine(_popRoutine);
        }

        _popRoutine = StartCoroutine(Pop(from, to, deactivateAtEnd));
    }

    private IEnumerator Pop(float from, float to, bool deactivateAtEnd)
    {
        bool growing = to > from;
        float t = 0f;

        while (t < popDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / popDuration);
            float eased = growing ? EaseOutBack(k) : k * k;
            _popScale = Mathf.LerpUnclamped(from, to , eased);
            yield return null;
        }

        _popScale = to;
        _popRoutine = null;

        if(deactivateAtEnd && _instance != null)
        {
            _instance.SetActive(false);
        }
    }

    private static float EaseOutBack(float x )
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    
}
