using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Conecta un Slider de la UI con un canal de volumen (general, efectos o ambiente).
/// Se coloca en el mismo objeto que el Slider. Funciona en el menú de pausa o en cualquier otro menú de opciones.
/// El valor se recuerda entre partidas (lo guarda el AudioService).
/// </summary>
[RequireComponent(typeof(Slider))]
public class VolumeSlider : MonoBehaviour, IPointerUpHandler
{
    [SerializeField] private VolumeChannel channel = VolumeChannel.Master;

    [Tooltip("Opcional: texto que muestra el porcentaje (ej. '80%').")]
    [SerializeField] private TMP_Text valueLabel;

    [Tooltip("Opcional: sonido de prueba al SOLTAR el slider, para oír el nivel elegido (útil en General y Efectos).")]
    [SerializeField] private SoundCue previewSound;

    private Slider _slider;

    private void Awake()
    {
        _slider = GetComponent<Slider>();
        _slider.minValue = 0f;
        _slider.maxValue = 1f;
        _slider.wholeNumbers = false;
        _slider.onValueChanged.AddListener(OnValueChanged);
    }

    private void OnEnable()
    {
        // Cada vez que se muestra el menú, el slider refleja el volumen real (sin disparar el cambio).
        float current = AudioService.GetVolume(channel);
        _slider.SetValueWithoutNotify(current);
        UpdateLabel(current);
    }

    private void OnDestroy()
    {
        if (_slider != null) _slider.onValueChanged.RemoveListener(OnValueChanged);
    }

    private void OnValueChanged(float value)
    {
        AudioService.SetVolume(channel, value);
        UpdateLabel(value);
    }

    /// <summary>Al soltar el slider suena el sonido de prueba, ya con el nuevo volumen.</summary>
    public void OnPointerUp(PointerEventData eventData) => previewSound?.Play();

    private void UpdateLabel(float value)
    {
        if (valueLabel != null) valueLabel.text = $"{Mathf.RoundToInt(value * 100f)}%";
    }
}
