using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menú de pausa: congela el juego (Time.timeScale = 0), muestra los controles de volumen
/// y botones para continuar y salir.
///
///  - Se abre con Escape o con un botón de la UI (campo 'Open Button').
///  - Escape primero cancela lo que el jugador tenga en la mano (herramienta, plántula), cierra la tienda
///    o el panel de una planta; solo si no hay nada de eso, abre el menú.
///  - Mientras está abierto toma la "mano" del jugador (PlayerHand): no se puede seleccionar, sembrar ni vender.
///
/// IMPORTANTE: pon el script en un PADRE (ej. el Canvas) y el panel como hijo ('Panel Root').
/// Para bloquear también los clics sobre la UI, el primer hijo del panel debe ser una Image a pantalla completa
/// (por ejemplo, negra semitransparente) con 'Raycast Target' activado.
/// </summary>
public class PauseMenu : TogglePanel, IHandHolder
{
    public static PauseMenu Instance { get; private set; }

    [SerializeField] private Texture2D notebook;
    [SerializeField] private Slider volume;
    [SerializeField] private Button restartTutorial;
    [SerializeField] private GardenTutorial tutorial;
    private NotebookView book;

    [Header("Botones")]
    [Tooltip("Opcional: botón (ej. un engranaje en la pantalla) que abre/cierra el menú.")]
    [SerializeField] private Button openButton;
    [SerializeField] private Button resumeButton;
    [Tooltip("Opcional: cierra el juego (en el editor detiene el Play).")]
    [SerializeField] private Button quitButton;

    [Header("Opciones")]
    [Tooltip("Abrir y cerrar el menú con la tecla Escape.")]
    [SerializeField] private bool openWithEscape = true;
    [Tooltip("Pausar también los sonidos. Déjalo DESACTIVADO si quieres oír el ambiente al ajustar el volumen.")]
    [SerializeField] private bool pauseAudio = false;

    private bool _paused;
    private float _previousTimeScale = 1f;
    private bool _handWasBusy; // ¿la mano estaba ocupada al final del frame anterior?

    /// <summary>¿El juego está en pausa por este menú?</summary>
    public static bool IsPaused => Instance != null && Instance._paused;

    protected override void Awake()
    {
        base.Awake();

        if (Instance != null && Instance != this)
            Debug.LogWarning("[PauseMenu] Hay más de un PauseMenu en la escena.", this);
        Instance = this;

        if (openButton != null) openButton.onClick.AddListener(Toggle);
        if (resumeButton != null) resumeButton.onClick.AddListener(Hide);
        if (quitButton != null) quitButton.onClick.AddListener(Quit);
    }

    private void OnDisable()
    {
        Resume(); // por seguridad: nunca dejar el juego congelado si este objeto se desactiva
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (openButton != null) openButton.onClick.RemoveListener(Toggle);
        if (resumeButton != null) resumeButton.onClick.RemoveListener(Hide);
        if (quitButton != null) quitButton.onClick.RemoveListener(Quit);
    }

    /// <summary>
    /// Escape se procesa en LateUpdate, cuando los demás sistemas ya reaccionaron en este frame
    /// (soltar herramienta, cerrar tienda o panel de planta). Así Escape hace UNA cosa a la vez.
    /// </summary>
    private void LateUpdate()
    {
        if (openWithEscape && GameInput.EscapePressed)
        {
            if (_paused) Hide();
            else if (!_handWasBusy && !PlayerHand.ActedThisFrame) Show();
        }

        _handWasBusy = PlayerHand.IsBusy;
    }

    // ---------- Abrir / cerrar ----------

    protected override void OnShown()
    {
        Pause();
        if (book != null || notebook == null) return;
        var cross = new GameObject("Cerrar pausa", typeof(RectTransform), typeof(Image), typeof(Button));
        cross.transform.SetParent(panelRoot.transform, false);
        var close = cross.GetComponent<Button>();
        close.onClick.AddListener(Hide);
        book = new NotebookView(panelRoot, notebook, close, null);
        panelRoot.GetComponentInParent<Canvas>().rootCanvas.sortingOrder = 30;
        book.PauseVolume(volume);
        book.PauseAction(resumeButton, 310, "Continuar");
        book.PauseAction(restartTutorial, 401, "Reiniciar tutorial");
        book.PauseAction(quitButton, 492, "Salir del juego");
        restartTutorial.onClick.AddListener(tutorial.Begin);
    }
    protected override void OnHidden() => Resume();

    /// <summary>IHandHolder: otro sistema tomó la mano; el menú se cierra y el juego sigue.</summary>
    public void ReleaseHand() => Hide();

    private void Pause()
    {
        if (_paused) return;
        _paused = true;

        _previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        if (pauseAudio) AudioListener.pause = true;

        PlayerHand.Take(this); // suelta herramientas/plántulas y bloquea la selección mientras dura la pausa
    }

    private void Resume()
    {
        if (!_paused) return;
        _paused = false;

        Time.timeScale = _previousTimeScale;
        if (pauseAudio) AudioListener.pause = false;

        PlayerHand.Drop(this);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
