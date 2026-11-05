using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Muestra un indicador sobre la planta SOLO cuando se puede vender (viva y en la fase mínima),
/// con su valor actual (que se mueve con el mercado). Va en la RAÍZ del prefab de la planta;
/// el objeto visual del indicador es un HIJO ('Panel Root') que se muestra y oculta solo.
///
/// Cómo se vende al hacer clic (según cómo construyas el indicador):
///  - Indicador 3D (sprite, malla...): ponle un Collider (NO trigger). El clic lo recoge PlantSelector.
///  - Indicador UI (Canvas en World Space): arrastra su Button a 'Indicator Button'.
/// En ambos casos, hacer clic en la planta misma también vende (se configura en PlantSelector).
/// </summary>
public class PlantSellIndicator : TogglePanel
{
    [Header("Indicador")]
    [Tooltip("Opcional: texto con el valor de venta actual (TextMeshPro 3D o TMP de un Canvas).")]
    [SerializeField] private TMP_Text valueText;
    [Tooltip("Solo si el indicador es UI: el botón que vende la planta al pulsarlo.")]
    [SerializeField] private Button indicatorButton;

    [Header("Animación")]
    [Tooltip("Cuánto sube y baja el indicador (unidades del mundo). 0 = quieto.")]
    [SerializeField, Min(0f)] private float bobAmplitude = 0.08f;
    [SerializeField, Min(0f)] private float bobSpeed = 2.5f;

    [Header("Rendimiento")]
    [Tooltip("Cada cuántos segundos se comprueba si la planta se puede vender y se actualiza el valor.")]
    [SerializeField, Min(0.05f)] private float refreshSeconds = 0.25f;

    private Plant _plant;
    private Vector3 _bobBasePosition;
    private float _timer;

    protected override void Awake()
    {
        base.Awake();

        _plant = GetComponentInParent<Plant>();
        if (_plant == null)
            Debug.LogWarning("[PlantSellIndicator] No hay un Plant en este objeto o en un padre.", this);

        if (panelRoot != null) _bobBasePosition = panelRoot.transform.localPosition;

        if (indicatorButton != null)
        {
            indicatorButton.onClick.AddListener(SellPlant);

            // Un Canvas en World Space necesita una cámara de eventos para que su botón responda.
            Canvas canvas = panelRoot != null ? panelRoot.GetComponentInParent<Canvas>(true) : null;
            if (canvas != null && canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null)
                canvas.worldCamera = Camera.main;
        }
    }

    private void OnDestroy()
    {
        if (indicatorButton != null) indicatorButton.onClick.RemoveListener(SellPlant);
    }

    private void Update()
    {
        if (_plant == null) return;

        _timer -= Time.unscaledDeltaTime;
        if (_timer <= 0f)
        {
            _timer = refreshSeconds;
            Refresh();
        }

        if (IsOpen && bobAmplitude > 0f) Bob();
    }

    /// <summary>¿El objeto tocado forma parte del indicador? (lo usa PlantSelector para el modo "solo indicador").</summary>
    public bool Owns(Transform t) => panelRoot != null && t.IsChildOf(panelRoot.transform);

    /// <summary>Vende la planta. La usa el botón del indicador (modo UI).</summary>
    public void SellPlant()
    {
        if (_plant == null || PlayerHand.IsBusy) return; // con algo en la mano, el clic es de esa acción
        PlantShop.SellPlant(_plant);
    }

    /// <summary>Muestra u oculta el indicador según si la planta se puede vender, y actualiza el valor.</summary>
    private void Refresh()
    {
        PlantValue value = PlantValuation.Evaluate(_plant);

        if (value.Sellable != IsOpen)
        {
            if (value.Sellable) Show();
            else Hide();
        }

        if (value.Sellable && valueText != null)
            valueText.text = GameEconomy.FormatMoney(value.Total);
    }

    /// <summary>Movimiento suave de subir y bajar, para llamar la atención del jugador.</summary>
    private void Bob()
    {
        float offset = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        panelRoot.transform.localPosition = _bobBasePosition + Vector3.up * offset;
    }
}
