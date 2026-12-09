using System;
using UnityEngine;

/// <summary>
/// Un sonido con sus ajustes (clip, volumen, variación de tono) para usar como campo en cualquier script.
/// Evita repetir los mismos tres campos en cada componente que reproduce un sonido (siembra, herramientas, venta...).
///
/// Uso:   [SerializeField] private SoundCue sound;      ...      sound.Play();
/// Si no hay clip asignado, Play() no hace nada (así los sonidos son siempre opcionales).
/// </summary>
[Serializable]
public class SoundCue
{
    [Tooltip("El sonido. Si se deja vacío, no suena nada.")]
    public AudioClip clip;

    [Tooltip("Volumen del sonido (0-1). Un valor de 0 se trata como volumen normal (1); para silenciar, quita el clip.")]
    [Range(0f, 1f)] public float volume = 1f;

    [Tooltip("0 = suena EXACTAMENTE igual cada vez. Valores pequeños (0.03-0.08) varían un poco el tono para que no cansen.")]
    [Range(0f, 0.3f)] public float pitchVariation = 0f;

    /// <summary>Reproduce el sonido (2D) a través del AudioService.</summary>
    public void Play()
    {
        if (clip == null) return;

        // Los elementos nuevos de una lista nacen con todo en 0 desde el Inspector: así un volumen 0 no deja el sonido mudo.
        float effectiveVolume = volume > 0f ? volume : 1f;
        AudioService.PlaySfx(clip, effectiveVolume, pitchVariation);
    }
}
