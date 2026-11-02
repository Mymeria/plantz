using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Controla el proceso de sembrar:
///  1) BeginPlacement(prefab): crea la plántula "fantasma" que sigue al mouse (crecimiento en pausa).
///  2) Se tiñe de VERDE si el punto es válido (dentro del huerto y con espacio) o ROJO si no.
///  3) Clic izquierdo en un punto válido -> la planta queda sembrada y EMPIEZA a crecer.
///  4) Clic derecho o Escape -> cancela y se destruye la plántula.
///
/// Usa el nuevo Input System leyendo teclado y mouse directamente.
/// </summary>
public class PlantPlacementController : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;
    [Tooltip("Huertos donde se puede sembrar. Si lo dejas vacío, se buscan todos los GardenZone de la escena.")]
    [SerializeField] private GardenZone[] gardens;
    [Tooltip("Opcional: objeto padre donde quedarán organizadas las plantas sembradas en la jerarquía.")]
    [SerializeField] private Transform plantsParent;

    [Header("Suelo")]
    [Tooltip("Altura Y del suelo donde se siembra. El mouse se proyecta sobre un plano a esta altura.")]
    [SerializeField] private float groundHeight = 0f;

    [Header("Crecimiento")]
    [Tooltip("Velocidad de simulación de las plantas sembradas (1 = normal).")]
    [SerializeField, Min(0f)] private float growthSpeed = 1f;

    [Header("Opciones")]
    [Tooltip("Si está activo, tras sembrar aparece otra plántula del mismo tipo para sembrar varias seguidas.")]
    [SerializeField] private bool continuousPlacement = false;

    [Header("Colores de la previsualización")]
    [SerializeField] private Color validColor = new Color(0.45f, 1f, 0.45f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.35f, 0.35f);

    // ---------- Estado ----------
    private Plant _held;                    // plántula que el jugador sostiene
    private GameObject _currentPrefab;      // prefab de la plántula sostenida (para siembra continua)
    private Collider[] _heldColliders;
    private Renderer[] _heldRenderers;
    private MaterialPropertyBlock _block;
    private int _tintState = -1;            // -1 sin tinte, 0 inválido, 1 válido
    private int _lastPlacedFrame = -1;
    private int _currentCost;               // precio de la plántula que se sostiene (se cobra al sembrar)
    private readonly List<Plant> _plantedPlants = new List<Plant>();

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP / HDRP
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    // ---------- API pública ----------

    /// <summary>¿El jugador está sosteniendo una plántula ahora mismo?</summary>
    public bool IsPlacing => _held != null;

    /// <summary>Altura Y del suelo (la usan otros sistemas, como las herramientas, para apuntar al suelo).</summary>
    public float GroundHeight => groundHeight;

    /// <summary>¿Se sembró una planta en este mismo frame? (evita que el clic también la seleccione).</summary>
    public bool PlacedThisFrame => _lastPlacedFrame == Time.frameCount;

    /// <summary>Se dispara cuando una planta queda sembrada (útil para sonidos, puntaje, etc.).</summary>
    public event Action<Plant> OnPlanted;

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;
        _block = new MaterialPropertyBlock();

        // Si no se asignaron huertos a mano, los buscamos en la escena.
        if (gardens == null || gardens.Length == 0)
            gardens = FindObjectsByType<GardenZone>(FindObjectsSortMode.None);
    }

    private void OnDisable()
    {
        if (_held != null) CancelPlacement();
    }

    /// <summary>
    /// Empieza a sostener una plántula del prefab indicado (lo llama el botón de spawn).
    /// Si ya había una en la mano, se reemplaza.
    /// </summary>
    public void BeginPlacement(GameObject plantPrefab, int cost = 0)
    {
        if (plantPrefab == null)
        {
            Debug.LogWarning("[PlantPlacementController] El prefab es nulo.", this);
            return;
        }
        if (plantPrefab.GetComponent<Plant>() == null)
        {
            Debug.LogWarning($"[PlantPlacementController] '{plantPrefab.name}' no tiene el componente Plant.", this);
            return;
        }

        // Si hay economía, comprobamos que alcance ANTES de dar la plántula (el cobro real es al sembrar).
        GameEconomy economy = GameEconomy.Instance;
        if (economy != null && cost > 0 && !economy.CanAfford(cost))
        {
            economy.TrySpend(cost, "esta plántula"); // no alcanza: solo dispara el mensaje de aviso
            return;
        }

        if (_held != null) CancelPlacement(); // reemplazamos la que sostenía

        _currentPrefab = plantPrefab;
        _currentCost = cost;

        // Creamos la plántula fantasma.
        GameObject instance = Instantiate(plantPrefab, GetStartPosition(), plantPrefab.transform.rotation);
        _held = instance.GetComponent<Plant>();

        // Mientras se sostiene NO crece: velocidad 0.
        _held.SetTimeScale(0f);

        // Sin colliders: así no estorba a los raycasts (ni se puede "seleccionar" a sí misma).
        _heldColliders = instance.GetComponentsInChildren<Collider>();
        foreach (Collider c in _heldColliders) c.enabled = false;

        _heldRenderers = instance.GetComponentsInChildren<Renderer>();
        _tintState = -1;

        SetGardensHighlight(true);
    }

    /// <summary>Cancela la siembra y destruye la plántula sostenida.</summary>
    public void CancelPlacement()
    {
        if (_held != null) Destroy(_held.gameObject);
        ClearHeld();
    }

    /// <summary>Cambia la velocidad de crecimiento de TODAS las plantas sembradas (y de las futuras).</summary>
    public void SetGrowthSpeed(float speed)
    {
        growthSpeed = Mathf.Max(0f, speed);
        _plantedPlants.RemoveAll(p => p == null);
        foreach (Plant p in _plantedPlants) p.SetTimeScale(growthSpeed);
    }

    // ---------- Bucle principal ----------

    private void Update()
    {
        if (_held == null) return;

        Mouse mouse = Mouse.current;
        Keyboard keyboard = Keyboard.current;
        if (mouse == null) return;

        // Cancelar con clic derecho o Escape.
        bool cancel = mouse.rightButton.wasPressedThisFrame ||
                      (keyboard != null && keyboard.escapeKey.wasPressedThisFrame);
        if (cancel) { CancelPlacement(); return; }

        // 1) ¿Dónde apunta el mouse en el suelo?
        bool hasPoint = TryGetGroundPoint(mouse.position.ReadValue(), out Vector3 point);

        // 2) ¿Es un punto válido para sembrar?
        GardenZone zone = null;
        Vector3 target = point;
        bool valid = false;

        if (hasPoint)
        {
            zone = FindZoneAt(point);
            if (zone != null)
            {
                target = zone.Snap(point);                              // ajustamos a la cuadrícula
                valid = zone.Contains(target) && zone.HasRoomFor(target); // y validamos ya ajustada
            }
            _held.transform.position = target; // la plántula sigue al mouse
        }

        // Si el mouse está sobre la UI no se puede sembrar.
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        valid &= !overUI;

        SetPreviewTint(valid);

        // 3) Clic izquierdo en punto válido -> sembrar.
        if (valid && mouse.leftButton.wasPressedThisFrame)
            PlaceHeldPlant(zone, target);
    }

    // ---------- Lógica interna ----------

    /// <summary>Convierte la plántula sostenida en una planta sembrada que empieza a crecer.</summary>
    private void PlaceHeldPlant(GardenZone zone, Vector3 position)
    {
        // COBRO: se paga al sembrar. Si no alcanza, la plántula sigue en la mano y se avisa al jugador.
        int costToRepeat = _currentCost;
        GameEconomy economy = GameEconomy.Instance;
        if (economy != null && costToRepeat > 0 && !economy.TrySpend(costToRepeat, "esta plántula"))
            return;

        Plant planted = _held;
        GameObject prefabToRepeat = _currentPrefab;

        // Quitamos el tinte de previsualización y reactivamos los colliders (ya se puede seleccionar).
        foreach (Renderer r in _heldRenderers) if (r != null) r.SetPropertyBlock(null);
        foreach (Collider c in _heldColliders) if (c != null) c.enabled = true;

        planted.transform.position = position;
        // Solo se puede usar como padre un objeto que esté en la ESCENA (no un prefab del Project).
        if (plantsParent != null)
        {
            if (plantsParent.gameObject.scene.IsValid())
                planted.transform.SetParent(plantsParent, true);
            else
                Debug.LogWarning("[PlantPlacementController] 'Plants Parent' es un prefab del Project. " +
                                 "Asigna un objeto de la jerarquía de la escena o déjalo vacío.", this);
        }

        zone.Register(planted);

        // Reiniciamos para que sea un retoño con "tiempo de vida" = 0 desde ESTE momento,
        // y le damos velocidad de crecimiento: aquí empieza el proceso.
        planted.ResetPlant();
        planted.SetTimeScale(growthSpeed);
        _plantedPlants.Add(planted);

        _lastPlacedFrame = Time.frameCount;
        ClearHeld();
        OnPlanted?.Invoke(planted);

        // Siembra continua: aparece otra plántula del mismo tipo.
        if (continuousPlacement) BeginPlacement(prefabToRepeat, costToRepeat);
    }

    /// <summary>Limpia el estado de "plántula en mano" y apaga el resaltado de los huertos.</summary>
    private void ClearHeld()
    {
        _held = null;
        _heldColliders = null;
        _heldRenderers = null;
        _currentCost = 0;
        _tintState = -1;
        SetGardensHighlight(false);
    }

    /// <summary>Proyecta el mouse sobre un plano horizontal a la altura del suelo.</summary>
    private bool TryGetGroundPoint(Vector2 screenPosition, out Vector3 point)
    {
        Ray ray = worldCamera.ScreenPointToRay(screenPosition);
        Plane ground = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));

        if (ground.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    /// <summary>Devuelve el huerto que contiene el punto, o null si está fuera de todos.</summary>
    private GardenZone FindZoneAt(Vector3 point)
    {
        foreach (GardenZone z in gardens)
            if (z != null && z.Contains(point)) return z;
        return null;
    }

    /// <summary>Posición inicial del fantasma: centro de la pantalla proyectado en el suelo.</summary>
    private Vector3 GetStartPosition()
    {
        Vector2 screen = Mouse.current != null
            ? Mouse.current.position.ReadValue()
            : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        return TryGetGroundPoint(screen, out Vector3 p) ? p : new Vector3(0f, groundHeight, 0f);
    }

    /// <summary>Tiñe la previsualización de verde (válido) o rojo (inválido). Solo cambia si hace falta.</summary>
    private void SetPreviewTint(bool valid)
    {
        int state = valid ? 1 : 0;
        if (state == _tintState) return;
        _tintState = state;

        Color tint = valid ? validColor : invalidColor;
        foreach (Renderer r in _heldRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, tint);
            _block.SetColor(ColorId, tint);
            r.SetPropertyBlock(_block);
        }
    }

    private void SetGardensHighlight(bool visible)
    {
        if (gardens == null) return;
        foreach (GardenZone z in gardens) if (z != null) z.SetHighlight(visible);
    }
}
