using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Detecta el clic del jugador sobre una planta y abre el panel de información PROPIO de esa planta
/// (un PlantDetailPanel que vive dentro del prefab de la planta, en un Canvas World Space).
///  - Clic en planta:  abre su panel (y cierra los otros, salvo que se permita abrir varios).
///  - Clic otra vez:   lo cierra (opcional).
///  - Clic en el vacío o Escape: cierra los paneles abiertos.
///  - Los clics sobre cualquier UI (incluidos los paneles de las plantas) se ignoran.
/// Usa el nuevo Input System.
/// </summary>
public class PlantSelector : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;
    [Tooltip("Opcional: si se asigna, no se seleccionan plantas mientras el jugador siembra.")]
    [SerializeField] private PlantPlacementController placementController;
    [Tooltip("Opcional: si se asigna, no se seleccionan plantas mientras el jugador sostiene una herramienta.")]
    [SerializeField] private ToolController toolController;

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
    [Tooltip("Escribe en la consola POR QUÉ un clic no abrió el panel (capa, collider, UI encima...).")]
    [SerializeField] private bool debugLog = false;

    // Paneles que este selector abrió (para poder cerrarlos).
    private readonly List<PlantDetailPanel> _open = new List<PlantDetailPanel>();

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) CloseAll();

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame) return;

        // Mientras se siembra (o en el frame en que se acaba de sembrar) los clics son de la siembra.
        if (placementController != null &&
            (placementController.IsPlacing || placementController.PlacedThisFrame)) return;

        // Lo mismo con las herramientas (abono, gel, pala): sus clics no deben abrir paneles.
        if (toolController != null && (toolController.IsHolding || toolController.UsedThisFrame)) return;

        // Clic sobre UI (barra superior, panel de una planta, botones...): no tocamos el mundo 3D.
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            Log("Clic ignorado: el mouse está sobre un elemento de UI (barra, panel o Canvas con Raycast Target).");
            return;
        }

        // Defensa: si no hay cámara asignada ni etiquetada MainCamera, avisamos en vez de lanzar un NullReference.
        if (worldCamera == null)
        {
            Debug.LogWarning("[PlantSelector] No hay cámara. Asigna 'World Camera' o etiqueta tu cámara como MainCamera.", this);
            return;
        }

        Ray ray = worldCamera.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, selectableMask, QueryTriggerInteraction.Ignore))
        {
            Plant plant = hit.collider.GetComponentInParent<Plant>();
            if (plant != null)
            {
                SelectPlant(plant);
                return;
            }

            Log($"El rayo golpeó '{hit.collider.name}' (capa '{LayerMask.LayerToName(hit.collider.gameObject.layer)}') " +
                "pero ese objeto no pertenece a ninguna planta (no hay un Plant en sus padres).");
        }
        else
        {
            Log("El rayo no golpeó ningún collider. Revisa: Selectable Mask, la capa del objeto que tiene el " +
                "collider, que el collider NO sea Trigger y que cubra el modelo.");
        }

        if (closeOnEmptyClick) CloseAll(); // clic en el vacío
    }

    /// <summary>Abre (o cierra, si ya estaba abierto) el panel individual de la planta.</summary>
    private void SelectPlant(Plant plant)
    {
        // includeInactive = true: el panel puede estar oculto dentro del prefab.
        PlantDetailPanel panel = plant.GetComponentInChildren<PlantDetailPanel>(true);
        if (panel == null)
        {
            Debug.LogWarning($"[PlantSelector] La planta '{plant.name}' no tiene un PlantDetailPanel en su prefab.", plant);
            return;
        }

        // Re-clic: cerramos el panel.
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

    private void Log(string message)
    {
        if (debugLog) Debug.Log("[PlantSelector] " + message, this);
    }

    /// <summary>Cierra todos los paneles abiertos por este selector.</summary>
    private void CloseAll()
    {
        foreach (PlantDetailPanel p in _open)
            if (p != null) p.Hide(); // (null = la planta fue destruida)
        _open.Clear();
    }
}
