using System;
using UnityEngine;

/// <summary>
/// Economía del juego: guarda el dinero del jugador y los precios de los insumos.
///
/// Todo el resto del juego la usa a través de métodos ESTÁTICOS que funcionan aunque no haya
/// economía en la escena (en ese caso todo es gratis), así ningún script necesita comprobar
/// "si existe GameEconomy":
///   GameEconomy.Pay(...)          cobra
///   GameEconomy.CanPay(...)       consulta
///   GameEconomy.Use(tipo, planta) cobra Y aplica abono/gel/agua
///   GameEconomy.Announce(...)     muestra un aviso al jugador
/// Debe haber UNA sola en la escena.
/// </summary>
[DefaultExecutionOrder(-100)] // se inicializa antes que los scripts que la consultan
public class GameEconomy : MonoBehaviour
{
    public static GameEconomy Instance { get; private set; }

    [Header("Dinero")]
    [SerializeField, Min(0)] private int startingMoney = 200;
    [Tooltip("Símbolo que se muestra delante de las cantidades.")]
    [SerializeField] private string currencySymbol = "$";

    [Header("Precios de los insumos (las plántulas tienen su precio en cada botón de spawn)")]
    [SerializeField, Min(0)] private int fertilizerPrice = 30;
    [SerializeField, Min(0)] private int gelPrice = 50;
    [Tooltip("0 = el riego es gratis.")]
    [SerializeField, Min(0)] private int waterPrice = 0;

    /// <summary>Dinero actual del jugador.</summary>
    public int Money { get; private set; }

    /// <summary>Se dispara cada vez que cambia el dinero (para actualizar la UI).</summary>
    public event Action<int> OnMoneyChanged;
    /// <summary>Mensajes para el jugador (ej. "No tienes suficiente dinero").</summary>
    public event Action<string> OnMessage;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[GameEconomy] Hay más de una GameEconomy en la escena. Se destruye la duplicada.", this);
            Destroy(this);
            return;
        }
        Instance = this;
        Money = startingMoney;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // =====================================================================================
    //  API ESTÁTICA (segura aunque no exista una GameEconomy en la escena)
    // =====================================================================================

    /// <summary>Precio de un insumo (0 si no hay economía o es gratis).</summary>
    public static int PriceOf(ToolType type)
    {
        if (Instance == null) return 0;
        switch (type)
        {
            case ToolType.Fertilizer: return Instance.fertilizerPrice;
            case ToolType.Gel: return Instance.gelPrice;
            case ToolType.Water: return Instance.waterPrice;
            default: return 0;
        }
    }

    /// <summary>Nombre del insumo para los mensajes ("no tienes dinero para el abono").</summary>
    public static string ConceptOf(ToolType type)
    {
        switch (type)
        {
            case ToolType.Fertilizer: return "el abono";
            case ToolType.Gel: return "el gel";
            case ToolType.Water: return "el agua";
            default: return "esto";
        }
    }

    /// <summary>¿Alcanza el dinero? (siempre true si no hay economía).</summary>
    public static bool CanPay(int amount) => amount <= 0 || Instance == null || Instance.Money >= amount;

    /// <summary>Como CanPay, pero si NO alcanza avisa al jugador con un mensaje.</summary>
    public static bool CanAffordOrWarn(int amount, string concept)
    {
        if (CanPay(amount)) return true;
        Announce($"No tienes suficiente dinero para {concept} ({FormatMoney(amount)}).");
        return false;
    }

    /// <summary>Cobra. Devuelve false (y avisa) si no alcanza. Gratis si no hay economía.</summary>
    public static bool Pay(int amount, string concept)
    {
        if (!CanAffordOrWarn(amount, concept)) return false;

        if (amount > 0 && Instance != null)
        {
            Instance.Money -= amount;
            Instance.OnMoneyChanged?.Invoke(Instance.Money);
        }
        return true;
    }

    /// <summary>
    /// Cobra el insumo Y aplica su efecto a la planta (abono, gel o agua).
    /// Solo funciona con plantas vivas. Un único punto de entrada para todas las compras de insumos.
    /// </summary>
    public static bool Use(ToolType type, Plant plant)
    {
        if (plant == null || plant.IsDead) return false;
        if (!Pay(PriceOf(type), ConceptOf(type))) return false;

        switch (type)
        {
            case ToolType.Fertilizer: return plant.ApplyFertilizer();
            case ToolType.Gel: return plant.ApplyGel();
            case ToolType.Water: return plant.Water();
            default: return false;
        }
    }

    /// <summary>Suma dinero (ventas, recompensas...).</summary>
    public static void AddMoney(int amount)
    {
        if (amount <= 0 || Instance == null) return;
        Instance.Money += amount;
        Instance.OnMoneyChanged?.Invoke(Instance.Money);
    }

    /// <summary>Muestra un aviso al jugador (lo recoge MoneyDisplay).</summary>
    public static void Announce(string text)
    {
        if (Instance != null) Instance.OnMessage?.Invoke(text);
        else Debug.Log("[Aviso] " + text);
    }

    /// <summary>Cantidad con símbolo y separador de miles. Ej: "$1,250".</summary>
    public static string FormatMoney(int amount)
    {
        string symbol = Instance != null ? Instance.currencySymbol : "$";
        return $"{symbol}{amount:N0}";
    }

    /// <summary>"Gratis" si el precio es 0; si no, la cantidad con moneda.</summary>
    public static string FormatPrice(int price) => price <= 0 ? "Gratis" : FormatMoney(price);
}
