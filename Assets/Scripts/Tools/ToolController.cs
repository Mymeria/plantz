using System;
using System.Collections;
using UnityEngine;

/// <summary>Configuración de UNA herramienta. Se edita en el Inspector del ToolController.</summary>
[Serializable]
public class ToolConfig
{
    public ToolType type = ToolType.Fertilizer;

    [Tooltip("Modelo 3D que sostiene el jugador. Añádele el componente ToolItemModel para las partículas.")]
    public GameObject itemPrefab;

    [Tooltip("Rotación del modelo mientras se sostiene (ajusta hasta que se vea bien desde tu cámara).")]
    public Vector3 heldEulerAngles = Vector3.zero;

    [Tooltip("Altura del modelo sobre la planta (o sobre el suelo si no apunta a ninguna).")]
    [Min(0f)] public float hoverHeight = 1f;

    [Min(0.01f)] public float heldScale = 1f;
    [Tooltip("Desplazamiento visual hacia la derecha de la cámara, sin mover el objetivo.")]
    public float rightOffset;

    [Header("Animación de uso")]
    [Tooltip("Grados que se inclina el modelo al usarlo (como derramando). 0 = no se inclina.")]
    public float useTiltAngle = 100f;
    [Min(0.05f)] public float tiltSeconds = 0.35f;

    [Header("Efecto sobre la planta (opcional)")]
    [Tooltip("Prefab de partículas que aparece sobre la planta al usar la herramienta (destellos, gotas, tierra...).")]
    public GameObject plantEffectPrefab;
    [Min(0.5f)] public float plantEffectLifetime = 3f;

    [Header("Sonidos")]
    [Tooltip("Suena al TOMAR la herramienta (una sola vez; no se repite cuando aparece otra igual tras usarla).")]
    public SoundCue pickSound;
    [Tooltip("Suena en el momento del CONTACTO al usarla, junto con las partículas y la animación.")]
    public SoundCue useSound;
}

/// <summary>
/// Maneja las herramientas que el jugador sostiene con el mouse:
///   - Abono y agua: solo sobre una planta VIVA. El gel, además, exige que la planta tenga FERTILIZANTE ACTIVO.
///     Todos cuestan dinero.
///   - Pala: retira cualquier planta (viva o muerta) y libera su espacio en el huerto.
///
/// El modelo de la herramienta sigue al mouse y se tiñe de VERDE (se puede usar aquí) o ROJO (no).
/// Clic izquierdo = usar. Clic derecho o Escape = soltar. Al usarla, el modelo se inclina,
/// suelta sus partículas y se destruye.
/// </summary>
public class ToolController : MonoBehaviour, IHandHolder
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;
    [Tooltip("Solo se usa para leer la altura del suelo (Ground Height). Opcional.")]
    [SerializeField] private PlantPlacementController placementController;

    [Header("Raycast")]
    [SerializeField, Min(1f)] private float maxDistance = 200f;
    [Tooltip("Capa(s) de las plantas. Se recomienda marcar solo la capa 'plantas'.")]
    [SerializeField] private LayerMask plantMask = ~0;
    [Tooltip("Altura del suelo, usada solo si no hay PlantPlacementController asignado.")]
    [SerializeField] private float fallbackGroundHeight = 0f;

    [Header("Herramientas")]
    [SerializeField] private ToolConfig[] tools;

    [Header("Opciones")]
    [Tooltip("Tras usar una herramienta, el jugador sigue sosteniendo otra igual para usarla de nuevo.")]
    [SerializeField] private bool keepToolActive = true;

    [Header("Sonido de acción no válida")]
    [Tooltip("Suena cuando el jugador intenta usar un insumo donde no se puede (planta muerta, gel sin fertilizante, sin dinero).")]
    [SerializeField] private SoundCue invalidSound;

    [Header("Colores de la previsualización")]
    [SerializeField] private Color validColor = new Color(0.45f, 1f, 0.45f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.35f, 0.35f);

    // ---------- Estado ----------
    private ToolType _currentTool = ToolType.None;
    private ToolConfig _config;
    private HeldItem _held;   // modelo que se sostiene / se está usando
    private bool _busy;       // true mientras dura la animación de uso

    /// <summary>Herramienta actual (None = ninguna).</summary>
    public ToolType CurrentTool => _currentTool;

    /// <summary>Se dispara al cambiar de herramienta (None = no hay ninguna).</summary>
    public event Action<ToolType> OnToolChanged;
    public event Action<ToolType, Plant> ToolApplied;

    private float GroundY => placementController != null ? placementController.GroundHeight : fallbackGroundHeight;

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
    }

    private void OnDisable()
    {
        CancelTool();
    }

    // ---------- API pública ----------

    /// <summary>Si ya tienes esa herramienta la suelta; si no, la toma.</summary>
    public void ToggleTool(ToolType type)
    {
        if (_currentTool == type) CancelTool();
        else BeginTool(type);
    }

    /// <summary>Toma una herramienta (suelta lo que hubiera en la mano). Si no alcanza el dinero, avisa.</summary>
    public void BeginTool(ToolType type)
    {
        ToolConfig cfg = FindConfig(type);
        if (cfg == null || cfg.itemPrefab == null)
        {
            Debug.LogWarning($"[ToolController] La herramienta '{type}' no está configurada o no tiene modelo (Item Prefab).", this);
            return;
        }

        // El cobro real es al usarla, pero avisamos desde ya si no hay dinero.
        if (!GameEconomy.CanAffordOrWarn(GameEconomy.PriceOf(type), GameEconomy.ConceptOf(type))) return;

        ClearState();            // descarta la herramienta anterior (sin avisar: avisamos una sola vez abajo)
        PlayerHand.Take(this);   // y suelta una plántula si la había

        _currentTool = type;
        _config = cfg;
        SpawnHeldItem();
        OnToolChanged?.Invoke(_currentTool);
        cfg.pickSound?.Play(); // sonido de tomar la herramienta
    }

    /// <summary>Suelta la herramienta y destruye su modelo.</summary>
    public void CancelTool()
    {
        bool had = ClearState();
        PlayerHand.Drop(this);
        if (had) OnToolChanged?.Invoke(ToolType.None);
    }

    /// <summary>IHandHolder: otro sistema tomó la mano.</summary>
    public void ReleaseHand() => CancelTool();

    // ---------- Bucle principal ----------

    private void Update()
    {
        if (_currentTool == ToolType.None || _held == null || _held.Instance == null) return;

        if (GameInput.CancelPressed) { CancelTool(); return; }
        if (_busy) return; // mientras se reproduce la animación de uso no se hace nada más

        // 1) ¿A qué apunta el mouse?
        Plant target = null;
        Vector3 position = _held.Instance.transform.position;
        bool hasPosition = false;

        if (Physics.Raycast(GameInput.PointerRay(worldCamera), out RaycastHit hit, maxDistance, plantMask,
                QueryTriggerInteraction.Ignore))
        {
            target = hit.collider.GetComponentInParent<Plant>();
            if (target != null)
            {
                // El modelo flota justo encima de la planta (sobre su collider).
                Vector3 p = target.transform.position;
                position = new Vector3(p.x, hit.collider.bounds.max.y + _config.hoverHeight, p.z);
                hasPosition = true;
            }
        }

        // Si no apunta a una planta, el modelo sigue al mouse sobre el suelo.
        if (!hasPosition && GameInput.TryGetGroundPoint(worldCamera, GroundY, out Vector3 ground))
        {
            position = ground + Vector3.up * _config.hoverHeight;
            hasPosition = true;
        }
        if (hasPosition) _held.Instance.transform.position = position + worldCamera.transform.right * _config.rightOffset;

        // 2) ¿Se puede usar aquí?
        bool overUI = GameInput.IsPointerOverUI;
        bool valid = !overUI && CanUseOn(target);
        _held.SetValid(valid);

        // 3) Clic izquierdo: usar (o explicar por qué no se puede).
        if (GameInput.ClickPressed && !overUI)
        {
            if (valid) UseTool(target, position);
            else NotifyInvalid(target);
        }
    }

    // ---------- Reglas de uso ----------

    /// <summary>Abono, gel y agua: según Plant.CanApply (el gel exige fertilizante activo) y con dinero. Pala: cualquier planta.</summary>
    private bool CanUseOn(Plant target)
    {
        if (target == null || !GardenTutorial.AllowsPlant(target)) return false;
        if (_currentTool == ToolType.Shovel) return true;
        return target.CanApply(_currentTool, out _) && GameEconomy.CanPay(GameEconomy.PriceOf(_currentTool));
    }

    /// <summary>Avisa al jugador por qué no se pudo usar la herramienta.</summary>
    private void NotifyInvalid(Plant target)
    {
        if (target == null || _currentTool == ToolType.Shovel) return; // clic en el suelo: no hace falta decir nada

        invalidSound?.Play();

        // Primero la regla de la planta (viva / gel con fertilizante); si es válida, entonces el problema es el dinero.
        if (!target.CanApply(_currentTool, out string reason))
            GameEconomy.Announce(reason);
        else
            GameEconomy.CanAffordOrWarn(GameEconomy.PriceOf(_currentTool), GameEconomy.ConceptOf(_currentTool));
    }

    /// <summary>Cobra, aplica el efecto y arranca la animación.</summary>
    private void UseTool(Plant target, Vector3 position)
    {
        PlayerHand.MarkAction();

        // La pala no cuesta nada: la planta se retira en el "contacto" de la animación.
        bool ok = _currentTool == ToolType.Shovel || GameEconomy.Use(_currentTool, target);
        if (!ok) return;

        StartCoroutine(UseRoutine(_config, _held, target, position));
    }

    // ---------- Animación de uso ----------

    /// <summary>
    /// Inclinar el modelo -> (contacto) partículas + efecto sobre la planta (+ retirar si es pala)
    /// -> esperar que terminen las partículas -> destruir el modelo -> sostener otro igual (si procede).
    /// </summary>
    private IEnumerator UseRoutine(ToolConfig cfg, HeldItem item, Plant target, Vector3 position)
    {
        _busy = true;
        item.ClearTint(); // quitamos el verde/rojo de la previsualización

        Vector3 plantPos = target != null ? target.transform.position : position;
        Transform t = item.Instance.transform;

        // 1) Inclinación
        Quaternion start = t.rotation;
        Quaternion end = start * Quaternion.Euler(0f, 0f, cfg.useTiltAngle);
        for (float e = 0f; e < cfg.tiltSeconds; e += Time.deltaTime)
        {
            t.rotation = Quaternion.Slerp(start, end, e / cfg.tiltSeconds);
            yield return null;
        }
        t.rotation = end;

        // 2) Contacto: partículas del modelo y efecto sobre la planta
        ToolItemModel model = item.Instance.GetComponent<ToolItemModel>();
        if (model != null) model.PlayEffect();
        if (cfg.type == ToolType.Fertilizer && item.Instance.TryGetComponent(out FertilizerPour pour))
            pour.Play(plantPos);
        if (cfg.type == ToolType.Water && item.Instance.TryGetComponent(out WaterPour water))
            water.Play(plantPos);
        if (cfg.type == ToolType.Shovel && item.Instance.TryGetComponent(out ShovelImpact impact))
            impact.Play(plantPos);
        cfg.useSound?.Play(); // sonido de la herramienta, en el momento del contacto

        if (cfg.plantEffectPrefab != null)
            Destroy(Instantiate(cfg.plantEffectPrefab, plantPos, Quaternion.identity), cfg.plantEffectLifetime);

        if (cfg.type == ToolType.Shovel && target != null)
            Destroy(target.gameObject); // la pala retira la planta (el huerto libera su espacio solo)

        // 3) Esperar a que terminen las partículas
        yield return new WaitForSeconds(model != null ? model.EffectDuration : 0.3f);

        // 4) Limpiar y, si procede, sostener otra herramienta del mismo tipo
        item.Destroy();
        if (_held == item) _held = null;
        _busy = false;

        if (!GardenTutorial.Running && keepToolActive && _currentTool == cfg.type) SpawnHeldItem();
        else CancelTool();
        ToolApplied?.Invoke(cfg.type, target);
    }

    // ---------- Utilidades ----------

    private ToolConfig FindConfig(ToolType type)
    {
        if (tools == null) return null;
        foreach (ToolConfig c in tools)
            if (c != null && c.type == type) return c;
        return null;
    }

    /// <summary>Descarta la herramienta actual sin tocar la mano ni lanzar eventos. Devuelve true si había una.</summary>
    private bool ClearState()
    {
        StopAllCoroutines();
        if (_held != null) _held.Destroy();
        _held = null;
        _busy = false;
        _config = null;

        bool had = _currentTool != ToolType.None;
        _currentTool = ToolType.None;
        return had;
    }

    /// <summary>Crea el modelo que el jugador sostiene, ya bajo el mouse.</summary>
    private void SpawnHeldItem()
    {
        _held = new HeldItem(_config.itemPrefab, Vector3.zero, Quaternion.Euler(_config.heldEulerAngles),
            validColor, invalidColor);
        _held.Instance.transform.localScale *= _config.heldScale;

        if (GameInput.TryGetGroundPoint(worldCamera, GroundY, out Vector3 p))
            _held.Instance.transform.position = p + Vector3.up * _config.hoverHeight + worldCamera.transform.right * _config.rightOffset;
    }
}
