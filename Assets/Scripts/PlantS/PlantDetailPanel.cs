using TMPro;
using UnityEngine;
using UnityEngine.InputSystem.HID;
using UnityEngine.UI;

/// <summary>
/// Panel con la información de UNA planta: fase, tiempo de vida, altura, fertilizante, gel, salud,
/// estrés y valor de venta. Se actualiza en vivo mientras está abierto. Es SOLO de lectura: las acciones
/// (abono, gel, agua, pala) se hacen con las herramientas.
///
/// Dos modos:
///  - Individual (Bind To Own Plant activado): el panel vive DENTRO del prefab de la planta.
///  - Compartido: un único panel de pantalla al que se le asigna la planta con Show(planta).
/// </summary>
public class PlantDetailPanel : TogglePanel
{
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
    [SerializeField] private TMP_Text stressText;
    [Tooltip("Valor de venta actual (valor base x salud x estrés x mercado).")]
    [SerializeField] private TMP_Text valueText;

    [Header("Barras (opcionales)")]
    [Tooltip("Slider con rango 0-1. Muestra la salud.")]
    [SerializeField] private Slider healthBar;
    [Tooltip("Slider con rango 0-1. Muestra el avance de retoño a planta grande.")]
    [SerializeField] private Slider growthBar;
    [Tooltip("Slider con rango 0-1. Muestra el estrés.")]
    [SerializeField] private Slider stressBar;

    [Header("Botones")]
    [SerializeField] private Button closeButton;
    public Button CloseButton => closeButton;

    private Plant _plant;    // planta mostrada actualmente
    private Plant _ownPlant; // planta dueña de este panel (modo individual)

    protected override void Awake()
    {
        base.Awake();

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

    private void OnDestroy()
    {
        if (closeButton != null) closeButton.onClick.RemoveListener(Hide);
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (_plant == null) { Hide(); return; } // la planta fue destruida (pala, venta...)
        Refresh();
    }

    // ---------- API pública ----------

    /// <summary>Abre el panel mostrando la planta indicada (modo compartido).</summary>
    public void Show(Plant plant)
    {
        if (plant == null) return;
        _plant = plant;
        Show();
    }

    protected override void OnShown()
    {
        if (_plant == null) _plant = _ownPlant; // modo individual: Show() sin argumentos
        if (_plant != null) Refresh();
    }

    protected override void OnHidden()
    {
        _plant = bindToOwnPlant ? _ownPlant : null; // en modo individual la planta dueña se conserva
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
        Set(stressText, $"<b>Estrés:</b> {s.Stress:0}%  {PlantInfoFormat.StressLabel(s.Stress)}");
        if (valueText != null) valueText.text = ValueLabel(s);

        if (healthBar != null) healthBar.value = s.Health / 100f;
        if (growthBar != null) growthBar.value = _plant.GrowthProgress;
        if (stressBar != null) stressBar.value = s.Stress / 100f;
    }

    /// <summary>Texto del valor de venta (o por qué todavía no se puede vender).</summary>
    private string ValueLabel(PlantSnapshot s)
    {
        if (s.IsDead) return "<b>Valor de venta:</b> sin valor";

        PlantValue v = PlantValuation.Evaluate(s, _plant.SellSettings);
        return v.Sellable
            ? $"<b>Valor de venta:</b> {GameEconomy.FormatMoney(v.Total)}"
            : $"<b>Valor de venta:</b> aún no se puede vender (desde: {_plant.GetPhaseName(v.MinPhase)})";
    }

    /// <summary>Asigna texto solo si el campo existe (los textos son opcionales).</summary>
    private static void Set(TMP_Text field, string value)
    {
        if (field != null) field.text = value;
    }
}
