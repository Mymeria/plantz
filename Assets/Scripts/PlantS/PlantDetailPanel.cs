using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel con la información de UNA planta: fase, tiempo de vida, altura, fertilizante, gel y salud.
/// Se actualiza en vivo mientras está abierto. Es SOLO de lectura: las acciones (abono, gel, agua, pala)
/// se hacen ahora con las herramientas, así no hay dos caminos para lo mismo.
///
/// Dos modos:
///  - Individual (Bind To Own Plant activado): el panel vive DENTRO del prefab de la planta.
///  - Compartido: un único panel de pantalla al que se le asigna la planta con Show(planta).
///
/// IMPORTANTE: este script debe estar en un objeto PADRE de 'panelRoot' (nunca en el mismo objeto que se oculta).
/// </summary>
public class PlantDetailPanel : MonoBehaviour
{
    [Header("Raíz del panel (hijo que se muestra/oculta)")]
    [SerializeField] private GameObject panelRoot;

    [Header("Modo")]
    [Tooltip("ACTIVAR si este panel está DENTRO del prefab de la planta (panel individual por planta).")]
    [SerializeField] private bool bindToOwnPlant = false;

    [Header("Textos")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text phaseText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text lifetimeText;
    [SerializeField] private TMP_Text heightText;
    [SerializeField] private TMP_Text fertilizerText;
    [SerializeField] private TMP_Text gelText;
    [SerializeField] private TMP_Text healthText;

    [Header("Barras (opcionales)")]
    [Tooltip("Slider con rango 0-1. Muestra la salud.")]
    [SerializeField] private Slider healthBar;
    [Tooltip("Slider con rango 0-1. Muestra el avance de retoño a planta grande.")]
    [SerializeField] private Slider growthBar;

    [Header("Botones")]
    [SerializeField] private Button closeButton;

    private Plant _plant;          // planta mostrada actualmente
    private Plant _ownPlant;       // planta dueña de este panel (modo individual)
    private bool _hasBeenShown;    // true si algo abrió el panel antes de Start()

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    private void Awake()
    {
        if (panelRoot == gameObject)
            Debug.LogWarning("[PlantDetailPanel] 'panelRoot' no debe ser el mismo objeto que este script.", this);

        if (bindToOwnPlant)
        {
            _ownPlant = GetComponentInParent<Plant>();
            if (_ownPlant == null)
                Debug.LogWarning("[PlantDetailPanel] 'Bind To Own Plant' está activo pero no hay un Plant en un padre.", this);

            // Un Canvas en World Space necesita una cámara de eventos para que sus botones respondan.
            Canvas canvas = panelRoot != null ? panelRoot.GetComponentInParent<Canvas>(true) : null;
            if (canvas != null && canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null)
                canvas.worldCamera = Camera.main;
        }

        if (closeButton != null) closeButton.onClick.AddListener(Hide);
    }

    private void Start()
    {
        // OJO: no se oculta en Awake. Desactivar un objeto durante Awake, antes de que sus Button/Slider hijos
        // se activen, provoca el error "IndexOutOfRangeException en Selectable.OnDisable" de UGUI.
        if (!_hasBeenShown) Hide();
    }

    private void OnDestroy()
    {
        if (closeButton != null) closeButton.onClick.RemoveListener(Hide);
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (_plant == null) { Hide(); return; } // la planta fue destruida (ej. con la pala)
        Refresh();
    }

    // ---------- API pública ----------

    /// <summary>Abre el panel mostrando la planta indicada.</summary>
    public void Show(Plant plant)
    {
        if (plant == null) return;
        _plant = plant;
        _hasBeenShown = true;
        panelRoot.SetActive(true);
        Refresh();
    }

    /// <summary>Abre el panel de su propia planta (modo individual).</summary>
    public void Show() => Show(_ownPlant);

    /// <summary>Cierra el panel.</summary>
    public void Hide()
    {
        _plant = bindToOwnPlant ? _ownPlant : null; // en modo individual la planta dueña se conserva
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    // ---------- Actualización de la interfaz ----------

    private void Refresh()
    {
        PlantSnapshot s = _plant.GetSnapshot();

        Set(titleText, _plant.PlantName);
        Set(phaseText, s.IsDead
            ? "<b>Fase:</b> <color=#9E9E9E>Muerta</color>"
            : $"<b>Fase:</b> {s.PhaseName} ({(int)s.Phase + 1}/5)");
        Set(descriptionText, _plant.PhaseDescription);
        Set(lifetimeText, $"<b>Tiempo de vida:</b> {PlantInfoFormat.FormatTime(s.LifetimeSeconds)}");
        Set(heightText, $"<b>Altura:</b> {s.HeightCm:0.0} cm");

        Set(fertilizerText, "<b>Fertilizante:</b> " +
            (s.FertilizerActive ? $"Activo ({_plant.FertilizerTimeLeft:0} s restantes)" : "No activo") +
            $"  | aplicado {s.FertilizerCount} veces");

        Set(gelText, "<b>Gel:</b> " +
            (s.GelActive ? $"Activo ({_plant.GelTimeLeft:0} s restantes)" : "No activo") +
            $"  | aplicado {s.GelCount} veces");

        Set(healthText, $"<b>Salud:</b> {s.Health:0}%  {PlantInfoFormat.HealthLabel(s.Health, s.IsDead)}");

        if (healthBar != null) healthBar.value = s.Health / 100f;
        if (growthBar != null) growthBar.value = _plant.GrowthProgress;
    }

    /// <summary>Asigna texto solo si el campo existe (los textos son opcionales).</summary>
    private static void Set(TMP_Text field, string value)
    {
        if (field != null) field.text = value;
    }
}
