using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Botón de la UI que toma (o suelta) una herramienta: abono, gel o pala.
/// Se desactiva si el jugador no puede pagarla (la pala es gratis) y puede mostrar
/// un indicador cuando esa herramienta está activa.
/// Va en el mismo objeto que el componente Button.
/// </summary>
[RequireComponent(typeof(Button))]
public class ToolButton : MonoBehaviour
{
    [SerializeField] private ToolController toolController;
    [SerializeField] private ToolType tool = ToolType.Fertilizer;

    [Header("Opcionales")]
    [Tooltip("Texto donde se muestra el precio.")]
    [SerializeField] private TMP_Text priceLabel;
    [Tooltip("Objeto (ej. un borde o resplandor) que se muestra mientras esta herramienta está activa.")]
    [SerializeField] private GameObject activeIndicator;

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
        if (_economy != null) _economy.OnMoneyChanged += OnMoneyChanged;
        if (toolController != null) toolController.OnToolChanged += OnToolChanged;

        if (priceLabel != null && _economy != null)
            priceLabel.text = Price <= 0 ? "Gratis" : _economy.FormatMoney(Price);

        Refresh();
    }

    private void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(OnClicked);
        if (_economy != null) _economy.OnMoneyChanged -= OnMoneyChanged;
        if (toolController != null) toolController.OnToolChanged -= OnToolChanged;
    }

    /// <summary>Precio de esta herramienta según la economía (la pala es gratis).</summary>
    private int Price
    {
        get
        {
            if (_economy == null) return 0;
            switch (tool)
            {
                case ToolType.Fertilizer: return _economy.FertilizerPrice;
                case ToolType.Gel: return _economy.GelPrice;
                default: return 0;
            }
        }
    }

    private void OnClicked()
    {
        if (toolController == null)
        {
            Debug.LogWarning("[ToolButton] Falta asignar el ToolController.", this);
            return;
        }
        toolController.ToggleTool(tool);
    }

    private void OnMoneyChanged(int money) => Refresh();
    private void OnToolChanged(ToolType current) => Refresh();

    private void Refresh()
    {
        bool isActive = toolController != null && toolController.CurrentTool == tool;

        // Se puede pulsar si alcanza el dinero; si ya está activa, siempre (para poder soltarla).
        bool affordable = _economy == null || _economy.Money >= Price;
        if (_button != null) _button.interactable = affordable || isActive;

        if (activeIndicator != null) activeIndicator.SetActive(isActive);
    }
}
