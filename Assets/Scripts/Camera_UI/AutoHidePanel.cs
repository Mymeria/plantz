using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Hacia dónde se desliza el panel para esconderse.</summary>
public enum SlideDirection
{
    Up = 0,
    Down = 1,
    Left = 2,
    Right = 3
}

/// <summary>
/// Panel de UI que se ESCONDE deslizándose fuera de la pantalla tras unos segundos sin interacción,
/// y vuelve a bajar en cuanto el mouse se acerca. (Reemplaza a AutoFadePanel, que lo desvanecía.)
///
/// Publica su PROGRESO (0 = escondido, 1 = visible) para que otras animaciones, como unas raíces
/// dibujadas, se muevan EXACTAMENTE sincronizadas con el panel, incluso si el jugador interrumpe
/// el movimiento a la mitad (ver ProgressSpriteAnimation).
///
/// Uso: añadir al contenedor RectTransform de la barra (que debe estar pegada al borde de la pantalla
/// por donde se esconde). Todo lo que esté dentro se mueve junto.
/// Usa el nuevo Input System.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class AutoHidePanel : MonoBehaviour
{
    [Header("Tiempos")]
    [Tooltip("Segundos sin interacción antes de empezar a esconderse.")]
    [SerializeField, Min(0f)] private float idleSeconds = 3f;
    [Tooltip("Duración de la bajada (de escondido a visible). Corta para que se sienta inmediata.")]
    [SerializeField, Min(0.01f)] private float showSeconds = 0.35f;
    [Tooltip("Duración de la subida (de visible a escondido).")]
    [SerializeField, Min(0.01f)] private float hideSeconds = 0.6f;
    [Tooltip("Suavizado del movimiento. Eje X = tiempo (0-1), eje Y = avance (0-1).")]
    [SerializeField] private AnimationCurve easing = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Deslizamiento")]
    [SerializeField] private SlideDirection hideDirection = SlideDirection.Up;
    [Tooltip("Píxeles que SOBRESALEN cuando está escondido (una pestaña para poder volver a mostrarlo con el mouse). " +
             "0 = se esconde del todo.")]
    [SerializeField, Min(0f)] private float peekPixels = 12f;
    [Tooltip("Distancia EXTRA que se esconde, para adornos que cuelgan fuera del rectángulo (raíces, hojas...).")]
    [SerializeField, Min(0f)] private float extraHideDistance = 0f;

    [Header("Zona de detección del mouse")]
    [Tooltip("Áreas que cuentan como 'estar sobre el panel'. Si lo dejas vacío se usan el propio panel y TODOS sus hijos.")]
    [SerializeField] private RectTransform[] hoverAreas;
    [Tooltip("Grosor (px) de una franja en el borde de la pantalla por donde se esconde; el mouse ahí también lo muestra. 0 = desactivado.")]
    [SerializeField, Min(0f)] private float edgeRevealPixels = 6f;

    [Header("Depuración")]
    [Tooltip("Solo en el editor: si el mouse sale de la ventana Game se considera que NO está sobre el panel. " +
             "(El Input System conserva la última posición al salir de la ventana.)")]
    [SerializeField] private bool ignoreWhenMouseOutsideGameView = true;
    [Tooltip("Escribe en la consola qué elemento mantiene el panel visible.")]
    [SerializeField] private bool debugLog = false;

    private RectTransform _rect;
    private Camera _uiCamera;                    // null si el Canvas es Screen Space - Overlay
    private Vector2 _shownPosition;              // posición con el panel visible (la que le diste en el editor)
    private float _linear = 1f;                  // avance lineal 0-1 (sin suavizar)
    private float _idleTimer;
    private bool _pinned;
    private string _lastHoverName = "";
    private readonly List<RectTransform> _areas = new List<RectTransform>();

    /// <summary>Progreso suavizado: 0 = escondido, 1 = totalmente visible.</summary>
    public float Progress { get; private set; } = 1f;

    /// <summary>¿Está (casi) del todo escondido?</summary>
    public bool IsHidden => Progress <= 0.001f;

    /// <summary>Se dispara cada vez que cambia el progreso (para sincronizar otras animaciones).</summary>
    public event Action<float> OnProgressChanged;

    private void Awake()
    {
        _rect = (RectTransform)transform;

        // Cámara del Canvas: en modo Overlay debe ser null para RectTransformUtility.
        Canvas root = GetComponentInParent<Canvas>();
        if (root != null)
        {
            root = root.rootCanvas;
            _uiCamera = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }

        // Lista de áreas de detección, preparada una sola vez (evita crear basura cada frame).
        if (hoverAreas != null && hoverAreas.Length > 0)
        {
            _areas.AddRange(hoverAreas);
        }
        else
        {
            _areas.Add(_rect);
            foreach (RectTransform rt in GetComponentsInChildren<RectTransform>(true))
                if (rt != _rect) _areas.Add(rt);
        }
    }

    private void Start()
    {
        // Se captura en Start, cuando el layout del Canvas ya se calculó.
        _shownPosition = _rect.anchoredPosition;
    }

    private void Update()
    {
        // unscaledDeltaTime: funciona igual aunque se pause el juego con Time.timeScale = 0.
        float dt = Time.unscaledDeltaTime;

        // 1) ¿Hay interacción? Si el mouse está encima, reiniciamos la cuenta atrás.
        if (IsPointerOverPanel()) _idleTimer = 0f;
        else _idleTimer += dt;

        // 2) ¿Debe estar visible?
        bool shouldShow = _pinned || _idleTimer < idleSeconds;

        // 3) Avanzar hacia el objetivo. Mostrar es más rápido que esconder.
        float duration = shouldShow ? showSeconds : hideSeconds;
        _linear = Mathf.MoveTowards(_linear, shouldShow ? 1f : 0f, dt / duration);

        // 4) Aplicar el suavizado y mover el panel (solo si algo cambió).
        float progress = Mathf.Clamp01(easing.Evaluate(_linear));
        if (Mathf.Approximately(progress, Progress)) return;

        Progress = progress;
        _rect.anchoredPosition = Vector2.Lerp(HiddenPosition(), _shownPosition, Progress);
        OnProgressChanged?.Invoke(Progress);
    }

    // ---------- API pública ----------

    /// <summary>Muestra el panel y reinicia el temporizador (úsalo desde otros scripts si hace falta).</summary>
    public void Wake() => _idleTimer = 0f;

    /// <summary>Mientras esté "fijado", el panel permanece visible aunque pase el tiempo.</summary>
    public void SetPinned(bool pinned) => _pinned = pinned;

    // ---------- Cálculos ----------

    /// <summary>Posición del panel cuando está escondido: desplazado fuera de pantalla en la dirección elegida.</summary>
    private Vector2 HiddenPosition()
    {
        bool vertical = hideDirection == SlideDirection.Up || hideDirection == SlideDirection.Down;

        // Tamaño del panel en la dirección del movimiento (teniendo en cuenta su escala).
        float extent = vertical
            ? _rect.rect.height * Mathf.Abs(_rect.localScale.y)
            : _rect.rect.width * Mathf.Abs(_rect.localScale.x);

        float distance = Mathf.Max(0f, extent + extraHideDistance - peekPixels);

        Vector2 direction;
        switch (hideDirection)
        {
            case SlideDirection.Up: direction = Vector2.up; break;
            case SlideDirection.Down: direction = Vector2.down; break;
            case SlideDirection.Left: direction = Vector2.left; break;
            default: direction = Vector2.right; break;
        }
        return _shownPosition + direction * distance;
    }

    /// <summary>¿El mouse está sobre el panel o en la franja del borde de la pantalla?</summary>
    private bool IsPointerOverPanel()
    {
        if (!GameInput.HasPointer) return false;

#if UNITY_EDITOR
        // En el editor, si el cursor está fuera de la ventana Game, la última posición queda "pegada" al borde.
        if (ignoreWhenMouseOutsideGameView)
        {
            UnityEditor.EditorWindow over = UnityEditor.EditorWindow.mouseOverWindow;
            if (over == null || !over.GetType().Name.Contains("Game")) return false;
        }
#endif

        Vector2 mouse = GameInput.PointerPosition;

        if (IsNearHideEdge(mouse))
        {
            Log("borde de la pantalla");
            return true;
        }

        for (int i = 0; i < _areas.Count; i++)
        {
            RectTransform rt = _areas[i];
            if (rt == null || !rt.gameObject.activeInHierarchy) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(rt, mouse, _uiCamera))
            {
                Log(rt.name);
                return true;
            }
        }
        return false;
    }

    /// <summary>¿El mouse está pegado al borde de la pantalla por donde el panel se esconde?</summary>
    private bool IsNearHideEdge(Vector2 mouse)
    {
        if (edgeRevealPixels <= 0f) return false;

        switch (hideDirection)
        {
            case SlideDirection.Up: return mouse.y >= Screen.height - edgeRevealPixels;
            case SlideDirection.Down: return mouse.y <= edgeRevealPixels;
            case SlideDirection.Left: return mouse.x <= edgeRevealPixels;
            default: return mouse.x >= Screen.width - edgeRevealPixels;
        }
    }

    private void Log(string hoverName)
    {
        if (!debugLog || _lastHoverName == hoverName) return;
        _lastHoverName = hoverName;
        Debug.Log($"[AutoHidePanel] Mouse sobre: {hoverName}", this);
    }
}
