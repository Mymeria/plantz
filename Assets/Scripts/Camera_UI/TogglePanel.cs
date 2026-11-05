using UnityEngine;

/// <summary>
/// Base de los paneles que se muestran y ocultan (panel de planta, tienda...).
/// Concentra lo que antes estaba repetido: el hijo 'panelRoot' que se activa/desactiva y
/// el truco de ocultarlo en Start() y NO en Awake().
///
/// IMPORTANTE: el script debe estar en un objeto PADRE de 'panelRoot' (nunca en el mismo objeto que se oculta,
/// porque un objeto desactivado deja de ejecutar su Update y no podría volver a abrirse).
/// </summary>
public abstract class TogglePanel : MonoBehaviour
{
    [Header("Raíz del panel (hijo que se muestra/oculta)")]
    [SerializeField] protected GameObject panelRoot;

    private bool _hasBeenShown; // true si algo abrió el panel antes de Start()

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

    protected virtual void Awake()
    {
        if (panelRoot == gameObject)
            Debug.LogWarning("[TogglePanel] 'panelRoot' no debe ser el mismo objeto que este script. " +
                             "Pon el script en un padre (ej. el Canvas) y el panel como hijo.", this);
    }

    protected virtual void Start()
    {
        // OJO: no se oculta en Awake. Desactivar un objeto durante Awake, antes de que sus Button/Slider hijos
        // se activen, provoca el error "IndexOutOfRangeException en Selectable.OnDisable" de UGUI.
        if (!_hasBeenShown) Hide();
    }

    public virtual void Show()
    {
        _hasBeenShown = true;
        if (panelRoot != null) panelRoot.SetActive(true);
        OnShown();
    }

    public virtual void Hide()
    {
        if (panelRoot != null) panelRoot.SetActive(false);
        OnHidden();
    }

    public void Toggle()
    {
        if (IsOpen) Hide();
        else Show();
    }

    /// <summary>Los hijos pueden reaccionar al abrirse (ej. refrescar datos).</summary>
    protected virtual void OnShown() { }

    /// <summary>Los hijos pueden reaccionar al cerrarse.</summary>
    protected virtual void OnHidden() { }
}
