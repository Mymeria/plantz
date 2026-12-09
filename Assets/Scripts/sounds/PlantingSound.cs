using UnityEngine;

/// <summary>
/// Reproduce un sonido cada vez que el jugador SIEMBRA una planta (no al cancelar).
/// Escucha el evento OnPlanted del sembrador: así el sembrador no necesita saber nada de audio.
/// </summary>
public class PlantingSound : MonoBehaviour
{
    [Tooltip("Si se deja vacío se busca el PlantPlacementController de la escena.")]
    [SerializeField] private PlantPlacementController placementController;

    [Tooltip("El sonido que suena al sembrar. Con 'Pitch Variation' en 0 suena EXACTAMENTE igual cada vez.")]
    [SerializeField] private SoundCue sound;

    private void OnEnable()
    {
        if (placementController == null) placementController = FindFirstObjectByType<PlantPlacementController>();
        if (placementController == null)
        {
            Debug.LogWarning("[PlantingSound] No hay un PlantPlacementController en la escena.", this);
            return;
        }
        placementController.OnPlanted += HandlePlanted;
    }

    private void OnDisable()
    {
        if (placementController != null) placementController.OnPlanted -= HandlePlanted;
    }

    private void HandlePlanted(Plant plant) => sound.Play();
}
