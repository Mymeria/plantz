using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Detecta el clic del jugador sobre una planta y abre el panel de información PROPIO de esa planta
/// (un PlantDetailPanel dentro del prefab, en un Canvas World Space).
///  - Clic en planta: abre su panel (y cierra los otros, salvo que se permita abrir varios).
///  - Clic otra vez:  lo cierra (opcional).
///  - Clic en el vacío o Escape: cierra los paneles abiertos.
/// No reacciona mientras el jugador sostiene algo (plántula o herramienta): eso lo sabe por PlayerHand.
/// </summary>
public class PlantSelector : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;

    [Header("Raycast")]
    [SerializeField, Min(1f)] private float maxDistance = 200f;
    [Tooltip("Capas que el rayo puede golpear. Déjalo en Everything si no usas capas.")]
    [SerializeField] private LayerMask selectableMask = ~0;

    [Header("Opciones")]
    [Tooltip("Permitir tener los paneles de varias plantas abiertos a la vez.")]
    [SerializeField] private bool allowMultipleOpen = false;
    [Tooltip("Clic en una planta cuyo panel ya está abierto lo cierra.")]
    [SerializeField] private bool toggleOnReclick = true;
    [SerializeField] private bool closeOnEmptyClick = true;
    [Tooltip("Opcional: centra la cámara en la planta al seleccionarla.")]
    [SerializeField] private TopDownCameraController focusCamera;

    [Header("Depuración")]
    [Tooltip("Escribe en la consola POR QUÉ un clic no abrió el panel.")]
    [SerializeField] private bool debugLog = false;

    private readonly List<PlantDetailPanel> _open = new List<PlantDetailPanel>();

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
    }

    private void Update()
    {
        if (GameInput.EscapePressed) CloseAll();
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
                SelectPlant(plant);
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

    private void CloseAll()
    {
        foreach (PlantDetailPanel p in _open)
            if (p != null) p.Hide(); // (null = la planta fue destruida)
        _open.Clear();
    }

    private void Log(string message)
    {
        if (debugLog) Debug.Log("[PlantSelector] " + message, this);
    }
}
