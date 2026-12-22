using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Detecta el clic del jugador sobre una planta y:
///  - Si el clic fue sobre su INDICADOR DE VENTA (y la planta está lista): la vende.
///  - Si fue sobre la planta misma: abre su panel de información (un PlantDetailPanel dentro del prefab).
/// Clic en el vacío o Escape cierran los paneles abiertos.
/// No reacciona mientras el jugador sostiene algo (plántula o herramienta): eso lo sabe por PlayerHand.
/// </summary>
public class PlantSelector : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;

    [Header("Raycast")]
    [SerializeField, Min(1f)] private float maxDistance = 200f;
    [Tooltip("Capas que el rayo puede golpear. Incluye la capa de las plantas Y la del indicador de venta.")]
    [SerializeField] private LayerMask selectableMask = ~0;

    [Header("Paneles de información")]
    [Tooltip("Permitir tener los paneles de varias plantas abiertos a la vez.")]
    [SerializeField] private bool allowMultipleOpen = false;
    [Tooltip("Clic en una planta cuyo panel ya está abierto lo cierra.")]
    [SerializeField] private bool toggleOnReclick = true;
    [SerializeField] private bool closeOnEmptyClick = true;
    [Tooltip("Opcional: centra la cámara en la planta al seleccionarla.")]
    [SerializeField] private TopDownCameraController focusCamera;

    [Header("Depuración")]
    [Tooltip("Escribe en la consola POR QUÉ un clic no abrió el panel ni vendió.")]
    [SerializeField] private bool debugLog = false;

    private readonly List<PlantDetailPanel> _open = new List<PlantDetailPanel>();

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
    }

    private void Update()
    {
        if (!GardenTutorial.AllowSelection) return;
        if (GameInput.EscapePressed && CloseAll()) PlayerHand.MarkAction(); // Escape cerró un panel: no abre la pausa
        if (!GameInput.ClickPressed) return;

        // Mientras se siembra o se usa una herramienta (o en el frame en que se acaba de hacer), el clic no es de selección.
        if (PlayerHand.BlocksSelection) return;

        if (GameInput.IsPointerOverUI)
        {
            Log("Clic ignorado: el mouse está sobre un elemento de UI (barra, panel o Canvas con Raycast Target).");
            return;
        }

        if (worldCamera == null)
        {
            Debug.LogWarning("[PlantSelector] No hay cámara. Asigna 'World Camera' o etiqueta tu cámara como MainCamera.", this);
            return;
        }

        if (Physics.Raycast(GameInput.PointerRay(worldCamera), out RaycastHit hit, maxDistance, selectableMask,
                QueryTriggerInteraction.Ignore))
        {
            Plant plant = hit.collider.GetComponentInParent<Plant>();
            if (plant != null)
            {
                if (!GardenTutorial.AllowsPlant(plant)) return;
                if (!GardenTutorial.Running && TrySellFromIndicator(plant, hit.collider)) return; // se vendió: no abrimos el panel
                SelectPlant(plant);                                    // clic en la planta: panel de información
                return;
            }

            Log($"El rayo golpeó '{hit.collider.name}' (capa '{LayerMask.LayerToName(hit.collider.gameObject.layer)}') " +
                "pero ese objeto no pertenece a ninguna planta.");
        }
        else
        {
            Log("El rayo no golpeó ningún collider. Revisa: Selectable Mask, la capa del collider, " +
                "que NO sea Trigger y que cubra el modelo.");
        }

        if (closeOnEmptyClick) CloseAll();
    }

    /// <summary>
    /// Vende la planta SOLO si el clic cayó sobre su indicador de venta (y está lista para vender).
    /// Un clic sobre la planta misma no cuenta: eso abre el panel de información.
    /// </summary>
    private bool TrySellFromIndicator(Plant plant, Collider clicked)
    {
        PlantSellIndicator indicator = plant.GetComponentInChildren<PlantSellIndicator>(true);
        if (indicator == null || !indicator.Owns(clicked.transform)) return false;

        return PlantShop.SellPlant(plant); // si todavía no es vendible, avisa y devuelve false
    }

    /// <summary>Abre (o cierra, si ya estaba abierto) el panel individual de la planta.</summary>
    private void SelectPlant(Plant plant)
    {
        PlantDetailPanel panel = plant.GetComponentInChildren<PlantDetailPanel>(true); // true: puede estar oculto
        if (panel == null)
        {
            Debug.LogWarning($"[PlantSelector] La planta '{plant.name}' no tiene un PlantDetailPanel en su prefab.", plant);
            return;
        }

        if (panel.IsOpen && toggleOnReclick)
        {
            panel.Hide();
            _open.Remove(panel);
            return;
        }

        if (!allowMultipleOpen) CloseAll();

        panel.Show();
        if (!_open.Contains(panel)) _open.Add(panel);

        if (focusCamera != null) focusCamera.FocusOn(plant.transform.position);
    }

    /// <summary>Cierra los paneles abiertos. Devuelve true si había alguno abierto.</summary>
    private bool CloseAll()
    {
        bool anyClosed = false;
        foreach (PlantDetailPanel p in _open)
        {
            if (p == null || !p.IsOpen) continue; // (null = la planta fue destruida)
            p.Hide();
            anyClosed = true;
        }
        _open.Clear();
        return anyClosed;
    }

    private void Log(string message)
    {
        if (debugLog) Debug.Log("[PlantSelector] " + message, this);
    }
}
