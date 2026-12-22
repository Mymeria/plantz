using UnityEngine;

/// <summary>
/// Botón de la UI que entrega al jugador una plántula del prefab indicado para sembrarla.
/// El cobro se hace al SEMBRAR (si el jugador cancela, no paga). Hereda de PurchaseButton
/// el manejo del precio. Puedes tener varios botones, cada uno con su prefab y su precio.
/// </summary>
public class PlantSpawnButton : PurchaseButton
{
    [Header("Planta")]
    [Tooltip("Prefab de la planta (debe tener el componente Plant). Arrástralo desde la carpeta Project.")]
    [SerializeField] private GameObject plantPrefab;
    [SerializeField] private PlantPlacementController placementController;

    [SerializeField, Min(0)] private int price = 20;

    protected override int Price => price;
    public int SeedlingPrice => price;

    protected override void OnPressed()
    {
        if (placementController == null)
        {
            Debug.LogWarning("[PlantSpawnButton] Falta asignar el PlantPlacementController.", this);
            return;
        }
        placementController.BeginPlacement(plantPrefab, price);
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (plantPrefab != null && plantPrefab.GetComponent<Plant>() == null)
            Debug.LogWarning($"[PlantSpawnButton] '{plantPrefab.name}' no tiene el componente Plant.", this);
    }
#endif
}
