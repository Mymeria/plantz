using TMPro;
using UnityEngine;

/// <summary>
/// Muestra el dinero del jugador y, opcionalmente, un cartel con avisos cortos
/// ("No tienes suficiente dinero...") que desaparece solo.
/// Se actualiza por EVENTOS (solo cuando cambia algo), no cada frame.
/// </summary>
public class MoneyDisplay : MonoBehaviour
{
    [SerializeField] private TMP_Text moneyText;
    [Tooltip("Texto del cartel de avisos. Debe estar FUERA de paneles que se desvanezcan solos.")]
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

        _economy.OnMoneyChanged += ShowMoney;
        _economy.OnMessage += ShowMessage;

        ShowMoney(_economy.Money);
        if (messageText != null) messageText.text = "";
    }

    private void OnDestroy()
    {
        if (_economy == null) return;
        _economy.OnMoneyChanged -= ShowMoney;
        _economy.OnMessage -= ShowMessage;
    }

    private void Update()
    {
        // Cuenta atrás del cartel (tiempo sin escala: funciona aunque el juego esté en pausa).
        if (_messageTimer <= 0f) return;
        _messageTimer -= Time.unscaledDeltaTime;
        if (_messageTimer <= 0f && messageText != null) messageText.text = "";
    }

    private void ShowMoney(int money)
    {
        if (moneyText != null) moneyText.text = GameEconomy.FormatMoney(money);
    }

    private void ShowMessage(string text)
    {
        if (messageText == null)
        {
            // Aviso útil: antes el cartel fallaba en silencio cuando este campo estaba vacío.
            Debug.LogWarning($"[MoneyDisplay] 'Message Text' no está asignado, no se puede mostrar: \"{text}\"", this);
            return;
        }

        messageText.gameObject.SetActive(true); // por si estaba desactivado en la jerarquía
        messageText.text = text;
        _messageTimer = messageSeconds;
    }
}
