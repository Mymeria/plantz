using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Panel con TODA la información de la planta seleccionada, más botones de acción
/// (fertilizante, gel, riego). Permanece oculto hasta que el jugador selecciona una planta
/// y se actualiza cada frame mientras está abierto, así se ve crecer la planta en vivo.
///
/// IMPORTANTE: este script debe estar en un objeto PADRE (ej. el Canvas) y 'panelRoot'
/// debe ser un hijo. Si el script estuviera en el mismo objeto que se desactiva,
/// dejaría de ejecutarse y no podría volver a mostrarse.
/// </summary>
public class PlantDetailPanel : MonoBehaviour
{
    [Header("Raíz del panel (hijo que se muestra/oculta)")]
    [SerializeField] private GameObject panelRoot;

    [Header("Modo")]
    [Tooltip("ACTIVAR si este panel está DENTRO del prefab de la planta (panel individual por planta). " +
             "Entonces muestra siempre la planta que lo contiene. Desactivado = panel compartido de pantalla.")]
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

    [Header("Botones de acción (opcionales)")]
    [SerializeField] private Button fertilizerButton;
    [SerializeField] private Button gelButton;
    [SerializeField] private Button waterButton;
    [SerializeField] private Button closeButton;

    [Header("Precios (opcionales)")]
    [Tooltip("Textos donde se muestra el precio de cada acción (junto a cada botón).")]
    [SerializeField] private TMP_Text fertilizerPriceText;
    [SerializeField] private TMP_Text gelPriceText;
    [SerializeField] private TMP_Text waterPriceText;

    private Plant _plant;    // planta mostrada actualmente
    private Plant _ownPlant; // planta dueña de este panel (modo individual)
    private bool _hasBeenShown; // true si algo abrió el panel antes de Start()

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
    public Plant CurrentPlant => _plant;

    private void Awake()
    {
        if (panelRoot == gameObject)
            Debug.LogWarning("[PlantDetailPanel] 'panelRoot' no debe ser el mismo objeto que este script. " +
                             "Pon el script en el Canvas y el panel como hijo.", this);

        // Modo individual: el panel pertenece a la planta que lo contiene.
        if (bindToOwnPlant)
        {
            _ownPlant = GetComponentInParent<Plant>();
            if (_ownPlant == null)
                Debug.LogWarning("[PlantDetailPanel] 'Bind To Own Plant' está activo pero no hay un Plant en un padre.", this);

            // Un Canvas en World Space necesita una cámara de eventos para que sus botones respondan.
            // El Canvas suele ser un HIJO (el script puede estar en la raíz del prefab), así que lo buscamos hacia arriba desde el panel.
            Canvas canvas = panelRoot != null ? panelRoot.GetComponentInParent<Canvas>(true) : GetComponentInChildren<Canvas>(true);
            if (canvas != null && canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null)
                canvas.worldCamera = Camera.main;
        }

        // Conectamos los botones por código (no dependemos de enlaces manuales).
        if (fertilizerButton != null) fertilizerButton.onClick.AddListener(OnFertilizerClicked);
        if (gelButton != null) gelButton.onClick.AddListener(OnGelClicked);
        if (waterButton != null) waterButton.onClick.AddListener(OnWaterClicked);
        if (closeButton != null) closeButton.onClick.AddListener(Hide);

        // OJO: NO ocultamos el panel aquí. Desactivar un objeto durante Awake, antes de que sus Button/Slider
        // hijos se hayan activado, provoca el error "IndexOutOfRangeException en Selectable.OnDisable" de UGUI.
        // Se oculta en Start(), cuando todo ya terminó de inicializarse.
    }

    private void Start()
    {
        // Arranca oculto (salvo que algo ya lo haya abierto antes de Start).
        if (!_hasBeenShown) Hide();
    }

    private void OnDestroy()
    {
        if (fertilizerButton != null) fertilizerButton.onClick.RemoveListener(OnFertilizerClicked);
        if (gelButton != null) gelButton.onClick.RemoveListener(OnGelClicked);
        if (waterButton != null) waterButton.onClick.RemoveListener(OnWaterClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(Hide);
    }

    private void Update()
    {
        if (!IsOpen) return;

        // Si la planta fue destruida mientras el panel estaba abierto, lo cerramos.
        if (_plant == null) { Hide(); return; }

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
        // En modo individual la planta dueña se conserva; en modo compartido se olvida.
        _plant = bindToOwnPlant ? _ownPlant : null;
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    // ---------- Acciones de los botones ----------

    // Si hay economía, la acción se COBRA; si no la hay, se aplica gratis (modo demo).
    private void OnFertilizerClicked()
    {
        if (_plant == null) return;
        if (GameEconomy.Instance != null) GameEconomy.Instance.BuyFertilizer(_plant);
        else _plant.ApplyFertilizer();
    }
    private void OnGelClicked()
    {
        if (_plant == null) return;
        if (GameEconomy.Instance != null) GameEconomy.Instance.BuyGel(_plant);
        else _plant.ApplyGel();
    }
    private void OnWaterClicked()
    {
        if (_plant == null) return;
        if (GameEconomy.Instance != null) GameEconomy.Instance.BuyWater(_plant);
        else _plant.Water();
    }

    // ---------- Actualización de la interfaz ----------

    /// <summary>Lee un snapshot de la planta y vuelca todo a los textos y barras.</summary>
    private void Refresh()
    {
        PlantSnapshot s = _plant.GetSnapshot();

        SetText(titleText, _plant.PlantName);
        SetText(phaseText, s.IsDead
            ? "<b>Fase:</b> <color=#9E9E9E>Muerta</color>"
            : $"<b>Fase:</b> {s.PhaseName} ({(int)s.Phase + 1}/5)");
        SetText(descriptionText, _plant.PhaseDescription);
        SetText(lifetimeText, $"<b>Tiempo de vida:</b> {FormatTime(s.LifetimeSeconds)}");
        SetText(heightText, $"<b>Altura:</b> {s.HeightCm:0.0} cm");

        SetText(fertilizerText, "<b>Fertilizante:</b> " +
            (s.FertilizerActive ? $"Activo ({_plant.FertilizerTimeLeft:0} s restantes)" : "No activo") +
            $"  | aplicado {s.FertilizerCount} veces");

        SetText(gelText, "<b>Gel:</b> " +
            (s.GelActive ? $"Activo ({_plant.GelTimeLeft:0} s restantes)" : "No activo") +
            $"  | aplicado {s.GelCount} veces");

        SetText(healthText, $"<b>Salud:</b> {s.Health:0}%  {HealthLabel(s.Health, s.IsDead)}");

        if (healthBar != null) healthBar.value = s.Health / 100f;
        if (growthBar != null) growthBar.value = _plant.GrowthProgress;

        // Una planta marchita ya no puede recibir acciones.
        // Además, cada botón se desactiva si el jugador no puede pagarlo.
        GameEconomy eco = GameEconomy.Instance;
        bool canAct = !s.IsDead;
        if (fertilizerButton != null) fertilizerButton.interactable = canAct && (eco == null || eco.CanAfford(eco.FertilizerPrice));
        if (gelButton != null) gelButton.interactable = canAct && (eco == null || eco.CanAfford(eco.GelPrice));
        if (waterButton != null) waterButton.interactable = canAct && (eco == null || eco.CanAfford(eco.WaterPrice));

        if (eco != null)
        {
            SetText(fertilizerPriceText, PriceLabel(eco, eco.FertilizerPrice));
            SetText(gelPriceText, PriceLabel(eco, eco.GelPrice));
            SetText(waterPriceText, PriceLabel(eco, eco.WaterPrice));
        }
    }

    /// <summary>"Gratis" si el precio es 0; si no, la cantidad con moneda.</summary>
    private static string PriceLabel(GameEconomy eco, int price) => price <= 0 ? "Gratis" : eco.FormatMoney(price);

    /// <summary>Asigna texto solo si el campo existe (los textos son opcionales).</summary>
    private static void SetText(TMP_Text field, string value)
    {
        if (field != null) field.text = value;
    }

    private static string FormatTime(float seconds)
    {
        int total = Mathf.FloorToInt(seconds);
        return $"{total / 60:00}:{total % 60:00}"; // mm:ss
    }

    /// <summary>Etiqueta de salud con color (rich text de TextMeshPro).</summary>
    private static string HealthLabel(float health, bool dead)
    {
        if (dead) return "<color=#9E9E9E>Marchita</color>";
        if (health >= 70f) return "<color=#4CAF50>Sana</color>";
        if (health >= 40f) return "<color=#FFC107>Débil</color>";
        return "<color=#F44336>Crítica</color>";
    }
}
