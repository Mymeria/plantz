using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Define una zona de huerto donde el jugador puede sembrar.
/// Se coloca en un objeto con un Collider (recomendado: BoxCollider plano con "Is Trigger" activado).
/// El tamaño del collider ES el tamaño del huerto.
///
/// Responsabilidades:
///  - Saber si un punto del mundo está dentro del huerto.
///  - Ajustar (snap) la posición a una cuadrícula para que las plantas queden ordenadas.
///  - Evitar plantas encimadas (distancia mínima) y limitar la cantidad máxima.
///  - Llevar el registro de las plantas sembradas en esta zona.
/// </summary>
[RequireComponent(typeof(Collider))]
public class GardenZone : MonoBehaviour
{
    [Header("Cuadrícula")]
    [Tooltip("Tamaño de celda en unidades del mundo. 0 = siembra libre, sin cuadrícula.")]
    [SerializeField, Min(0f)] private float gridSize = 1f;

    [Header("Restricciones")]
    [Tooltip("Distancia mínima entre dos plantas (en el plano XZ).")]
    [SerializeField, Min(0f)] private float minSpacing = 0.8f;
    [Tooltip("Máximo de plantas en este huerto. 0 = ilimitado.")]
    [SerializeField, Min(0)] private int maxPlants = 0;

    [Header("Feedback visual (opcional)")]
    [Tooltip("Objeto que se muestra SOLO mientras el jugador sostiene una plántula (ej. un plano de color).")]
    [SerializeField] private GameObject highlightVisual;

    private Collider _collider;
    private readonly List<Plant> _plants = new List<Plant>();

    /// <summary>Collider del huerto (se obtiene la primera vez que se necesita).</summary>
    private Collider Col
    {
        get
        {
            if (_collider == null) _collider = GetComponent<Collider>();
            return _collider;
        }
    }

    private void Awake()
    {
        SetHighlight(false); // el resaltado solo aparece al sostener una plántula
    }

    // ---------- Registro de huertos y plantas (lo usa la tienda para saber qué se puede vender) ----------

    /// <summary>Todos los huertos activos de la escena.</summary>
    public static readonly List<GardenZone> All = new List<GardenZone>();

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    /// <summary>Plantas sembradas en este huerto (se limpian las que ya fueron destruidas).</summary>
    public IReadOnlyList<Plant> Plants
    {
        get
        {
            _plants.RemoveAll(p => p == null);
            return _plants;
        }
    }

    // ---------- Consultas ----------

    /// <summary>
    /// ¿El punto está dentro del huerto? Se ignora la altura (Y) para no depender de qué
    /// tan grueso sea el collider; solo importa el área en el suelo.
    /// </summary>
    public bool Contains(Vector3 worldPoint)
    {
        Collider col = Col;
        // Proyectamos el punto a la altura central del collider y comprobamos si es el punto más cercano a sí mismo.
        Vector3 probe = new Vector3(worldPoint.x, col.bounds.center.y, worldPoint.z);
        return (col.ClosestPoint(probe) - probe).sqrMagnitude < 0.0001f;
    }

    /// <summary>Ajusta el punto a la cuadrícula del huerto (si gridSize > 0).</summary>
    public Vector3 Snap(Vector3 worldPoint)
    {
        if (gridSize <= 0f) return worldPoint;

        Vector3 origin = transform.position; // la cuadrícula se alinea con el centro del huerto
        worldPoint.x = origin.x + Mathf.Round((worldPoint.x - origin.x) / gridSize) * gridSize;
        worldPoint.z = origin.z + Mathf.Round((worldPoint.z - origin.z) / gridSize) * gridSize;
        return worldPoint;
    }

    /// <summary>¿Hay espacio para sembrar en este punto (límite de plantas y distancia mínima)?</summary>
    public bool HasRoomFor(Vector3 worldPoint)
    {
        _plants.RemoveAll(p => p == null); // limpia plantas destruidas

        if (maxPlants > 0 && _plants.Count >= maxPlants) return false;

        float minSqr = minSpacing * minSpacing;
        foreach (Plant p in _plants)
        {
            Vector3 d = p.transform.position - worldPoint;
            d.y = 0f; // solo cuenta la distancia horizontal
            if (d.sqrMagnitude < minSqr) return false;
        }
        return true;
    }

    // ---------- Acciones ----------

    /// <summary>Registra una planta recién sembrada en este huerto.</summary>
    public void Register(Plant plant)
    {
        if (plant != null && !_plants.Contains(plant)) _plants.Add(plant);
    }

    /// <summary>Muestra/oculta el resaltado del huerto.</summary>
    public void SetHighlight(bool visible)
    {
        if (highlightVisual != null) highlightVisual.SetActive(visible);
    }

#if UNITY_EDITOR
    // Dibuja el área del huerto en la vista Scene para ubicarla fácilmente.
    private void OnDrawGizmos()
    {
        Collider col = GetComponent<Collider>();
        if (col == null) return;
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.9f);
        Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
    }
#endif
}
