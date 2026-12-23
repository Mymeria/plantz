using System;
using UnityEngine;

// =====================================================================================
//  TIPOS DE APOYO
// =====================================================================================

/// <summary>Las 5 fases del ciclo de vida, de retoño a planta grande.</summary>
public enum PlantPhase
{
    Sprout = 0,   // Retoño
    Seedling = 1, // Plántula
    Young = 2,    // Joven
    Mature = 3,   // Madura
    Full = 4      // Grande (desarrollo completo)
}

/// <summary>Configuración de UNA fase. Se edita en el Inspector del prefab.</summary>
[Serializable]
public class PlantPhaseConfig
{
    public PlantPhase phase;
    public string displayName;

    [Tooltip("Segundos de 'tiempo de crecimiento' acumulado necesarios para ENTRAR a esta fase.")]
    [Min(0f)] public float startsAtGrowthTime;

    [Tooltip("Altura (cm) que tiene la planta al entrar a esta fase.")]
    [Min(0f)] public float heightCm;

    [Tooltip("Modelo 3D de esta fase (hijo del prefab). Solo el de la fase actual estará activo.")]
    public GameObject model;

    [Header("Ilustración del cuaderno")]
    [Tooltip("Imagen principal. También se usa cuando falta la variante del estado actual.")]
    public Sprite sana;
    [Tooltip("Salud entre 40% y menos del 70%. Opcional.")]
    public Sprite debil;
    [Tooltip("Salud inferior al 40% mientras siga viva. Opcional.")]
    public Sprite critica;
    [Tooltip("Cuando la planta ha muerto en esta fase. Opcional.")]
    public Sprite muerta;

    public Sprite Illustration(float health, bool dead)
    {
        Sprite variant = dead ? muerta :
            health >= PlantInfoFormat.HealthyThreshold ? sana :
            health >= PlantInfoFormat.WeakThreshold ? debil : critica;
        return variant != null ? variant : sana;
    }

    [TextArea(2, 3)] public string description;
}

/// <summary>
/// "Foto" inmutable del estado de la planta en un instante.
/// La UI y otros sistemas leen esto en lugar de tocar los campos internos (encapsulación).
/// </summary>
public readonly struct PlantSnapshot
{
    public readonly PlantPhase Phase;
    public readonly string PhaseName;
    public readonly float LifetimeSeconds;   // tiempo desde que se plantó
    public readonly float HeightCm;
    public readonly bool FertilizerActive;   // ¿fertilizante haciendo efecto ahora?
    public readonly int FertilizerCount;     // veces que se fertilizó en total
    public readonly bool GelActive;          // ¿gel haciendo efecto ahora?
    public readonly int GelCount;            // veces que se aplicó gel en total
    public readonly float Health;            // 0-100
    public readonly float Stress;            // 0-100 (más alto = peor)
    public readonly bool IsDead;

    public PlantSnapshot(PlantPhase phase, string phaseName, float lifetime, float height,
        bool fertActive, int fertCount, bool gelActive, int gelCount, float health, float stress, bool dead)
    {
        Phase = phase; PhaseName = phaseName; LifetimeSeconds = lifetime; HeightCm = height;
        FertilizerActive = fertActive; FertilizerCount = fertCount;
        GelActive = gelActive; GelCount = gelCount; Health = health; Stress = stress; IsDead = dead;
    }
}

// =====================================================================================
//  COMPONENTE PRINCIPAL (va en la RAÍZ del prefab de la planta 3D)
// =====================================================================================

/// <summary>
/// Planta 3D autónoma y reutilizable como prefab. Gestiona:
///  - Fase actual (5 fases, cada una con su modelo 3D) según el "tiempo de crecimiento".
///  - Tiempo de vida, altura y salud.
///  - Efectos de acciones del jugador: fertilizante, gel y riego.
///  - Un tinte de color según la salud (verde sano -> amarillo -> marrón marchito).
///
/// IDEA CLAVE: hay dos relojes.
///   * Lifetime:   tiempo (simulado) desde que se plantó. Siempre avanza.
///   * GrowthTime: "tiempo de crecimiento". Avanza MÁS RÁPIDO con fertilizante/gel/buena salud
///                 y más lento (o se detiene) si la planta está enferma.
/// Las fases dependen de GrowthTime, por eso las acciones del jugador cambian la evolución.
/// </summary>
public class Plant : MonoBehaviour
{
    // ---------------------------------- CONFIGURACIÓN ----------------------------------

    [Header("Identidad")]
    [Tooltip("Nombre que se muestra en el panel de información.")]
    [SerializeField] private string plantName = "Planta";

    [Header("Fases de crecimiento")]
    [SerializeField] private PlantPhaseConfig[] phases = new PlantPhaseConfig[5];

    [Header("Efecto de crecimiento")]
    [SerializeField] private GameObject growthVfx;
    [SerializeField, Min(0.05f)] private float emissionSeconds = 0.8f;
    [SerializeField, Min(0.01f)] private float effectScale = 0.5f;

    [Header("Tiempo")]
    [Tooltip("Multiplicador global de velocidad (lo controla el manager o un slider).")]
    [SerializeField, Min(0f)] private float timeScale = 1f;

    [Header("Salud")]
    [SerializeField, Range(0f, 100f)] private float startHealth = 80f;
    [Tooltip("Puntos de salud que se pierden por segundo de forma natural.")]
    [SerializeField, Min(0f)] private float baseHealthDecayPerSecond = 0.6f;
    [Tooltip("Salud que recupera cada riego.")]
    [SerializeField, Min(0f)] private float waterHealthRestore = 25f;

    [Header("Fertilizante NPK")]
    [SerializeField, Min(0f)] private float fertilizerDuration = 30f;
    [Tooltip("Bonus de velocidad de crecimiento mientras dura. 0.5 = +50%.")]
    [SerializeField, Min(0f)] private float fertilizerGrowthBonus = 0.5f;
    [Tooltip("Salud que se recupera al aplicarlo.")]
    [SerializeField, Min(0f)] private float fertilizerHealthBoost = 10f;

    [Header("Hidrogel de liberación lenta")]
    [SerializeField, Min(0f)] private float gelDuration = 90f;
    [Tooltip("Bonus de crecimiento mientras dura (menor que el fertilizante pero más duradero).")]
    [SerializeField, Min(0f)] private float gelGrowthBonus = 0.25f;
    [Tooltip("Reducción de la pérdida de salud mientras dura. 0.7 = pierde 70% menos.")]
    [SerializeField, Range(0f, 1f)] private float gelDecayReduction = 0.7f;

    [Header("Estrés")]
    [Tooltip("Estrés con el que nace la planta (0-100).")]
    [SerializeField, Range(0f, 100f)] private float startStress = 10f;
    [Tooltip("Puntos de estrés que sube por segundo de forma natural (sol, suelo seco...).")]
    [SerializeField, Min(0f)] private float baseStressGainPerSecond = 0.5f;
    [Tooltip("Cuánto se reduce la subida de estrés mientras el gel está activo. 0.7 = 70% menos (el gel retiene agua).")]
    [SerializeField, Range(0f, 1f)] private float gelStressReduction = 0.7f;
    [Tooltip("Cuánto se reduce la subida de estrés mientras el fertilizante está activo.")]
    [SerializeField, Range(0f, 1f)] private float fertilizerStressReduction = 0.3f;
    [Tooltip("Estrés que se quita al regar.")]
    [SerializeField, Min(0f)] private float waterStressRelief = 30f;
    [Tooltip("Estrés que se quita al aplicar fertilizante.")]
    [SerializeField, Min(0f)] private float fertilizerStressRelief = 10f;

    [Header("Valor de venta")]
    [Tooltip("Aquí se ajusta el VALOR BASE de este cultivo, la fase mínima de venta y cómo afecta el estrés.")]
    [SerializeField] private PlantSellSettings sell = new PlantSellSettings();

    [Header("Visual 3D")]
    [Tooltip("Objeto hijo que se escala al crecer. Ponle aquí el collider. Si está vacío se usa la raíz.")]
    [SerializeField] private Transform visualRoot;
    [Tooltip("Si está activo, la planta crece de forma continua escalando el VisualRoot.")]
    [SerializeField] private bool scaleWithHeight = true;
    [SerializeField, Min(0.01f)] private float minVisualScale = 0.5f;
    [SerializeField, Min(0.01f)] private float maxVisualScale = 1f;
    [Tooltip("Opcional: Animator con parámetro int 'Phase'.")]
    [SerializeField] private Animator animator;

    [Header("Muerte")]
    [Tooltip("Modelo 3D que se muestra cuando la salud llega a 0 (hijo de VisualRoot, déjalo DESACTIVADO). " +
             "Si está vacío, se conserva el último modelo teñido de marrón.")]
    [SerializeField] private GameObject deadModel;
    [SerializeField, TextArea(2, 3)] private string deadDescription = "La planta se marchitó por falta de cuidados.";

    [Header("Tinte por salud (opcional)")]
    [Tooltip("Renderers a teñir según la salud (hojas, tallo...).")]
    [SerializeField] private Renderer[] tintRenderers;
    [SerializeField] private Color healthyColor = Color.white;
    [SerializeField] private Color weakColor = new Color(0.85f, 0.8f, 0.4f);
    [SerializeField] private Color deadColor = new Color(0.35f, 0.25f, 0.15f);

    // ------------------------------------ ESTADO ---------------------------------------

    private float _lifetime;
    private float _growthTime;
    private float _health;
    private float _stress;
    private float _fertilizerTimeLeft;
    private float _gelTimeLeft;
    private int _fertilizerCount;
    private int _gelCount;
    private int _phaseIndex = -1;
    private float _heightCm;
    private bool _isDead;
    private float _lastTintedHealth = -999f;

    private static readonly int PhaseHash = Animator.StringToHash("Phase");

    // ------------------------------------ EVENTOS --------------------------------------

    /// <summary>Cambió de fase (para sonidos, partículas, UI...).</summary>
    public event Action<Plant, PlantPhaseConfig> OnPhaseChanged;
    /// <summary>El jugador aplicó una acción o cambió algo importante.</summary>
    public event Action<Plant> OnStateChanged;
    /// <summary>La salud llegó a 0.</summary>
    public event Action<Plant> OnDied;

    // ------------------------------- PROPIEDADES PÚBLICAS ------------------------------

    public bool IsDead => _isDead;
    public int PhaseNumber => Mathf.Max(0, _phaseIndex) + 1;
    public int PhaseCount => phases.Length;
    public Sprite NotebookSprite => phases[PhaseNumber - 1].Illustration(_health, _isDead);
    public PlantPhase CurrentPhase => phases[Mathf.Max(0, _phaseIndex)].phase;

    /// <summary>Nombre de la planta para mostrar en UI.</summary>
    public string PlantName => plantName;

    /// <summary>Texto didáctico de la fase actual.</summary>
    public string PhaseDescription => _isDead ? deadDescription : phases[Mathf.Max(0, _phaseIndex)].description;

    /// <summary>Segundos restantes de efecto del fertilizante (0 si no está activo).</summary>
    public float FertilizerTimeLeft => _fertilizerTimeLeft;

    /// <summary>Segundos restantes de efecto del gel (0 si no está activo).</summary>
    public float GelTimeLeft => _gelTimeLeft;

    /// <summary>Ajustes de venta (valor base, fase mínima, curva de estrés).</summary>
    public PlantSellSettings SellSettings => sell;

    /// <summary>Nombre configurado de una fase (ej. "Grande").</summary>
    public string GetPhaseName(PlantPhase phase)
    {
        foreach (PlantPhaseConfig cfg in phases)
            if (cfg.phase == phase) return cfg.displayName;
        return phase.ToString();
    }

    /// <summary>Progreso global 0-1 desde retoño hasta planta grande.</summary>
    public float GrowthProgress =>
        Mathf.Clamp01(_growthTime / Mathf.Max(0.0001f, phases[phases.Length - 1].startsAtGrowthTime));

    // =====================================================================================
    //  CICLO DE VIDA DE UNITY
    // =====================================================================================

    private void Awake()
    {
        if (visualRoot == null) visualRoot = transform; // respaldo si no se asignó
    }

    private void OnEnable()
    {
        // Cada vez que se instancia/activa el prefab, el estado arranca limpio.
        ResetPlant();
    }

    /// <summary>
    /// Se llama al añadir el componente o con "Reset" en el Inspector.
    /// Rellena 5 fases por defecto para que el prefab funcione "de fábrica".
    /// </summary>
    private void Reset()
    {
        phases = new[]
        {
            new PlantPhaseConfig { phase = PlantPhase.Sprout,   displayName = "Retoño",   startsAtGrowthTime = 0f,   heightCm = 2f,  description = "Acaba de germinar." },
            new PlantPhaseConfig { phase = PlantPhase.Seedling, displayName = "Plántula", startsAtGrowthTime = 20f,  heightCm = 8f,  description = "Aparecen las primeras hojas." },
            new PlantPhaseConfig { phase = PlantPhase.Young,    displayName = "Joven",    startsAtGrowthTime = 50f,  heightCm = 20f, description = "Crece el tallo y las raíces." },
            new PlantPhaseConfig { phase = PlantPhase.Mature,   displayName = "Madura",   startsAtGrowthTime = 90f,  heightCm = 40f, description = "Follaje denso y fuerte." },
            new PlantPhaseConfig { phase = PlantPhase.Full,     displayName = "Grande",   startsAtGrowthTime = 140f, heightCm = 60f, description = "Desarrollo completo." },
        };
    }

    private void Update()
    {
        if (_isDead || GardenTutorial.FreezePlants) return;

        // Delta de tiempo escalado: independiente de los FPS.
        float dt = Time.deltaTime * timeScale;
        if (dt <= 0f) return; // simulación en pausa

        _lifetime += dt;                              // 1) el tiempo de vida siempre avanza
        TickEffects(dt);                              // 2) consumimos duración de fertilizante/gel
        TickHealth(dt);
        TickStress(dt);                               // 3) la salud se degrada de forma natural
        if (_isDead) return;                          //    (pudo morir en el paso anterior)
        _growthTime += dt * GetGrowthMultiplier();    // 4) crecimiento afectado por las acciones

        UpdatePhaseAndHeight();                       // 5) recalcula fase, altura y modelo
        UpdateTint(false);                            // 6) color según salud
    }

    // =====================================================================================
    //  ACCIONES DEL JUGADOR (API pública)
    // =====================================================================================

    /// <summary>
    /// ¿Se puede aplicar este insumo ahora mismo? Es la ÚNICA regla del juego para esto:
    ///  - Abono y agua: solo en plantas vivas.
    ///  - Gel: además la planta debe tener FERTILIZANTE ACTIVO.
    /// 'reason' explica al jugador por qué no se puede (null si se puede).
    /// </summary>
    public bool CanApply(ToolType type, out string reason)
    {
        reason = null;

        if (_isDead)
        {
            reason = "Esto solo se puede usar en plantas vivas.";
            return false;
        }

        switch (type)
        {
            case ToolType.Fertilizer:
            case ToolType.Water:
                return true;

            case ToolType.Gel:
                if (_fertilizerTimeLeft > 0f) return true;
                reason = "El gel solo se puede aplicar si la planta tiene fertilizante activo.";
                return false;

            default:
                reason = "Esta herramienta no se aplica con este método.";
                return false;
        }
    }

    /// <summary>Aplica fertilizante NPK: acelera el crecimiento un tiempo y da un poco de salud.</summary>
    public bool ApplyFertilizer()
    {
        if (!CanApply(ToolType.Fertilizer, out _)) return false;
        _fertilizerTimeLeft = fertilizerDuration; // si ya había, se renueva (no se acumula)
        _fertilizerCount++;
        AddHealth(fertilizerHealthBoost);
        AddStress(-fertilizerStressRelief);
        NotifyChanged();
        return true;
    }

    /// <summary>Aplica hidrogel: efecto largo, retiene agua y reduce el desgaste de salud.</summary>
    public bool ApplyGel()
    {
        if (!CanApply(ToolType.Gel, out _)) return false; // exige fertilizante activo
        _gelTimeLeft = gelDuration;
        _gelCount++;
        NotifyChanged();
        return true;
    }

    /// <summary>Riega la planta: recupera salud.</summary>
    public bool Water()
    {
        if (!CanApply(ToolType.Water, out _)) return false;
        AddHealth(waterHealthRestore);
        AddStress(-waterStressRelief); // regar alivia el estrés
        NotifyChanged();
        return true;
    }

    /// <summary>Cambia la velocidad de simulación (0 = pausa).</summary>
    public void SetTimeScale(float scale) => timeScale = Mathf.Max(0f, scale);

    /// <summary>Devuelve el estado actual como una foto inmutable (para UI, guardado, etc.).</summary>
    public PlantSnapshot GetSnapshot()
    {
        PlantPhaseConfig cfg = phases[Mathf.Max(0, _phaseIndex)];
        return new PlantSnapshot(cfg.phase, cfg.displayName, _lifetime, _heightCm,
            _fertilizerTimeLeft > 0f, _fertilizerCount, _gelTimeLeft > 0f, _gelCount,
            _health, _stress, _isDead);
    }

    /// <summary>Deja la planta como recién plantada (retoño).</summary>
    public void ResetPlant()
    {
        _lifetime = 0f; _growthTime = 0f; _health = startHealth; _stress = startStress;
        _fertilizerTimeLeft = 0f; _gelTimeLeft = 0f;
        _fertilizerCount = 0; _gelCount = 0;
        _isDead = false; _phaseIndex = -1;

        if (visualRoot == null) visualRoot = transform;

        UpdatePhaseAndHeight();
        NotifyChanged();
    }

    // =====================================================================================
    //  LÓGICA INTERNA
    // =====================================================================================

    /// <summary>Resta tiempo restante a los efectos activos.</summary>
    private void TickEffects(float dt)
    {
        if (_fertilizerTimeLeft > 0f) _fertilizerTimeLeft = Mathf.Max(0f, _fertilizerTimeLeft - dt);
        if (_gelTimeLeft > 0f) _gelTimeLeft = Mathf.Max(0f, _gelTimeLeft - dt);
    }

    /// <summary>Degrada la salud; el gel reduce esa degradación.</summary>
    private void TickHealth(float dt)
    {
        float decay = baseHealthDecayPerSecond;
        if (_gelTimeLeft > 0f) decay *= (1f - gelDecayReduction);

        _health = Mathf.Max(0f, _health - decay * dt);

        if (_health <= 0f)
        {
            _isDead = true;
            if (deadModel != null) ShowModel(deadModel); // sin modelo de muerta se conserva el último, teñido de marrón
            UpdateTint(true);
            OnDied?.Invoke(this);
            OnStateChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// Velocidad de crecimiento = 1 + bonus(fertilizante) + bonus(gel), multiplicado por un factor de salud.
    /// Una planta enferma crece lento aunque tenga fertilizante.
    /// </summary>
    private float GetGrowthMultiplier()
    {
        float multiplier = 1f;
        if (_fertilizerTimeLeft > 0f) multiplier += fertilizerGrowthBonus;
        if (_gelTimeLeft > 0f) multiplier += gelGrowthBonus;

        // Salud 100% -> x1.0 ; salud 0% -> x0.3
        float healthFactor = Mathf.Lerp(0.3f, 1f, _health / 100f);
        return multiplier * healthFactor;
    }

    private void AddHealth(float amount) => _health = Mathf.Clamp(_health + amount, 0f, 100f);

    private void AddStress(float amount) => _stress = Mathf.Clamp(_stress + amount, 0f, 100f);

    /// <summary>
    /// El estrés sube solo con el tiempo, pero MÁS LENTO mientras hay gel (retiene agua)
    /// o fertilizante activos. Un estrés alto baja el valor de venta de la planta.
    /// </summary>
    private void TickStress(float dt)
    {
        float gain = baseStressGainPerSecond;
        if (_gelTimeLeft > 0f) gain *= (1f - gelStressReduction);
        if (_fertilizerTimeLeft > 0f) gain *= (1f - fertilizerStressReduction);
        AddStress(gain * dt);
    }

    /// <summary>Tras un cambio de estado: refresca el tinte por salud y avisa a la UI.</summary>
    private void NotifyChanged()
    {
        UpdateTint(true);
        OnStateChanged?.Invoke(this);
    }

    /// <summary>Emite partículas una vez por avance de fase.</summary>
    private System.Collections.IEnumerator PlayGrowthVfx()
    {
        var effect = Instantiate(growthVfx, transform.position, growthVfx.transform.rotation);
        effect.transform.localScale *= effectScale;
        var particles = effect.GetComponentsInChildren<ParticleSystem>();
        foreach (var system in particles)
        {
            var main = system.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            system.Play(false);
        }

        // Limita la vida del efecto incluso si se vende la planta durante la emisión.
        Destroy(effect, emissionSeconds + 3f);
        yield return new WaitForSeconds(emissionSeconds);
        foreach (var system in particles)
            if (system != null) system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    /// <summary>Recalcula fase, altura y apariencia según _growthTime.</summary>
    private void UpdatePhaseAndHeight()
    {
        // --- Fase: la última cuyo umbral ya fue superado ---
        int newIndex = 0;
        for (int i = phases.Length - 1; i > 0; i--)
        {
            if (_growthTime >= phases[i].startsAtGrowthTime)
            {
                newIndex = i;
                break;
            }
        }

        // --- Altura: interpolación suave entre la fase actual y la siguiente ---
        PlantPhaseConfig current = phases[newIndex];
        if (newIndex < phases.Length - 1)
        {
            PlantPhaseConfig next = phases[newIndex + 1];
            float span = Mathf.Max(0.0001f, next.startsAtGrowthTime - current.startsAtGrowthTime);
            float t = Mathf.Clamp01((_growthTime - current.startsAtGrowthTime) / span);
            _heightCm = Mathf.Lerp(current.heightCm, next.heightCm, t);
        }
        else
        {
            _heightCm = current.heightCm; // fase final: altura máxima
        }

        ApplyVisualScale();

        // --- Cambio de fase: solo entonces cambiamos de modelo y avisamos ---
        if (newIndex != _phaseIndex)
        {
            bool advanced = _phaseIndex >= 0 && newIndex > _phaseIndex;
            _phaseIndex = newIndex;
            ShowModel(current.model);
            if (animator != null) animator.SetInteger(PhaseHash, (int)current.phase);
            if (advanced && growthVfx != null) StartCoroutine(PlayGrowthVfx());
            OnPhaseChanged?.Invoke(this, current);
            OnStateChanged?.Invoke(this);
        }
    }

    /// <summary>Muestra UN modelo (de fase o de muerta) y oculta todos los demás.</summary>
    private void ShowModel(GameObject active)
    {
        // Si el modelo ya estaba activo, SetActive(true) no dispara OnEnable y su animación no se reiniciaría sola.
        bool wasActive = active != null && active.activeSelf;

        for (int i = 0; i < phases.Length; i++)
            if (phases[i].model != null) phases[i].model.SetActive(phases[i].model == active);

        if (deadModel != null) deadModel.SetActive(deadModel == active);

        // Si el modelo tiene una animación del FBX (ModelAnimation), arranca desde el principio.
        if (wasActive)
        {
            ModelAnimation animation = active.GetComponent<ModelAnimation>();
            if (animation != null) animation.Play();
        }
    }

    /// <summary>La escala sigue a la altura real, así que crece de forma continua.</summary>
    private void ApplyVisualScale()
    {
        if (!scaleWithHeight || visualRoot == null) return;

        float maxHeight = Mathf.Max(0.0001f, phases[phases.Length - 1].heightCm);
        float s = Mathf.Lerp(minVisualScale, maxVisualScale, _heightCm / maxHeight);
        Vector3 scale = Vector3.one * s;
        if (!visualRoot.localScale.Equals(scale)) visualRoot.localScale = scale; // escala uniforme en X, Y, Z
    }

    /// <summary>
    /// Tiñe los renderers según la salud usando MaterialPropertyBlock
    /// (no duplica materiales y mantiene el batching).
    /// </summary>
    private void UpdateTint(bool force)
    {
        if (tintRenderers == null || tintRenderers.Length == 0) return;
        if (!force && Mathf.Abs(_health - _lastTintedHealth) < 0.5f) return; // evita trabajo inútil
        _lastTintedHealth = _health;

        Color tint;
        if (_isDead) tint = deadColor;
        else if (_health >= 50f) tint = Color.Lerp(weakColor, healthyColor, (_health - 50f) / 50f);
        else tint = Color.Lerp(deadColor, weakColor, _health / 50f);

        RendererTint.Apply(tintRenderers, tint);
    }

    // =====================================================================================
    //  ATAJOS DE PRUEBA (clic derecho sobre el componente en el Inspector, en Play)
    // =====================================================================================
    [ContextMenu("Debug/Aplicar fertilizante")] private void DebugFert() => ApplyFertilizer();
    [ContextMenu("Debug/Aplicar gel")] private void DebugGel() => ApplyGel();
    [ContextMenu("Debug/Regar")] private void DebugWater() => Water();
}
