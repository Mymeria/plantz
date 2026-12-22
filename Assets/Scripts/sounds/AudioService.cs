using UnityEngine;

/// <summary>Los tres volúmenes que el jugador puede ajustar.</summary>
public enum VolumeChannel
{
    Master = 0,  // general: afecta a todo
    Sfx = 1,     // efectos de sonido (siembra, herramientas...)
    Ambient = 2  // ambiente (viento, lago...)
}

/// <summary>
/// Servicio de audio del juego:
///  - Guarda los volúmenes (general / efectos / ambiente) y los recuerda entre partidas (PlayerPrefs).
///  - Reproduce efectos de sonido con una reserva de "voces" (AudioSource), de modo que varios efectos
///    pueden sonar a la vez sin cortarse entre sí.
///
/// Se usa con métodos estáticos (AudioService.PlaySfx(...), AudioService.SetVolume(...)), así quien lo usa
/// no necesita una referencia a la escena. Debe haber UNA en la escena.
/// </summary>
[DefaultExecutionOrder(-95)]
public class AudioService : MonoBehaviour
{
    public static AudioService Instance { get; private set; }

    [Header("Volúmenes iniciales (0-1)")]
    [Tooltip("Se usan la primera vez que se juega; después se recuerda lo que el jugador eligió.")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float ambientVolume = 1f;

    [Header("Guardado")]
    [Tooltip("Recordar los volúmenes que elige el jugador entre partidas.")]
    [SerializeField] private bool saveVolumes = true;

    [Header("Efectos de sonido")]
    [Tooltip("Cuántos efectos pueden sonar al mismo tiempo.")]
    [SerializeField, Range(1, 32)] private int sfxVoices = 8;

    private const string PrefsPrefix = "Volume_";

    private AudioSource[] _voices;
    private int _nextVoice;
    private static bool _warnedMissing;

    /// <summary>Volumen del ambiente antes del control general del AudioListener. 1 si no hay AudioService.</summary>
    public static float AmbientVolume => Instance != null ? Instance.ambientVolume : 1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[AudioService] Hay más de un AudioService en la escena. Se destruye el duplicado.", this);
            Destroy(this);
            return;
        }
        Instance = this;

        LoadVolumes();
        AudioListener.volume = masterVolume;

        // Reserva de voces: AudioSources 2D (sin atenuación por distancia) creadas como hijos.
        _voices = new AudioSource[sfxVoices];
        for (int i = 0; i < sfxVoices; i++)
        {
            var voiceObject = new GameObject($"SfxVoice_{i}");
            voiceObject.transform.SetParent(transform, false);

            AudioSource voice = voiceObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            _voices[i] = voice;
        }
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        AudioListener.volume = 1f;
        Instance = null;
        PlayerPrefs.Save(); // asegura que los volúmenes quedan guardados
    }

    // Con "Enter Play Mode Options" los estáticos conservarían su valor entre partidas.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _warnedMissing = false;

    // =====================================================================================
    //  API ESTÁTICA
    // =====================================================================================

    /// <summary>
    /// Reproduce un efecto de sonido (2D, se oye igual en toda la pantalla).
    /// 'pitchVariation' = 0 repite el sonido EXACTO cada vez; con 0.05 varía un poco el tono para no cansar.
    /// </summary>
    public static void PlaySfx(AudioClip clip, float volume = 1f, float pitchVariation = 0f)
    {
        if (clip == null) return;

        if (Instance == null)
        {
            if (!_warnedMissing)
            {
                _warnedMissing = true;
                Debug.LogWarning("[AudioService] No hay un AudioService en la escena: los efectos de sonido no se reproducirán.");
            }
            return;
        }
        Instance.PlayOnFreeVoice(clip, volume, pitchVariation);
    }

    /// <summary>Volumen actual de un canal (0-1). 1 si no hay AudioService.</summary>
    public static float GetVolume(VolumeChannel channel)
    {
        if (Instance == null) return 1f;
        switch (channel)
        {
            case VolumeChannel.Sfx: return Instance.sfxVolume;
            case VolumeChannel.Ambient: return Instance.ambientVolume;
            default: return Instance.masterVolume;
        }
    }

    /// <summary>Cambia el volumen de un canal (0-1) y lo recuerda para la próxima partida.</summary>
    public static void SetVolume(VolumeChannel channel, float value)
    {
        if (Instance == null) return;
        value = Mathf.Clamp01(value);

        switch (channel)
        {
            case VolumeChannel.Sfx: Instance.sfxVolume = value; break;
            case VolumeChannel.Ambient: Instance.ambientVolume = value; break;
            default:
                Instance.masterVolume = value;
                AudioListener.volume = value;
                break;
        }

        if (Instance.saveVolumes) PlayerPrefs.SetFloat(PrefsPrefix + channel, value);
    }

    // =====================================================================================
    //  INTERNO
    // =====================================================================================

    /// <summary>Carga los volúmenes guardados; si no hay, se queda con los del Inspector.</summary>
    private void LoadVolumes()
    {
        if (!saveVolumes) return;
        masterVolume = PlayerPrefs.GetFloat(PrefsPrefix + VolumeChannel.Master, masterVolume);
        sfxVolume = PlayerPrefs.GetFloat(PrefsPrefix + VolumeChannel.Sfx, sfxVolume);
        ambientVolume = PlayerPrefs.GetFloat(PrefsPrefix + VolumeChannel.Ambient, ambientVolume);
    }

    private void PlayOnFreeVoice(AudioClip clip, float volume, float pitchVariation)
    {
        AudioSource voice = GetFreeVoice();
        voice.clip = clip;
        voice.volume = Mathf.Clamp01(volume) * sfxVolume;
        voice.pitch = pitchVariation > 0f ? 1f + Random.Range(-pitchVariation, pitchVariation) : 1f;
        voice.Play();
    }

    /// <summary>Busca una voz libre; si todas suenan, reutiliza la más antigua.</summary>
    private AudioSource GetFreeVoice()
    {
        for (int i = 0; i < _voices.Length; i++)
        {
            int index = (_nextVoice + i) % _voices.Length;
            if (!_voices[index].isPlaying)
            {
                _nextVoice = (index + 1) % _voices.Length;
                return _voices[index];
            }
        }

        AudioSource oldest = _voices[_nextVoice];
        _nextVoice = (_nextVoice + 1) % _voices.Length;
        return oldest;
    }
}
