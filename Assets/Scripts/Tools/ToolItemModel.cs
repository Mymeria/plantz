using UnityEngine;

/// <summary>
/// Se coloca en la RAÍZ del modelo 3D de una herramienta (saco de abono, frasco de gel, pala).
/// Define el "espacio para soltar partículas": arrastra aquí los sistemas de partículas que
/// están como HIJOS del modelo (ej. uno en la boca del saco, de donde cae el abono).
///
/// Mientras el jugador sostiene la herramienta las partículas permanecen apagadas;
/// se reproducen cuando la herramienta se usa sobre una planta.
/// </summary>
public class ToolItemModel : MonoBehaviour
{
    [Tooltip("Sistemas de partículas del modelo. Colócalos como hijos, en el punto exacto de donde deben salir.")]
    [SerializeField] private ParticleSystem[] particles;

    [Tooltip("Segundos que el modelo permanece en escena tras usarse (debe cubrir la duración de las partículas).")]
    [SerializeField, Min(0f)] private float effectDuration = 1.5f;

    [Tooltip("Opcional: animación del FBX que se reproduce al USAR la herramienta. " +
             "Añade un ModelAnimation al modelo con 'Play On Enable' DESACTIVADO y arrástralo aquí.")]
    [SerializeField] private ModelAnimation useAnimation;

    /// <summary>Tiempo que debe esperarse antes de destruir el modelo usado.</summary>
    public float EffectDuration => Mathf.Max(effectDuration, useAnimation != null ? useAnimation.Duration : 0f);

    /// <summary>Al añadir el componente, recoge automáticamente los ParticleSystem hijos.</summary>
    private void Reset()
    {
        particles = GetComponentsInChildren<ParticleSystem>();
        useAnimation = GetComponentInChildren<ModelAnimation>();
    }

    private void Awake()
    {
        // Aunque en el prefab tengan "Play On Awake", mientras se sostiene la herramienta no deben emitir.
        StopEffect();
    }

    /// <summary>Reproduce todas las partículas del modelo.</summary>
    public void PlayEffect()
    {
        if (useAnimation != null) useAnimation.Play();

        if (particles == null) return;
        foreach (ParticleSystem p in particles)
            if (p != null) p.Play(true);
    }

    /// <summary>Detiene y limpia las partículas.</summary>
    public void StopEffect()
    {
        if (particles == null) return;
        foreach (ParticleSystem p in particles)
            if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
