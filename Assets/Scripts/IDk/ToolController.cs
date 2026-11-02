using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>Herramientas disponibles para el jugador.</summary>
public enum ToolType
{
    None = 0,
    Fertilizer = 1, // abono
    Gel = 2,        // hidrogel
    Shovel = 3      // pala (retira plantas)
}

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

    [Header("Animación de uso")]
    [Tooltip("Grados que se inclina el modelo al usarlo (como derramando). 0 = no se inclina.")]
    public float useTiltAngle = 100f;
    [Min(0.05f)] public float tiltSeconds = 0.35f;

    [Header("Efecto sobre la planta (opcional)")]
    [Tooltip("Prefab de partículas que aparece sobre la planta al usar la herramienta (destellos, tierra...).")]
    public GameObject plantEffectPrefab;
    [Min(0.5f)] public float plantEffectLifetime = 3f;
}

/// <summary>
/// Maneja las herramientas que el jugador sostiene con el mouse:
///   - Abono y gel: solo se pueden usar sobre una planta VIVA (y si alcanza el dinero).
///   - Pala: retira cualquier planta (viva o muerta) y libera su espacio en el huerto.
///
/// Funcionamiento: el modelo de la herramienta sigue al mouse y se tiñe de VERDE (se puede usar aquí)
/// o ROJO (no se puede). Clic izquierdo = usar. Clic derecho o Escape = soltar la herramienta.
/// Al usarla, el modelo se inclina, suelta sus partículas y se destruye.
/// Usa el nuevo Input System.
/// </summary>
public class ToolController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;
    [Tooltip("Opcional pero recomendado: evita que sembrar y usar herramientas se mezclen.")]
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

    [Header("Colores de la previsualización")]
    [SerializeField] private Color validColor = new Color(0.45f, 1f, 0.45f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.35f, 0.35f);

    // ---------- Estado ----------
    private ToolType _currentTool = ToolType.None;
    private ToolConfig _config;
    private GameObject _item;                 // modelo que se está sosteniendo / usando
    private Renderer[] _itemRenderers;
    private MaterialPropertyBlock _block;
    private int _tintState = -1;              // -1 sin tinte, 0 inválido, 1 válido
    private bool _busy;                       // true mientras dura la animación de uso
    private int _lastUseFrame = -1;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    // ---------- API pública ----------
    public ToolType CurrentTool => _currentTool;
    /// <summary>¿El jugador tiene una herramienta en la mano?</summary>
    public bool IsHolding => _currentTool != ToolType.None;
    /// <summary>¿Se usó una herramienta en este frame? (evita que el mismo clic seleccione una planta).</summary>
    public bool UsedThisFrame => _lastUseFrame == Time.frameCount;

    /// <summary>Se dispara al cambiar de herramienta (None = no hay ninguna).</summary>
    public event Action<ToolType> OnToolChanged;

    private float GroundY => placementController != null ? placementController.GroundHeight : fallbackGroundHeight;

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
        _block = new MaterialPropertyBlock();
    }

    private void OnDisable()
    {
        CancelTool();
    }

    /// <summary>Si ya tienes esa herramienta la suelta; si no, la toma.</summary>
    public void ToggleTool(ToolType type)
    {
        if (_currentTool == type) CancelTool();
        else BeginTool(type);
    }

    /// <summary>Toma una herramienta (reemplaza la que tuviera y cancela cualquier siembra).</summary>
    public void BeginTool(ToolType type)
    {
        ToolConfig cfg = FindConfig(type);
        if (cfg == null || cfg.itemPrefab == null)
        {
            Debug.LogWarning($"[ToolController] La herramienta '{type}' no está configurada o no tiene modelo (Item Prefab).", this);
            return;
        }

        CancelTool();
        if (placementController != null) placementController.CancelPlacement(); // no se siembra y se usa herramienta a la vez

        _currentTool = type;
        _config = cfg;
        SpawnHeldItem();
        OnToolChanged?.Invoke(_currentTool);
    }

    /// <summary>Suelta la herramienta y destruye su modelo.</summary>
    public void CancelTool()
    {
        StopAllCoroutines();
        if (_item != null) Destroy(_item);
        _item = null;
        _itemRenderers = null;
        _busy = false;
        _tintState = -1;
        _config = null;

        bool had = _currentTool != ToolType.None;
        _currentTool = ToolType.None;
        if (had) OnToolChanged?.Invoke(ToolType.None);
    }

    // ---------- Bucle principal ----------

    private void Update()
    {
        if (_currentTool == ToolType.None) return;

        // Si el jugador empezó a sembrar, soltamos la herramienta.
        if (placementController != null && placementController.IsPlacing) { CancelTool(); return; }

        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        if (mouse == null || _item == null) return;

        // Soltar la herramienta con clic derecho o Escape.
        bool cancel = mouse.rightButton.wasPressedThisFrame ||
                      (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
        if (cancel) { CancelTool(); return; }

        if (_busy) return; // mientras se reproduce la animación de uso no se hace nada más

        // 1) ¿A qué apunta el mouse?
        Ray ray = worldCamera.ScreenPointToRay(mouse.position.ReadValue());
        Plant target = null;
        Vector3 position = _item.transform.position;
        bool hasPosition = false;

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance, plantMask, QueryTriggerInteraction.Ignore))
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
        if (!hasPosition && TryGetGroundPoint(ray, out Vector3 groundPoint))
        {
            position = groundPoint + Vector3.up * _config.hoverHeight;
            hasPosition = true;
        }
        if (hasPosition) _item.transform.position = position;

        // 2) ¿Se puede usar aquí?
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool valid = !overUI && CanUseOn(target);
        SetTint(valid);

        // 3) Clic izquierdo: usar (o explicar por qué no se puede).
        if (mouse.leftButton.wasPressedThisFrame && !overUI)
        {
            if (valid) UseTool(target, position);
            else NotifyInvalid(target);
        }
    }

    // ---------- Reglas de uso ----------

    /// <summary>Abono y gel: solo plantas vivas y con dinero suficiente. Pala: cualquier planta.</summary>
    private bool CanUseOn(Plant target)
    {
        if (target == null) return false;
        if (_currentTool == ToolType.Shovel) return true;
        if (target.IsDead) return false; // <-- solo plantas vivas

        GameEconomy eco = GameEconomy.Instance;
        return eco == null || eco.CanAfford(PriceOf(_currentTool));
    }

    private int PriceOf(ToolType type)
    {
        GameEconomy eco = GameEconomy.Instance;
        if (eco == null) return 0;
        switch (type)
        {
            case ToolType.Fertilizer: return eco.FertilizerPrice;
            case ToolType.Gel: return eco.GelPrice;
            default: return 0;
        }
    }

    /// <summary>Avisa al jugador por qué no se pudo usar la herramienta.</summary>
    private void NotifyInvalid(Plant target)
    {
        if (target == null) return; // clic en el suelo: no hace falta decir nada
        GameEconomy eco = GameEconomy.Instance;

        if (target.IsDead && _currentTool != ToolType.Shovel)
        {
            if (eco != null) eco.ShowMessage("Esto solo se puede usar en plantas vivas.");
            return;
        }

        // Si es por dinero, TrySpend lanza el mensaje de "no tienes suficiente dinero".
        if (eco != null && !eco.CanAfford(PriceOf(_currentTool)))
            eco.TrySpend(PriceOf(_currentTool), _currentTool == ToolType.Fertilizer ? "el abono" : "el gel");
    }

    /// <summary>Cobra, aplica el efecto y arranca la animación.</summary>
    private void UseTool(Plant target, Vector3 position)
    {
        _lastUseFrame = Time.frameCount;
        GameEconomy eco = GameEconomy.Instance;
        bool ok = false;

        switch (_currentTool)
        {
            case ToolType.Fertilizer:
                ok = eco != null ? eco.BuyFertilizer(target) : target.ApplyFertilizer();
                break;
            case ToolType.Gel:
                ok = eco != null ? eco.BuyGel(target) : target.ApplyGel();
                break;
            case ToolType.Shovel:
                ok = true; // la planta se retira en el momento del "contacto" de la animación
                break;
        }

        if (!ok) return;
        StartCoroutine(UseRoutine(_config, _item, target, position));
    }

    // ---------- Animación de uso ----------

    /// <summary>
    /// Secuencia: inclinar el modelo -> (contacto) partículas + efecto sobre la planta (+ retirar si es pala)
    /// -> esperar que terminen las partículas -> destruir el modelo -> volver a sostener otro (si procede).
    /// </summary>
    private IEnumerator UseRoutine(ToolConfig cfg, GameObject item, Plant target, Vector3 position)
    {
        _busy = true;
        ClearTint(item); // quitamos el verde/rojo de la previsualización

        Vector3 plantPos = target != null ? target.transform.position : position;
        Transform t = item.transform;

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
        ToolItemModel model = item.GetComponent<ToolItemModel>();
        if (model != null) model.PlayEffect();

        if (cfg.plantEffectPrefab != null)
        {
            GameObject fx = Instantiate(cfg.plantEffectPrefab, plantPos, Quaternion.identity);
            Destroy(fx, cfg.plantEffectLifetime);
        }

        // La pala retira la planta en este momento.
        if (cfg.type == ToolType.Shovel && target != null)
            Destroy(target.gameObject);

        // 3) Esperar a que terminen las partículas
        yield return new WaitForSeconds(model != null ? model.EffectDuration : 0.3f);

        // 4) Limpiar y, si procede, sostener otra herramienta del mismo tipo
        Destroy(item);
        if (_item == item) { _item = null; _itemRenderers = null; }
        _busy = false;
        _tintState = -1;

        if (keepToolActive && _currentTool == cfg.type)
        {
            SpawnHeldItem();
        }
        else
        {
            _currentTool = ToolType.None;
            _config = null;
            OnToolChanged?.Invoke(ToolType.None);
        }
    }

    // ---------- Utilidades ----------

    private ToolConfig FindConfig(ToolType type)
    {
        if (tools == null) return null;
        foreach (ToolConfig c in tools)
            if (c != null && c.type == type) return c;
        return null;
    }

    /// <summary>Crea el modelo que el jugador sostiene.</summary>
    private void SpawnHeldItem()
    {
        _item = Instantiate(_config.itemPrefab, Vector3.zero, Quaternion.Euler(_config.heldEulerAngles));

        // Sin colliders: el modelo no debe estorbar a los raycasts.
        foreach (Collider c in _item.GetComponentsInChildren<Collider>()) c.enabled = false;

        // Renderers a teñir (se excluyen los de partículas, para no alterar sus colores).
        var list = new List<Renderer>();
        foreach (Renderer r in _item.GetComponentsInChildren<Renderer>())
            if (!(r is ParticleSystemRenderer)) list.Add(r);
        _itemRenderers = list.ToArray();

        _tintState = -1;

        // Posición inicial: bajo el mouse, para que no aparezca "de la nada" en el origen.
        if (Mouse.current != null)
        {
            Ray ray = worldCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (TryGetGroundPoint(ray, out Vector3 p)) _item.transform.position = p + Vector3.up * _config.hoverHeight;
        }
    }

    /// <summary>Proyecta el rayo sobre un plano horizontal a la altura del suelo.</summary>
    private bool TryGetGroundPoint(Ray ray, out Vector3 point)
    {
        Plane ground = new Plane(Vector3.up, new Vector3(0f, GroundY, 0f));
        if (ground.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    /// <summary>Tiñe el modelo de verde (válido) o rojo (inválido). Solo cambia si hace falta.</summary>
    private void SetTint(bool valid)
    {
        int state = valid ? 1 : 0;
        if (state == _tintState || _itemRenderers == null) return;
        _tintState = state;

        Color tint = valid ? validColor : invalidColor;
        foreach (Renderer r in _itemRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, tint);
            _block.SetColor(ColorId, tint);
            r.SetPropertyBlock(_block);
        }
    }

    private void ClearTint(GameObject item)
    {
        if (_itemRenderers == null) return;
        foreach (Renderer r in _itemRenderers)
            if (r != null) r.SetPropertyBlock(null);
    }
}
