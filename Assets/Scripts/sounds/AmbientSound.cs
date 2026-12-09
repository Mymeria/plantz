using UnityEngine;

/// <summary>
/// Sonido en bucle de ambiente. Un mismo componente sirve para dos casos:
///  - Global:    suena siempre igual en todo el mapa (viento, pájaros, música de fondo).
///  - Proximity: suena según lo CERCA que está la cámara de una zona (un lago, una cascada, un mercado...).
///               El volumen sube al acercarse la cámara y baja a cero al alejarse.
///
/// Por qué no se usa el audio 3D normal de Unity: con una cámara cenital, la altura de la cámara cuenta como
/// distancia (y el lago sonaría lejos aunque estés encima), y un lago es una zona grande, no un punto.
/// Aquí la distancia se mide hasta el punto MÁS CERCANO de la zona, en el plano horizontal.
///
/// Requiere un AudioListener en la escena (normalmente ya está en la Main Camera).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class AmbientSound : MonoBehaviour
{
    public enum Mode
    {
        Global = 0,
        Proximity = 1
    }

    [Header("Sonido")]
    [Tooltip("El sonido en bucle. Usa WAV u OGG (el MP3 deja un pequeño silencio al repetirse).")]
    [SerializeField] private AudioClip clip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
    [Tooltip("Segundos que tarda el volumen en ajustarse. Más alto = entra y sale más suavemente.")]
    [SerializeField, Min(0.01f)] private float smoothSeconds = 0.5f;

    [Header("Modo")]
    [SerializeField] private Mode mode = Mode.Global;

    [Header("Proximidad (solo en modo Proximity)")]
    [Tooltip("Collider que cubre la zona (el lago). Debe ser Box, Sphere, Capsule o Mesh convexo. " +
             "Si está vacío, la zona es un único punto: la posición de este objeto.")]
    [SerializeField] private Collider zone;
    [Tooltip("Distancia a la zona dentro de la cual el sonido está a VOLUMEN MÁXIMO.")]
    [SerializeField, Min(0f)] private float fullVolumeDistance = 5f;
    [Tooltip("Distancia a partir de la cual ya NO se oye. Entre las dos distancias el volumen baja gradualmente.")]
    [SerializeField, Min(0.1f)] private float hearingDistance = 30f;
    [Tooltip("Cómo baja el volumen entre las dos distancias. X = 0 (cerca) a 1 (lejos), Y = volumen.")]
    [SerializeField] private AnimationCurve rolloff = AnimationCurve.Linear(0f, 1f, 1f, 0f);
    [Tooltip("Si está activo, la altura de la cámara cuenta como distancia: al alejar el zoom, el sonido baja. " +
             "Desactivado = solo importa la posición horizontal.")]
    [SerializeField] private bool includeCameraHeight = false;
    [Tooltip("El sonido se oye más por el lado (izquierda/derecha) hacia donde está la zona.")]
    [SerializeField] private bool panByDirection = true;
    [SerializeField, Range(0f, 1f)] private float panStrength = 0.6f;

    [Header("Rendimiento")]
    [Tooltip("Pausa el sonido mientras está en silencio total (no gasta recursos de audio).")]
    [SerializeField] private bool pauseWhenSilent = true;

    private AudioSource _source;
    private Camera _camera;
    private float _currentVolume, _volumeVelocity;
    private float _currentPan, _panVelocity;

    private void Awake()
    {
        _source = GetComponent<AudioSource>();
        _source.clip = clip;
        _source.loop = true;
        _source.playOnAwake = false;
        _source.spatialBlend = 0f; // 2D: el volumen lo calcula este script
        _source.volume = 0f;       // entra con un fundido suave

        // Collider.ClosestPoint no funciona con mallas no convexas.
        if (zone is MeshCollider mesh && !mesh.convex)
        {
            Debug.LogWarning("[AmbientSound] El MeshCollider no es convexo, no se puede medir la distancia. " +
                             "Usa un Box Collider (Is Trigger) que cubra la zona.", this);
            zone = null;
        }
    }

    private void Start()
    {
        if (clip == null)
        {
            Debug.LogWarning("[AmbientSound] Falta asignar el 'Clip'.", this);
            enabled = false;
            return;
        }
        _source.Play();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float targetVolume;
        float targetPan = 0f;

        if (mode == Mode.Global) targetVolume = volume * AudioService.AmbientVolume;
        else ComputeProximity(out targetVolume, out targetPan);

        // Suavizado: evita saltos bruscos de volumen al mover la cámara.
        _currentVolume = Mathf.SmoothDamp(_currentVolume, targetVolume, ref _volumeVelocity, smoothSeconds, Mathf.Infinity, dt);
        _currentPan = Mathf.SmoothDamp(_currentPan, targetPan, ref _panVelocity, smoothSeconds, Mathf.Infinity, dt);
        _source.volume = _currentVolume;
        _source.panStereo = _currentPan;

        if (pauseWhenSilent) UpdatePause(targetVolume);
    }

    /// <summary>Calcula el volumen y el paneo según la distancia de la cámara a la zona.</summary>
    private void ComputeProximity(out float targetVolume, out float targetPan)
    {
        targetVolume = 0f;
        targetPan = 0f;

        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;

        Vector3 listener = _camera.transform.position;

        // 'probe' es el punto de la cámara que se compara con la zona: sin altura, se alinea con la altura de la zona.
        Vector3 closest;
        Vector3 probe;
        if (zone != null)
        {
            probe = includeCameraHeight ? listener : new Vector3(listener.x, zone.bounds.center.y, listener.z);
            closest = zone.ClosestPoint(probe); // si el punto está DENTRO de la zona, devuelve el mismo punto (distancia 0)
        }
        else
        {
            closest = transform.position;
            probe = includeCameraHeight ? listener : new Vector3(listener.x, closest.y, listener.z);
        }

        float distance = Vector3.Distance(probe, closest);

        // 0 = a volumen máximo, 1 = fuera de alcance.
        float t = Mathf.InverseLerp(fullVolumeDistance, hearingDistance, distance);
        targetVolume = volume * Mathf.Clamp01(rolloff.Evaluate(t)) * AudioService.AmbientVolume;

        if (!panByDirection) return;

        // Paneo: producto escalar entre la dirección hacia la zona y la derecha de la cámara.
        Vector3 toZone = closest - listener;
        toZone.y = 0f;
        Vector3 right = _camera.transform.right;
        right.y = 0f;

        if (toZone.sqrMagnitude > 0.0001f && right.sqrMagnitude > 0.0001f)
        {
            float side = Vector3.Dot(toZone.normalized, right.normalized);
            // Dentro de la zona el sonido queda centrado; el paneo aparece al alejarse de ella.
            float edge = Mathf.Clamp01(distance / Mathf.Max(1f, fullVolumeDistance));
            targetPan = Mathf.Clamp(side * panStrength * edge, -1f, 1f);
        }
    }

    /// <summary>Pausa el sonido si está en silencio total y lo reanuda cuando vuelve a oírse.</summary>
    private void UpdatePause(float targetVolume)
    {
        bool silent = _currentVolume < 0.001f && targetVolume < 0.001f;

        if (silent && _source.isPlaying) _source.Pause();
        else if (!silent && !_source.isPlaying) _source.UnPause();
    }

#if UNITY_EDITOR
    // Dibuja el alcance en la vista Scene (selecciona el objeto) para ajustar las distancias.
    private void OnDrawGizmosSelected()
    {
        if (mode != Mode.Proximity) return;

        Vector3 center = zone != null ? zone.bounds.center : transform.position;
        Vector3 size = zone != null ? zone.bounds.size : Vector3.zero;

        Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.9f);   // verde: volumen máximo
        Gizmos.DrawWireCube(center, size + new Vector3(fullVolumeDistance * 2f, 0f, fullVolumeDistance * 2f));

        Gizmos.color = new Color(1f, 0.8f, 0.1f, 0.9f);     // amarillo: límite de audición
        Gizmos.DrawWireCube(center, size + new Vector3(hearingDistance * 2f, 0f, hearingDistance * 2f));
    }
#endif
}
