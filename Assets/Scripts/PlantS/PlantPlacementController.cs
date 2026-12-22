using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controla el proceso de sembrar:
///  1) BeginPlacement(prefab, precio): aparece la plántula "fantasma" que sigue al mouse (sin crecer).
///  2) Se tiñe de VERDE si el punto es válido (dentro del huerto y con espacio) o ROJO si no.
///  3) Clic izquierdo en un punto válido -> se COBRA, queda sembrada y EMPIEZA a crecer.
///  4) Clic derecho o Escape -> cancela (no se cobra nada).
/// </summary>
public class PlantPlacementController : MonoBehaviour, IHandHolder
{
    [Header("Referencias")]
    [SerializeField] private Camera worldCamera;
    [Tooltip("Huertos donde se puede sembrar. Si lo dejas vacío, se buscan todos los GardenZone de la escena.")]
    [SerializeField] private GardenZone[] gardens;
    [Tooltip("Opcional: objeto de la ESCENA (no un prefab) donde quedarán ordenadas las plantas sembradas.")]
    [SerializeField] private Transform plantsParent;

    [Header("Suelo")]
    [Tooltip("Altura Y del suelo donde se siembra. También la usan las herramientas.")]
    [SerializeField] private float groundHeight = 0f;

    [Header("Crecimiento")]
    [Tooltip("Velocidad de simulación de las plantas sembradas (1 = normal).")]
    [SerializeField, Min(0f)] private float growthSpeed = 1f;

    [Header("Opciones")]
    [Tooltip("Tras sembrar, aparece otra plántula del mismo tipo para sembrar varias seguidas.")]
    [SerializeField] private bool continuousPlacement = false;

    [Header("Colores de la previsualización")]
    [SerializeField] private Color validColor = new Color(0.45f, 1f, 0.45f);
    [SerializeField] private Color invalidColor = new Color(1f, 0.35f, 0.35f);

    // ---------- Estado ----------
    private HeldItem _held;                 // lo que el jugador sostiene
    private Plant _heldPlant;               // el componente Plant de lo sostenido
    private GameObject _currentPrefab;      // para la siembra continua
    private int _currentCost;               // precio de la plántula sostenida (se cobra al sembrar)
    private readonly List<Plant> _plantedPlants = new List<Plant>();

    /// <summary>Altura Y del suelo.</summary>
    public bool IsHoldingPlant => _held != null;
    public float GroundHeight => groundHeight;

    /// <summary>Se dispara cuando una planta queda sembrada (sonidos, puntaje...).</summary>
    public event Action<Plant> OnPlanted;

    private void Awake()
    {
        if (worldCamera == null) worldCamera = Camera.main;

        if (gardens == null || gardens.Length == 0)
            gardens = FindObjectsByType<GardenZone>();
    }

    private void OnDisable()
    {
        CancelPlacement();
    }

    // ---------- API pública ----------

    /// <summary>
    /// Empieza a sostener una plántula (lo llama el botón de spawn). Si no alcanza el dinero, avisa y no hace nada.
    /// El cobro real se hace al sembrar, así cancelar no cuesta nada.
    /// </summary>
    public void BeginPlacement(GameObject plantPrefab, int cost = 0)
    {
        if (plantPrefab == null || plantPrefab.GetComponent<Plant>() == null)
        {
            Debug.LogWarning("[PlantPlacementController] El prefab es nulo o no tiene el componente Plant.", this);
            return;
        }

        if (!GameEconomy.CanAffordOrWarn(cost, "esta plántula")) return;

        DiscardHeld();               // si ya sostenía otra, se reemplaza
        PlayerHand.Take(this);       // y se suelta cualquier herramienta que hubiera en la mano

        _currentPrefab = plantPrefab;
        _currentCost = cost;

        _held = new HeldItem(plantPrefab, GetStartPosition(), plantPrefab.transform.rotation, validColor, invalidColor);
        _heldPlant = _held.Instance.GetComponent<Plant>();
        _heldPlant.SetTimeScale(0f); // mientras se sostiene NO crece

        SetGardensHighlight(true);
    }

    /// <summary>Cancela la siembra y destruye la plántula sostenida.</summary>
    public void CancelPlacement()
    {
        DiscardHeld();
        PlayerHand.Drop(this);
    }

    /// <summary>IHandHolder: otro sistema tomó la mano.</summary>
    public void ReleaseHand() => CancelPlacement();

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

        if (GameInput.CancelPressed) { CancelPlacement(); return; }

        // 1) ¿Dónde apunta el mouse en el suelo y es un punto válido?
        GardenZone zone = null;
        Vector3 target = Vector3.zero;
        bool valid = false;

        if (GameInput.TryGetGroundPoint(worldCamera, groundHeight, out Vector3 point))
        {
            zone = FindZoneAt(point);
            target = point;
            if (zone != null)
            {
                target = zone.Snap(point);                                // ajustamos a la cuadrícula
                valid = zone.Contains(target) && zone.HasRoomFor(target); // y validamos ya ajustada
            }
            _held.Instance.transform.position = target; // la plántula sigue al mouse
        }

        valid &= !GameInput.IsPointerOverUI; // no se siembra a través de la UI
        _held.SetValid(valid);

        // 2) Clic izquierdo en punto válido -> sembrar.
        if (valid && GameInput.ClickPressed) PlaceHeldPlant(zone, target);
    }

    // ---------- Lógica interna ----------

    /// <summary>Convierte la plántula sostenida en una planta sembrada que empieza a crecer.</summary>
    private void PlaceHeldPlant(GardenZone zone, Vector3 position)
    {
        // COBRO: si no alcanza, la plántula sigue en la mano y se avisa al jugador.
        if (!GameEconomy.Pay(_currentCost, "esta plántula")) return;

        Plant planted = _heldPlant;
        GameObject prefab = _currentPrefab;
        int cost = _currentCost;

        _held.Release(); // quita el tinte y reactiva los colliders: ya se puede seleccionar
        planted.transform.position = position;

        // Solo se puede usar como padre un objeto de la ESCENA (no un prefab del Project).
        if (plantsParent != null)
        {
            if (plantsParent.gameObject.scene.IsValid()) planted.transform.SetParent(plantsParent, true);
            else Debug.LogWarning("[PlantPlacementController] 'Plants Parent' es un prefab del Project. " +
                                  "Asigna un objeto de la jerarquía o déjalo vacío.", this);
        }

        zone.Register(planted);

        // Se reinicia para que sea un retoño con "tiempo de vida" = 0 desde ESTE momento, y empieza a crecer.
        planted.ResetPlant();
        planted.SetTimeScale(growthSpeed);
        _plantedPlants.Add(planted);

        PlayerHand.MarkAction();
        ClearHeld();
        PlayerHand.Drop(this);
        OnPlanted?.Invoke(planted);

        if (continuousPlacement && !GardenTutorial.Running) BeginPlacement(prefab, cost); // otra plántula del mismo tipo
    }

    /// <summary>Destruye lo sostenido (si hay algo) y limpia el estado.</summary>
    private void DiscardHeld()
    {
        if (_held != null) _held.Destroy();
        ClearHeld();
    }

    private void ClearHeld()
    {
        _held = null;
        _heldPlant = null;
        _currentCost = 0;
        SetGardensHighlight(false);
    }

    /// <summary>Devuelve el huerto que contiene el punto, o null si está fuera de todos.</summary>
    private GardenZone FindZoneAt(Vector3 point)
    {
        foreach (GardenZone z in gardens)
            if (z != null && z.Contains(point)) return z;
        return null;
    }

    /// <summary>Posición inicial de la plántula: bajo el mouse, sobre el suelo.</summary>
    private Vector3 GetStartPosition()
    {
        return GameInput.TryGetGroundPoint(worldCamera, groundHeight, out Vector3 p)
            ? p
            : new Vector3(0f, groundHeight, 0f);
    }

    private void SetGardensHighlight(bool visible)
    {
        if (gardens == null) return;
        foreach (GardenZone z in gardens) if (z != null) z.SetHighlight(visible);
    }
}
