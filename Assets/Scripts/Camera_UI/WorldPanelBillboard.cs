using UnityEngine;

/// <summary>
/// Billboard para el panel de información de la planta: igual que Billboard, pero no trabaja
/// mientras el panel está cerrado. (Los campos del Inspector son los mismos de siempre.)
/// </summary>
[DefaultExecutionOrder(100)]
public class WorldPanelBillboard : Billboard
{
    private PlantDetailPanel _panel;

    protected override void Awake()
    {
        base.Awake();
        _panel = GetComponentInParent<PlantDetailPanel>(); // puede estar en el mismo objeto o en un padre
    }

    protected override bool ShouldUpdate() => _panel == null || _panel.IsOpen;
}
