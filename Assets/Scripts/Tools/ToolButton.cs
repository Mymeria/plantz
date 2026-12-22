using UnityEngine;

/// <summary>
/// Botón de la UI que toma (o suelta) una herramienta: abono, gel, agua o pala.
/// Hereda de PurchaseButton el manejo del precio y añade un indicador de "herramienta activa".
/// </summary>
public class ToolButton : PurchaseButton
{
    [SerializeField] private ToolController toolController;
    [SerializeField] private ToolType tool = ToolType.Fertilizer;
    public ToolType Type => tool;

    [Tooltip("Objeto (ej. un borde o resplandor) que se muestra mientras esta herramienta está activa.")]
    [SerializeField] private GameObject activeIndicator;

    protected override int Price => GameEconomy.PriceOf(tool); // la pala devuelve 0 -> "Gratis"

    protected override void OnPressed()
    {
        if (toolController == null)
        {
            Debug.LogWarning("[ToolButton] Falta asignar el ToolController.", this);
            return;
        }
        toolController.ToggleTool(tool);
    }

    protected override void Start()
    {
        if (toolController != null) toolController.OnToolChanged += OnToolChanged;
        base.Start(); // se suscribe a la economía y llama a Refresh()
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (toolController != null) toolController.OnToolChanged -= OnToolChanged;
    }

    private void OnToolChanged(ToolType current) => Refresh();

    protected override void Refresh()
    {
        base.Refresh();
        if (activeIndicator != null)
            activeIndicator.SetActive(toolController != null && toolController.CurrentTool == tool);
    }
}
