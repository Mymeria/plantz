using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Simula un mercado: un multiplicador que sube y baja con el tiempo y que se aplica al valor de venta.
/// Para que se sienta REAL combina cuatro ingredientes:
///   1) Ruido aleatorio en cada "tick" (pequeños vaivenes).
///   2) Regreso a la media: si se aleja mucho del nivel normal, algo lo empuja de vuelta.
///   3) Un ciclo lento (temporadas / demanda) que lo hace subir y bajar suavemente.
///   4) Eventos ocasionales (alta demanda, exceso de oferta) que lo sacuden y luego se disipan.
/// Además, vender muchas plantas de golpe presiona el precio hacia abajo (como en un mercado real).
///
/// Debe haber UNA en la escena. Sin ella, el multiplicador es siempre 1.00.
/// </summary>
[DefaultExecutionOrder(-90)]
public class MarketSimulator : MonoBehaviour
{
    public static MarketSimulator Instance { get; private set; }

    [Header("Nivel del mercado")]
    [Tooltip("Multiplicador 'normal' al que el mercado tiende a volver (1 = valor base).")]
    [SerializeField, Min(0.1f)] private float baseMultiplier = 1f;
    [Tooltip("Suelo: el mercado nunca bajará de aquí.")]
    [SerializeField, Min(0.05f)] private float minMultiplier = 0.5f;
    [Tooltip("Techo: el mercado nunca subirá de aquí.")]
    [SerializeField, Min(0.1f)] private float maxMultiplier = 2f;

    [Header("Ritmo")]
    [Tooltip("Cada cuántos segundos el mercado 'decide' un nuevo movimiento.")]
    [SerializeField, Min(0.5f)] private float tickSeconds = 4f;
    [Tooltip("Suavizado: más alto = el valor mostrado sigue al objetivo más lentamente.")]
    [SerializeField, Min(0.05f)] private float smoothSeconds = 1.5f;
    [Tooltip("Velocidad general del mercado (1 = normal, 0 = congelado).")]
    [SerializeField, Min(0f)] private float speed = 1f;

    [Header("Variación aleatoria")]
    [Tooltip("Tamaño de los vaivenes por tick. 0.04 = movimientos de unos ±4%.")]
    [SerializeField, Range(0f, 0.3f)] private float volatility = 0.04f;
    [Tooltip("Qué tan fuerte lo jala hacia el nivel normal. Más alto = fluctúa menos tiempo lejos de la media.")]
    [SerializeField, Range(0f, 1f)] private float meanReversion = 0.08f;

    [Header("Ciclo lento (temporadas)")]
    [Tooltip("Amplitud del ciclo: 0.08 = sube y baja hasta ±8% con el paso del tiempo.")]
    [SerializeField, Range(0f, 0.5f)] private float seasonAmplitude = 0.08f;
    [Tooltip("Segundos que dura un ciclo completo.")]
    [SerializeField, Min(10f)] private float seasonPeriodSeconds = 240f;

    [Header("Eventos del mercado")]
    [Tooltip("Probabilidad de que en un tick ocurra un evento (0.03 = 3%, aprox. uno cada 2 minutos).")]
    [SerializeField, Range(0f, 1f)] private float eventChancePerTick = 0.03f;
    [Tooltip("Fuerza máxima de un evento. 0.18 = hasta ~18%.")]
    [SerializeField, Range(0f, 0.8f)] private float eventMagnitude = 0.18f;
    [Tooltip("Mostrar un aviso al jugador cuando ocurre un evento.")]
    [SerializeField] private bool announceEvents = true;

    [Header("Impacto de las ventas")]
    [Tooltip("Cuánto baja el precio por cada planta vendida (0.02 = ~2%). 0 = las ventas no afectan al mercado.")]
    [SerializeField, Range(0f, 0.2f)] private float priceImpactPerSale = 0.02f;

    [Header("Aleatoriedad")]
    [Tooltip("Con semilla fija el mercado se comporta igual en cada partida (útil para balancear).")]
    [SerializeField] private bool useSeed = false;
    [SerializeField] private int seed = 12345;

    [Header("Historial")]
    [Tooltip("Cuántos valores se guardan para poder dibujar una gráfica.")]
    [SerializeField, Range(10, 300)] private int historySize = 60;

    // ---------- Estado ----------
    private System.Random _rng;
    private float _logDeviation;   // desviación del mercado respecto a la media, en escala logarítmica
    private float _clock;          // tiempo simulado (para el ciclo lento)
    private float _tickTimer;
    private float _current;        // multiplicador mostrado (suavizado)
    private float _target;         // multiplicador hacia el que se mueve
    private float _velocity;       // usada por SmoothDamp
    private readonly List<float> _history = new List<float>();

    // ---------- API pública ----------

    /// <summary>Multiplicador actual (1.00 si no hay MarketSimulator en la escena).</summary>
    public static float CurrentMultiplier => Instance != null ? Instance._current : 1f;

    /// <summary>Cambio porcentual respecto al nivel normal. Ej: +12 o -8.</summary>
    public static float PercentVsBase =>
        Instance != null ? (Instance._current / Instance.baseMultiplier - 1f) * 100f : 0f;

    /// <summary>+1 si el mercado va subiendo, -1 si va bajando, 0 si está estable (o no hay mercado).</summary>
    public static int Direction
    {
        get
        {
            if (Instance == null) return 0;
            float diff = Instance._target - Instance._current;
            if (Mathf.Abs(diff) < 0.002f) return 0;
            return diff > 0f ? 1 : -1;
        }
    }

    /// <summary>Últimos valores del mercado (del más antiguo al más reciente), para dibujar gráficas.</summary>
    public IReadOnlyList<float> History => _history;

    /// <summary>Se dispara en cada tick con el nuevo objetivo del mercado.</summary>
    public event Action<float> OnTick;

    /// <summary>Avisa al mercado de que se vendieron plantas: el precio baja un poco y luego se recupera solo.</summary>
    public static void RegisterSale(int plantsSold)
    {
        if (Instance == null || plantsSold <= 0) return;
        Instance._logDeviation -= Instance.priceImpactPerSale * plantsSold;
        Instance.ClampDeviation();
    }

    // ---------- Ciclo de vida ----------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[MarketSimulator] Hay más de un MarketSimulator en la escena. Se destruye el duplicado.", this);
            enabled = false; // este duplicado no debe simular nada
            Destroy(this);
            return;
        }
        Instance = this;

        _rng = useSeed ? new System.Random(seed) : new System.Random();
        _logDeviation = 0f;
        _target = _current = ComputeTarget();
        PushHistory(_target);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        float dt = Time.deltaTime * speed;
        if (dt > 0f)
        {
            _clock += dt;
            _tickTimer += dt;
            while (_tickTimer >= tickSeconds)
            {
                _tickTimer -= tickSeconds;
                Tick();
            }
        }

        // El ciclo lento cambia de forma continua, así que el objetivo se recalcula cada frame...
        _target = ComputeTarget();
        // ...y el valor mostrado lo sigue con suavidad (así la cifra se "desliza" en vez de saltar).
        _current = Mathf.SmoothDamp(_current, _target, ref _velocity, smoothSeconds, Mathf.Infinity, Time.deltaTime);
    }

    // ---------- Simulación ----------

    /// <summary>Un "paso" del mercado: ruido + regreso a la media + (a veces) un evento.</summary>
    private void Tick()
    {
        // 1) Ruido gaussiano y 2) regreso a la media (proceso de Ornstein-Uhlenbeck).
        _logDeviation += -meanReversion * _logDeviation + Gaussian() * volatility;

        // 3) Evento ocasional.
        if (NextFloat() < eventChancePerTick)
        {
            float direction = NextFloat() < 0.5f ? -1f : 1f;
            float strength = eventMagnitude * (0.5f + 0.5f * NextFloat());
            _logDeviation += direction * strength;

            if (announceEvents)
            {
                int percent = Mathf.RoundToInt(strength * 100f);
                GameEconomy.Announce(direction > 0f
                    ? $"Alta demanda: el mercado sube un {percent}%."
                    : $"Exceso de oferta: el mercado cae un {percent}%.");
            }
        }

        ClampDeviation();

        float target = ComputeTarget();
        PushHistory(target);
        OnTick?.Invoke(target);
    }

    /// <summary>Multiplicador objetivo = base x e^(desviación + ciclo lento), limitado a [min, max].</summary>
    private float ComputeTarget()
    {
        float season = seasonAmplitude * Mathf.Sin(_clock * (2f * Mathf.PI) / seasonPeriodSeconds);
        float multiplier = baseMultiplier * Mathf.Exp(_logDeviation + season);
        return Mathf.Clamp(multiplier, minMultiplier, maxMultiplier);
    }

    /// <summary>Evita que la desviación se salga de los límites (en escala logarítmica).</summary>
    private void ClampDeviation()
    {
        float low = Mathf.Log(minMultiplier / baseMultiplier);
        float high = Mathf.Log(maxMultiplier / baseMultiplier);
        _logDeviation = Mathf.Clamp(_logDeviation, low, high);
    }

    private void PushHistory(float value)
    {
        _history.Add(value);
        if (_history.Count > historySize) _history.RemoveAt(0);
    }

    // ---------- Aleatoriedad ----------

    private float NextFloat() => (float)_rng.NextDouble();

    /// <summary>Número aleatorio con distribución normal (media 0, desviación 1) por Box-Muller.</summary>
    private float Gaussian()
    {
        double u1 = 1.0 - _rng.NextDouble(); // (0, 1]: evita Log(0)
        double u2 = _rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
    }
}
