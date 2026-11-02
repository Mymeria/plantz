using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Botón de la UI que entrega al jugador una plántula del prefab indicado para sembrarla.
/// Tiene PRECIO: el botón se desactiva si no alcanza el dinero, y el cobro se hace al SEMBRAR
/// (si el jugador cancela con clic derecho o Escape, no paga nada).
/// Puedes tener varios botones, cada uno con su prefab y su precio. Va en el mismo objeto que el Button.
/// </summary>
[RequireComponent(typeof(Button))]
public class PlantSpawnButton : MonoBehaviour
{
    [Header("Planta")]
    [Tooltip("Prefab de la planta (debe tener el componente Plant). Arrástralo desde la carpeta Project.")]
    [SerializeField] private GameObject plantPrefab;
    [SerializeField] private PlantPlacementController placementController;

    [Header("Precio")]
    [SerializeField, Min(0)] private int price = 20;
    [Tooltip("Opcional: texto donde se muestra el precio (ej. un TMP junto al botón).")]
    [SerializeField] private TMP_Text priceLabel;

    private Button _button;
    private GameEconomy _economy;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(OnClicked);
    }

    private void Start()
    {
        _economy = GameEconomy.Instance;
        if (_economy == null) return; // sin economía el botón es gratis y siempre activo

        _economy.OnMoneyChanged += RefreshAffordability;
        RefreshAffordability(_economy.Money);

        if (priceLabel != null) priceLabel.text = _economy.FormatMoney(price);
    }

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(OnClicked);
        if (_economy != null) _economy.OnMoneyChanged -= RefreshAffordability;
    }

    /// <summary>Activa el botón solo si el jugador puede pagar la plántula.</summary>
    private void RefreshAffordability(int money)
    {
        if (_button != null) _button.interactable = money >= price;
    }

    private void OnClicked()
    {
        if (placementController == null)
        {
            Debug.LogWarning("[PlantSpawnButton] Falta asignar el PlantPlacementController.", this);
            return;
        }
        // El controlador verifica el dinero ahora y cobra cuando la planta se siembra de verdad.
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
