using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ventana de la tienda: muestra el estado del mercado, cuántas plantas hay listas para vender,
/// su valor estimado, y el botón "Vender todo". Se abre con un ShopTrigger (botón de UI u objeto de la escena).
/// Mientras está abierta se refresca varias veces por segundo, así se ve cómo se mueve el mercado.
/// </summary>
public class ShopWindow : TogglePanel
{
    public static ShopWindow Instance { get; private set; }

    [Header("Textos")]
    [SerializeField] private TMP_Text marketText;
    [SerializeField] private TMP_Text sellableText;
    [SerializeField] private TMP_Text totalText;

    [Header("Botones")]
    [SerializeField] private Button sellAllButton;
    [SerializeField] private Button closeButton;

    [Header("Mercado")]
    [SerializeField] private Color upColor = new Color(0.30f, 0.69f, 0.31f);
    [SerializeField] private Color downColor = new Color(0.96f, 0.26f, 0.21f);
    [Tooltip("Cada cuántos segundos se refrescan los números mientras la ventana está abierta.")]
    [SerializeField, Min(0.05f)] private float refreshSeconds = 0.25f;

    private float _timer;

    protected override void Awake()
    {
        base.Awake();

        if (Instance != null && Instance != this)
            Debug.LogWarning("[ShopWindow] Hay más de una ShopWindow en la escena.", this);
        Instance = this;

        if (sellAllButton != null) sellAllButton.onClick.AddListener(OnSellAllClicked);
        if (closeButton != null) closeButton.onClick.AddListener(Hide);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (sellAllButton != null) sellAllButton.onClick.RemoveListener(OnSellAllClicked);
        if (closeButton != null) closeButton.onClick.RemoveListener(Hide);
    }

    private void Update()
    {
        if (!IsOpen) return;

        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = refreshSeconds;
        Refresh();
    }

    protected override void OnShown() => Refresh();

    // El botón NO se desactiva si no hay plantas: así, al pulsarlo, el cartel explica por qué no se vendió nada.
    private void OnSellAllClicked()
    {
        PlantShop.SellAll();
        Refresh();
    }

    private void Refresh()
    {
        // Mercado
        if (marketText != null)
        {
            float multiplier = MarketSimulator.CurrentMultiplier;
            float percent = MarketSimulator.PercentVsBase;
            int direction = MarketSimulator.Direction;

            Color color = percent >= 0f ? upColor : downColor;
            string trend = direction > 0 ? "subiendo" : direction < 0 ? "bajando" : "estable";

            marketText.text = $"<b>Mercado:</b> <color=#{ColorUtility.ToHtmlStringRGB(color)}>" +
                              $"x{multiplier:0.00} ({percent:+0;-0;0}%)</color>  {trend}";
        }

        // Plantas listas y valor estimado
        int total = PlantShop.EstimateTotal(out int count);
        if (sellableText != null) sellableText.text = $"<b>Plantas listas para vender:</b> {count}";
        if (totalText != null) totalText.text = $"<b>Valor estimado:</b> {GameEconomy.FormatMoney(total)}";
    }
}
