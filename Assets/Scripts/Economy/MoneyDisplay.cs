using TMPro;
using UnityEngine;

/// <summary>
/// Muestra el dinero del jugador en pantalla y, opcionalmente, mensajes cortos
/// ("No tienes suficiente dinero...") que desaparecen solos.
/// Se actualiza por EVENTOS (solo cuando cambia el dinero), no cada frame.
/// </summary>
public class MoneyDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text moneyText;
    [Tooltip("Opcional: texto para avisos temporales.")]
    [SerializeField] private TMP_Text messageText;
    [SerializeField, Min(0.5f)] private float messageSeconds = 2.5f;

    private float _messageTimer;
    private GameEconomy _economy;

    private void Start()
    {
        _economy = GameEconomy.Instance;
        if (_economy == null)
        {
            Debug.LogWarning("[MoneyDisplay] No hay un GameEconomy en la escena.", this);
            return;
        }

        _economy.OnMoneyChanged += HandleMoneyChanged;
        _economy.OnMessage += HandleMessage;

        HandleMoneyChanged(_economy.Money); // mostramos el valor inicial
        if (messageText != null) messageText.text = "";
    }

    private void OnDestroy()
    {
        // Siempre desuscribirse de eventos.
        if (_economy == null) return;
        _economy.OnMoneyChanged -= HandleMoneyChanged;
        _economy.OnMessage -= HandleMessage;
    }

    private void Update()
    {
        // Cuenta atrás del aviso (tiempo sin escala: funciona aunque el juego esté en pausa).
        if (_messageTimer <= 0f) return;
        _messageTimer -= Time.unscaledDeltaTime;
        if (_messageTimer <= 0f && messageText != null) messageText.text = "";
    }

    private void HandleMoneyChanged(int money)
    {
        if (moneyText != null) moneyText.text = _economy.FormatMoney(money);
    }

    private void HandleMessage(string text)
    {
        if (messageText == null) return;
        messageText.text = text;
        _messageTimer = messageSeconds;
    }
}
