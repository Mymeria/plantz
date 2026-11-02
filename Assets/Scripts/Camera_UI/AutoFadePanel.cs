using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Hace que un panel de UI se desvanezca solo tras unos segundos sin interacción
/// y reaparezca en cuanto el mouse pasa por encima.
///
/// Cómo detecta "interacción": comprueba si el mouse está dentro del área en pantalla de
/// los elementos del panel (no depende de raycasts de la UI, así que sigue funcionando con alpha 0).
///
/// Uso: añadir al objeto que CONTIENE todo el panel (con un CanvasGroup, se agrega solo).
/// Todo lo que esté dentro de ese objeto se desvanece junto.
/// Usa el nuevo Input System (Mouse.current).
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class AutoFadePanel : MonoBehaviour
{
    [Header("Tiempos")]
    [Tooltip("Segundos sin interacción antes de empezar a desvanecerse.")]
    [SerializeField, Min(0f)] private float idleSeconds = 3f;
    [Tooltip("Duración del desvanecimiento (de visible a oculto).")]
    [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.6f;
    [Tooltip("Duración de la reaparición (de oculto a visible). Corta para que se sienta inmediata.")]
    [SerializeField, Min(0.01f)] private float fadeInDuration = 0.15f;

    [Header("Apariencia")]
    [Tooltip("Opacidad cuando está desvanecido. 0 = invisible; 0.1-0.2 deja una pista tenue.")]
    [SerializeField, Range(0f, 1f)] private float hiddenAlpha = 0f;

    [Header("Zona de detección del mouse")]
    [Tooltip("Áreas que cuentan como 'estar sobre el panel'. Si lo dejas vacío se usan TODOS los elementos hijos.")]
    [SerializeField] private RectTransform[] hoverAreas;

    private CanvasGroup _group;
    private Camera _uiCamera;                 // null si el Canvas es Screen Space - Overlay
    private float _idleTimer;
    private readonly List<RectTransform> _areas = new List<RectTransform>();

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();

        // Cámara del Canvas: en modo Overlay debe ser null para RectTransformUtility.
        Canvas root = GetComponentInParent<Canvas>();
        if (root != null)
        {
            root = root.rootCanvas;
            _uiCamera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }

        // Preparamos la lista de áreas una sola vez (evita crear basura cada frame).
        if (hoverAreas != null && hoverAreas.Length > 0)
        {
            _areas.AddRange(hoverAreas);
        }
        else
        {
            foreach (RectTransform rt in GetComponentsInChildren<RectTransform>(true))
                if (rt != transform) _areas.Add(rt); // todos los hijos, sin contar el propio contenedor
        }

        _group.alpha = 1f; // empieza visible
        _idleTimer = 0f;
    }

    private void Update()
    {
        // unscaledDeltaTime: funciona igual aunque se pause el juego con Time.timeScale = 0.
        float dt = Time.unscaledDeltaTime;

        // 1) ¿Hay interacción? Si el mouse está encima, reiniciamos la cuenta atrás.
        if (IsPointerOverPanel()) _idleTimer = 0f;
        else _idleTimer += dt;

        // 2) Opacidad objetivo: visible mientras no pase el tiempo; oculto después.
        float targetAlpha = _idleTimer >= idleSeconds ? hiddenAlpha : 1f;

        // 3) Mover el alpha hacia el objetivo. Aparecer es más rápido que desaparecer.
        float duration = targetAlpha > _group.alpha ? fadeInDuration : fadeOutDuration;
        float step = dt / duration;
        _group.alpha = Mathf.MoveTowards(_group.alpha, targetAlpha, step);
    }

    /// <summary>Reinicia el temporizador y muestra el panel (úsalo desde otros scripts si hace falta).</summary>
    public void Wake()
    {
        _idleTimer = 0f;
    }

    /// <summary>¿El mouse está dentro de alguno de los elementos del panel?</summary>
    private bool IsPointerOverPanel()
    {
        if (Mouse.current == null) return false;
        Vector2 mousePos = Mouse.current.position.ReadValue();

        for (int i = 0; i < _areas.Count; i++)
        {
            RectTransform rt = _areas[i];
            if (rt == null || !rt.gameObject.activeInHierarchy) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(rt, mousePos, _uiCamera)) return true;
        }
        return false;
    }
}
