using TMPro;
using UnityEngine;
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
    [SerializeField] private Texture2D notebook;
    private NotebookView book;
    private Image healthLevel, stressLevel, illustration;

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

    private void PrepareNotebook()
    {
        book = new NotebookView(panelRoot, notebook, closeButton, titleText.font);
        illustration = book.Illustration();
        book.Field(titleText, 115, 114, 420, 66, 47, FontStyles.Bold | FontStyles.Italic, NotebookView.Forest);
        book.Field(phaseText, 105, 449, 440, 39, 26, FontStyles.Bold, NotebookView.Forest);
        book.Field(descriptionText, 105, 494, 440, 57, 23, FontStyles.Italic);
        book.Field(lifetimeText, 100, 551, 240, 40, 22);
        book.Field(heightText, 340, 551, 210, 40, 22);
        healthText = book.Field(healthText, 660, 185, 430, 45, 25);
        stressText = book.Field(stressText, 660, 264, 430, 45, 25);
        healthLevel = book.Meter("Salud", 234, new Color32(70, 132, 77, 255));
        stressLevel = book.Meter("Estrés", 313, new Color32(193, 101, 49, 255));
        book.Field(fertilizerText, 663, 412, 424, 41, 23);
        gelText = book.Field(gelText, 663, 457, 424, 41, 23);
        book.Field(valueText, 665, 518, 420, 73, 26, FontStyles.Normal, NotebookView.Forest);
    }

    protected override void OnShown()
    {
        if (notebook != null && book == null) PrepareNotebook();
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

        Set(titleText, $"<smallcaps>{_plant.PlantName}</smallcaps>");
        Set(phaseText, s.IsDead
            ? "<b>Fase:</b> <color=#74534A>Muerta</color>"
            : $"<b>Fase:</b> {s.PhaseName} ({_plant.PhaseNumber}/{_plant.PhaseCount})");
        Set(descriptionText, _plant.PhaseDescription);
        Set(lifetimeText, $"<b>Tiempo:</b> {PlantInfoFormat.FormatTime(s.LifetimeSeconds)}");
        Set(heightText, $"<b>Altura:</b> {s.HeightCm:0.0} cm");

        if (book != null)
        {
            Sprite sprite = _plant.NotebookSprite;
            if (illustration.sprite != sprite) illustration.sprite = sprite;
            illustration.enabled = sprite != null;
            healthLevel.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(s.Health / 100f), 1);
            stressLevel.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(s.Stress / 100f), 1);
        }

        Set(fertilizerText, "<b>Fertilizante:</b> " +
            (s.FertilizerActive ? $"{_plant.FertilizerTimeLeft:0} s" : "No activo") +
            $"   ·   Usos: {s.FertilizerCount}");

        Set(gelText, "<b>Gel:</b> " +
            (s.GelActive ? $"{_plant.GelTimeLeft:0} s" : "No activo") +
            $"   ·   Usos: {s.GelCount}");

        Set(healthText, $"<b>Salud:</b> {s.Health:0}%  {PlantInfoFormat.HealthLabel(s.Health, s.IsDead)}");
        Set(stressText, $"<b>Estrés:</b> {s.Stress:0}%  {PlantInfoFormat.StressLabel(s.Stress)}");
        if (valueText != null) valueText.text = ValueLabel(s);

        if (book != null) return;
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
            ? $"Valor de venta\n<b>{GameEconomy.FormatMoney(v.Total)}</b>"
            : $"<b>Venta disponible</b>\nA partir de la fase «{_plant.GetPhaseName(v.MinPhase)}»";
    }

    /// <summary>Asigna texto solo si el campo existe (los textos son opcionales).</summary>
    private static void Set(TMP_Text field, string value)
    {
        if (field != null) field.text = value;
    }
}
