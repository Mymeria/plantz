using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Anima una secuencia de sprites 2D (por ejemplo, unas raíces que suben y bajan) controlada por el
/// PROGRESO de un AutoHidePanel, en lugar de reproducirse sola. Así queda perfectamente sincronizada:
///  - Si el panel baja, los fotogramas avanzan; si sube, retroceden.
///  - Si el jugador interrumpe el movimiento a la mitad, las raíces se detienen y revierten igual que el panel.
///
/// Orden de los fotogramas: el PRIMERO = panel escondido (raíces recogidas), el ÚLTIMO = panel visible (raíces extendidas).
/// Para el lado contrario usa una copia con la escala X en -1 (así reutilizas los mismos fotogramas).
/// </summary>
public class ProgressSpriteAnimation : MonoBehaviour
{
    [Header("Fuente del progreso")]
    [Tooltip("El panel que manda. Si está vacío se busca en los padres (las raíces suelen ser hijas del panel).")]
    [SerializeField] private AutoHidePanel source;

    [Header("Dónde se muestra (usa UNO)")]
    [SerializeField] private Image targetImage;
    [SerializeField] private SpriteRenderer targetRenderer;

    [Header("Animación por fotogramas")]
    [Tooltip("Fotogramas en orden: el primero = escondido, el último = visible.")]
    [SerializeField] private Sprite[] frames;
    [Tooltip("Invierte el orden (si tus fotogramas van de visible a escondido).")]
    [SerializeField] private bool reverse = false;
    [Tooltip("Ajusta el tamaño de la imagen al de cada fotograma (útil si no todos miden lo mismo).")]
    [SerializeField] private bool setNativeSize = false;

    [Header("Alternativa sin fotogramas")]
    [Tooltip("Además (o en vez) de los fotogramas, revela la imagen de arriba hacia abajo según el progreso. " +
             "Requiere que la Image sea de tipo Filled, Vertical, origen Top.")]
    [SerializeField] private bool driveFillAmount = false;

    private int _lastIndex = -1;

    private void Awake()
    {
        if (targetImage == null) targetImage = GetComponent<Image>();
        if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (source == null) source = GetComponentInParent<AutoHidePanel>();
        if (source == null)
        {
            Debug.LogWarning("[ProgressSpriteAnimation] No hay un AutoHidePanel (asígnalo o ponlo en un padre).", this);
            return;
        }

        source.OnProgressChanged += Apply;
        Apply(source.Progress); // estado inicial
    }

    private void OnDisable()
    {
        if (source != null) source.OnProgressChanged -= Apply;
    }

    /// <summary>Convierte el progreso (0-1) en el fotograma o en el relleno correspondiente.</summary>
    private void Apply(float progress)
    {
        if (driveFillAmount && targetImage != null)
            targetImage.fillAmount = progress;

        if (frames == null || frames.Length == 0) return;

        float p = reverse ? 1f - progress : progress;
        int index = Mathf.Clamp(Mathf.RoundToInt(p * (frames.Length - 1)), 0, frames.Length - 1);
        if (index == _lastIndex) return; // mismo fotograma: no hacemos nada
        _lastIndex = index;

        Sprite frame = frames[index];
        if (targetImage != null)
        {
            targetImage.sprite = frame;
            if (setNativeSize) targetImage.SetNativeSize();
        }
        if (targetRenderer != null) targetRenderer.sprite = frame;
    }
}
