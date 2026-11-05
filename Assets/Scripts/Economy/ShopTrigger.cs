using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Abre/cierra la tienda al hacer clic. Funciona de las DOS formas con el mismo componente:
///  - Botón de UI:        añádelo a un elemento de la UI con Raycast Target (por ejemplo, un Button).
///  - Objeto de la escena: añádelo a un objeto 3D con Collider (un puesto, una caja, un cartel...).
///    El script añade solo un PhysicsRaycaster a la cámara si hace falta (requiere un EventSystem en la escena).
///
/// Usa IPointerClickHandler, el sistema estándar de Unity para clics, que ya distingue UI y objetos 3D.
/// </summary>
public class ShopTrigger : MonoBehaviour, IPointerClickHandler
{
    [Tooltip("Opcional: si se deja vacío usa la ShopWindow de la escena (útil si este objeto es un prefab).")]
    [SerializeField] private ShopWindow shopWindow;

    [Tooltip("Si está activo, un segundo clic cierra la tienda.")]
    [SerializeField] private bool toggle = true;

    private bool _isUI;

    private void Awake()
    {
        _isUI = transform is RectTransform;
    }

    private void Start()
    {
        if (_isUI) return;

        // Para que los objetos 3D reciban clics del EventSystem, la cámara necesita un PhysicsRaycaster.
        Camera cam = Camera.main;
        if (cam != null && cam.GetComponent<PhysicsRaycaster>() == null)
        {
            cam.gameObject.AddComponent<PhysicsRaycaster>();
            Debug.Log("[ShopTrigger] Se añadió un PhysicsRaycaster a la cámara principal para detectar clics en objetos 3D.", this);
        }

        if (FindFirstObjectByType<EventSystem>() == null)
            Debug.LogWarning("[ShopTrigger] No hay un EventSystem en la escena: los clics en objetos 3D no funcionarán.", this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        // Como objeto 3D, un clic mientras el jugador sostiene algo (plántula/herramienta) es de ESA acción, no de la tienda.
        if (!_isUI && (PlayerHand.IsBusy || PlayerHand.ActedThisFrame)) return;

        OpenShop();
    }

    /// <summary>Abre la tienda (también puedes llamarlo desde un UnityEvent o desde código).</summary>
    public void OpenShop()
    {
        ShopWindow window = shopWindow != null ? shopWindow : ShopWindow.Instance;
        if (window == null)
        {
            Debug.LogWarning("[ShopTrigger] No hay una ShopWindow en la escena.", this);
            return;
        }

        if (toggle) window.Toggle();
        else window.Show();
    }
}
