using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class MusicToggleButton : MonoBehaviour
{

    [SerializeField] private AudioSource musicSource;
    [SerializeField] private PalmCharacterSpawner spawner;
    [SerializeField] private bool musicEnabled = true;

    [SerializeField] private Button musicButton;        
    [SerializeField] private TMP_Text buttonLabel;      
    [SerializeField] private Image buttonImage;         
    [SerializeField] private string onText = "Music: ON";
    [SerializeField] private string offText = "Music: OFF";
    

    // green when on
    [SerializeField] private Color onColor = new Color(0.45f, 0.85f, 0.55f);  

    //Gray when off
    [SerializeField] private Color offColor = new Color(0.65f, 0.65f, 0.65f);

    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip clickSound;

    private bool _isOn;
    private bool _hasStartedOnce;
    private bool _isPaused;


    private void Awake()
    {
        musicButton.onClick.AddListener(ToggleMusic);
        
        if (spawner != null)
        {
            spawner.onCharacterShown.AddListener(OnCharacterShown);
            spawner.onCharacterHidden.AddListener(OnCharacterHidden);
        }
    }

    private void OnDestroy()
    {
        if (musicButton != null) musicButton.onClick.RemoveListener(ToggleMusic);

        if (spawner != null)
        {
            spawner.onCharacterShown.RemoveListener(OnCharacterShown);
            spawner.onCharacterHidden.RemoveListener(OnCharacterHidden);
        }
    }

    public void ToggleMusic()
    {

        musicEnabled = !musicEnabled;
        UpdateButton();

        if (sfxSource != null && clickSound != null)
        {
            sfxSource.PlayOneShot(clickSound);
        }

        if (musicSource == null) return;

    
            musicSource.Stop();
            _isPaused = false;

        if (musicEnabled && spawner != null && spawner.IsCharacterVisible)
        {
            // turned ON while she's dancing: start now
            musicSource.Play();   
        }
    }

    private void OnCharacterShown()
    {
        if (!musicEnabled || musicSource == null)
        return;

        if(_isPaused)
        {
            musicSource.UnPause();
            _isPaused = false;
        }

        else if (!musicSource.isPlaying)
        {
            musicSource.Play();
        }
    }

    private void OnCharacterHidden()
    {
        if (musicSource != null)
        {
            musicSource.Pause();
            _isPaused = true;
        }
    }

    // Feedback: the label and colour always show the current setting.
    private void UpdateButton()
    {
        if (buttonLabel != null) buttonLabel.text = musicEnabled ? onText : offText;
        if (buttonImage != null) buttonImage.color = musicEnabled ? onColor : offColor;
    }


    
}
