using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Reproduce UNA animación importada de un FBX en el modelo donde se coloca, sin crear un Animator Controller.
/// Por defecto se reproduce cada vez que el objeto se ACTIVA (SetActive(true)), que es justo lo que hace
/// la planta al cambiar de fase, o se puede lanzar a mano con Play() (lo hace la herramienta al usarse).
///
/// Uso: añadir al objeto del modelo (el que tiene el FBX), arrastrar el clip de animación al campo 'Clip'.
/// Para que se reproduzca UNA sola vez, desmarca "Loop Time" en el clip (pestaña Animation del FBX).
/// </summary>
[DisallowMultipleComponent]
public class ModelAnimation : MonoBehaviour
{
    [Tooltip("Animator del modelo. Si está vacío se busca en este objeto o en sus hijos (y si no existe, se crea).")]
    [SerializeField] private Animator animator;

    [Tooltip("La animación del FBX. Despliega el FBX en la carpeta Project (flecha) y arrastra el clip aquí.")]
    [SerializeField] private AnimationClip clip;

    [Tooltip("Reproducirla cada vez que este objeto se activa. Desactívalo si prefieres lanzarla con Play() " +
             "(por ejemplo, la animación de uso de una herramienta).")]
    [SerializeField] private bool playOnEnable = true;

    [Tooltip("Velocidad de reproducción (1 = normal).")]
    [SerializeField, Min(0f)] private float speed = 1f;

    private PlayableGraph _graph;

    /// <summary>Duración de la animación en segundos (ya tiene en cuenta la velocidad).</summary>
    public float Duration => clip != null ? clip.length / Mathf.Max(0.0001f, speed) : 0f;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator == null) animator = gameObject.AddComponent<Animator>();

        // Muchas animaciones de FBX traen movimiento de la raíz; lo desactivamos para que el modelo no se desplace.
        animator.applyRootMotion = false;

        // Un Animator con Controller reproduce su estado por defecto SOLO al activarse, sin esperar a Play().
        if (animator.runtimeAnimatorController != null)
            Debug.LogWarning($"[ModelAnimation] El Animator de '{animator.name}' tiene un Controller " +
                             $"('{animator.runtimeAnimatorController.name}'): reproducirá su animación por su cuenta. " +
                             "Déjalo en None para controlar la animación desde este script.", this);
    }

    private void OnEnable()
    {
        if (playOnEnable) Play();
    }

    private void OnDisable()
    {
        Stop();
    }

    /// <summary>Reproduce la animación desde el principio (si ya estaba sonando, la reinicia).</summary>
    public void Play()
    {
        if (clip == null)
        {
            Debug.LogWarning("[ModelAnimation] Falta asignar el 'Clip' (la animación del FBX).", this);
            return;
        }
        if (clip.legacy)
        {
            Debug.LogWarning($"[ModelAnimation] El clip '{clip.name}' es Legacy. Pon el Rig del FBX en Generic o Humanoid.", this);
            return;
        }

        Stop(); // reinicia: destruye la reproducción anterior
        AnimationClipPlayable playable = AnimationPlayableUtilities.PlayClip(animator, clip, out _graph);
        playable.SetSpeed(speed);
    }

    /// <summary>Detiene la animación y libera sus recursos.</summary>
    public void Stop()
    {
        if (_graph.IsValid()) _graph.Destroy();
    }

    private void OnDestroy()
    {
        Stop();
    }
}
