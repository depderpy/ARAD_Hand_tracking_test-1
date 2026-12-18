using System.Collections;
using UnityEngine;
using UnityEngine.UI;


public class StartMenuController : MonoBehaviour
{

    [SerializeField] private CanvasGroup startPanel;
    [SerializeField] private Button startButton;       
    [SerializeField] private GameObject hintText;

    [SerializeField] private GameObject[] enableOnStart;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound;
    [SerializeField] private float pressScale = 0.9f;  
    [SerializeField] private float pressTime = 0.08f;  
    [SerializeField] private float fadeTime = 0.4f;


    private bool _started;

    private void Awake()
    {
        // Keep the gesture system off until the user taps Start.
        foreach (GameObject obj in enableOnStart)
        {
            if (obj != null) obj.SetActive(false);
        }

        if (hintText != null) hintText.SetActive(false);

        startPanel.alpha = 1f;
        startPanel.interactable = true;
        startPanel.blocksRaycasts = true;

        // When the button is clicked, run OnStartPressed.
        startButton.onClick.AddListener(OnStartPressed);
    }

    private void OnDestroy()
    {
        if (startButton != null) startButton.onClick.RemoveListener(OnStartPressed);
    }

    private void OnStartPressed()
    {
        if (_started) return;   // ignore extra taps
        _started = true;

        if (audioSource != null && clickSound != null)
        {
            audioSource.PlayOneShot(clickSound);   // click sound feedback
        }

        StartCoroutine(StartSequence());
    }

    private IEnumerator StartSequence()
    {
        startPanel.interactable = false;   // stop further clicks during the animation

        //Squash the button down, then back up (press feedback).
        Transform button = startButton.transform;
        Vector3 normalSize = button.localScale;
        yield return ScaleOverTime(button, normalSize * pressScale, pressTime);
        yield return ScaleOverTime(button, normalSize, pressTime);

        //Fade the whole menu out.
        float elapsed = 0f;
        while (elapsed < fadeTime)
        {
            // wait one frame
            elapsed += Time.deltaTime;
            startPanel.alpha = 1f - (elapsed / fadeTime);
            yield return null;   
        }
        startPanel.alpha = 0f;
        startPanel.blocksRaycasts = false;
        startPanel.gameObject.SetActive(false);

        // Switch the gesture system on and show the hint.
        foreach (GameObject obj in enableOnStart)
        {
            if (obj != null) obj.SetActive(true);
        }

        if (hintText != null) hintText.SetActive(true);
    }

    // Smoothly changes an object's size to 'target' over 'duration' seconds.
    private IEnumerator ScaleOverTime(Transform target, Vector3 targetScale, float duration)
    {
        Vector3 startScale = target.localScale;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            target.localScale = Vector3.Lerp(startScale, targetScale, elapsed / duration);
            yield return null;
        }

        target.localScale = targetScale;
    }
}
