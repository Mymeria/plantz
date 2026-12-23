using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ventana de la tienda: muestra cuántas plantas hay listas para vender, su valor total,
/// y el botón "Vender todo". Se abre con un ShopTrigger (botón de UI u objeto de la escena).
/// Mientras está abierta se refresca varias veces por segundo.
/// </summary>
public class ShopWindow : TogglePanel
{
    public static ShopWindow Instance { get; private set; }

    [SerializeField] private Texture2D notebook;
    private NotebookView book;
    private TMP_Text market, note;

    [Header("Textos")]
    [SerializeField] private TMP_Text sellableText;
    [SerializeField] private TMP_Text totalText;

    [Header("Botones")]
    [SerializeField] private Button sellAllButton;
    [SerializeField] private Button closeButton;

    [Header("Rendimiento")]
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

        // Escape cierra la tienda (y marca la acción para que el mismo Escape no abra también el menú de pausa).
        if (GameInput.EscapePressed)
        {
            Hide();
            PlayerHand.MarkAction();
            return;
        }

        _timer -= Time.unscaledDeltaTime;
        if (_timer > 0f) return;
        _timer = refreshSeconds;
        Refresh();
    }

    protected override void OnShown()
    {
        if (notebook != null && book == null)
        {
            book = new NotebookView(panelRoot, notebook, closeButton, totalText.font);
            market = book.Field(null, 108, 423, 434, 60, 29, FontStyles.Bold, NotebookView.Forest);
            note = book.Field(null, 111, 495, 428, 97, 24, FontStyles.Italic);
            book.Field(sellableText, 670, 235, 410, 80, 53, FontStyles.Bold);
            book.Field(totalText, 665, 381, 420, 86, 55, FontStyles.Bold, NotebookView.Forest);
            book.Sell(sellAllButton);
        }
        Refresh();
    }

    // El botón NO se desactiva si no hay plantas: así, al pulsarlo, el cartel explica por qué no se vendió nada.
    private void OnSellAllClicked()
    {
        PlantShop.SellAll();
        Refresh();
    }

    private void Refresh()
    {
        int total = PlantShop.EstimateTotal(out int count);
        if (book != null)
        {
            market.text = $"Precio de mercado   ×{MarketSimulator.CurrentMultiplier:0.00}";
            sellableText.text = count.ToString();
            totalText.text = GameEconomy.FormatMoney(total);
            note.text = count == 0
                ? "Todavía no hay plantas listas. Consulta su ficha para saber cuándo venderlas."
                : "Venderás todas las plantas listas y podrás volver a sembrar en su lugar.";
            return;
        }
        if (sellableText != null) sellableText.text = $"<b>Plantas listas para vender:</b> {count}";
        if (totalText != null) totalText.text = $"<b>Valor total:</b> {GameEconomy.FormatMoney(total)}";
    }
}
