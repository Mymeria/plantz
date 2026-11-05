using UnityEngine;

/// <summary>
/// Hace que un objeto (un Canvas en World Space, un sprite, un icono 3D...) siempre mire a la cámara y,
/// opcionalmente, mantenga el mismo tamaño en pantalla aunque se haga zoom.
/// Los hijos pueden decidir cuándo actualizarse sobrescribiendo ShouldUpdate().
/// </summary>
[DefaultExecutionOrder(100)] // se ejecuta DESPUÉS de la cámara, para evitar temblores de un frame
public class Billboard : MonoBehaviour
{
    [Tooltip("Cámara a mirar. Si está vacío se usa Camera.main.")]
    [SerializeField] private Camera targetCamera;

    [Header("Tamaño constante en pantalla")]
    [SerializeField] private bool constantScreenSize = true;
    [Tooltip("Distancia de la cámara a la que el objeto tiene su escala original. " +
             "Con cámara ortográfica usa el Orthographic Size; con perspectiva, la distancia (altura).")]
    [SerializeField, Min(0.01f)] private float referenceDistance = 15f;

    private Vector3 _baseScale;

    protected virtual void Awake()
    {
        _baseScale = transform.localScale; // escala con la que diseñaste el objeto
    }

    /// <summary>Si devuelve false, este frame no se orienta ni se escala (ahorra trabajo).</summary>
    protected virtual bool ShouldUpdate() => true;

    private void LateUpdate()
    {
        if (!ShouldUpdate()) return;

        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera == null) return;

        // Orientación paralela al plano de la cámara: el objeto se ve siempre de frente.
        transform.rotation = targetCamera.transform.rotation;

        if (constantScreenSize)
        {
            float distance = targetCamera.orthographic
                ? targetCamera.orthographicSize
                : Vector3.Distance(targetCamera.transform.position, transform.position);

            transform.localScale = _baseScale * (distance / referenceDistance);
        }
    }
}
