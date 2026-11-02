using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Base de los botones que cuestan dinero (plántulas, herramientas). Concentra lo que antes estaba
/// repetido en cada botón: conectar el clic, suscribirse a la economía y mostrar el precio.
///
/// IMPORTANTE: el botón NUNCA se desactiva por falta de dinero. Si se desactivara, el jugador no podría
/// hacer clic y jamás vería el cartel "No tienes suficiente dinero". En su lugar, el precio se pone en
/// rojo y, al pulsar, el cartel explica qué pasa.
/// </summary>
[RequireComponent(typeof(Button))]
public abstract class PurchaseButton : MonoBehaviour
{
    [Header("Precio")]
    [Tooltip("Opcional: texto donde se muestra el precio.")]
    [SerializeField] protected TMP_Text priceLabel;
    [Tooltip("Color del precio cuando el jugador no puede pagarlo.")]
    [SerializeField] private Color unaffordableColor = new Color(1f, 0.35f, 0.35f);

    private Button _button;
    private GameEconomy _economy;
    private Color _normalColor;

    /// <summary>Precio actual de lo que vende este botón.</summary>
    protected abstract int Price { get; }

    /// <summary>Qué hacer al pulsar el botón.</summary>
    protected abstract void OnPressed();

    protected virtual void Awake()
    {
        _button = GetComponent<Button>();
        _button.onClick.AddListener(OnPressed);
        if (priceLabel != null) _normalColor = priceLabel.color; // el color original es el de "se puede pagar"
    }

    protected virtual void Start()
    {
        _economy = GameEconomy.Instance;
        if (_economy != null) _economy.OnMoneyChanged += OnMoneyChanged;
        Refresh();
    }

    protected virtual void OnDestroy()
    {
        if (_button != null) _button.onClick.RemoveListener(OnPressed);
        if (_economy != null) _economy.OnMoneyChanged -= OnMoneyChanged;
    }

    private void OnMoneyChanged(int money) => Refresh();

    /// <summary>Actualiza el texto y el color del precio. Los hijos pueden ampliarlo.</summary>
    protected virtual void Refresh()
    {
        if (priceLabel == null) return;
        priceLabel.text = GameEconomy.FormatPrice(Price);
        priceLabel.color = GameEconomy.CanPay(Price) ? _normalColor : unaffordableColor;
    }
}
